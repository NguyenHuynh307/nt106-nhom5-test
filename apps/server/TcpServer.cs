
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Server.Models;
using Server.Services;

namespace Server;

/// <summary>
/// TCP Server tiếp nhận nhiều Client,
/// xử lý yêu cầu và Broadcast dữ liệu.
/// </summary>
public class TcpServer
{
    private readonly TcpListener _listener;
    private readonly InventoryService _inventoryService;
    private readonly ProductService _productService;

    // Lưu các Client đang kết nối.
    private readonly ConcurrentDictionary<Guid, ClientConnection>
        _clients = new();

    // Cấu hình JSON dùng chung.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public TcpServer(
        int port,
        InventoryService inventoryService,
        ProductService productService)
    {
        _listener = new TcpListener(IPAddress.Any, port);
        _inventoryService = inventoryService;
        _productService = productService;
    }

    /// <summary>
    /// Khởi động TCP Server và liên tục tiếp nhận Client.
    /// </summary>
    public async Task StartAsync(CancellationToken token)
    {
        _listener.Start();

        Console.WriteLine("TCP Server dang chay...");
        Console.WriteLine("Port: 5000");

        try
        {
            while (!token.IsCancellationRequested)
            {
                // Chấp nhận Client kết nối mới.
                TcpClient client =
                    await _listener.AcceptTcpClientAsync(token);

                Console.WriteLine("Co Client moi ket noi!");

                // Xử lý từng Client độc lập.
                _ = HandleClientAsync(client, token);
            }
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("Server dang dung...");
        }
        finally
        {
            _listener.Stop();
        }
    }

    /// <summary>
    /// Xử lý giao tiếp với một Client.
    /// </summary>
    private async Task HandleClientAsync(
        TcpClient client,
        CancellationToken token)
    {
        Guid clientConnectionId = Guid.NewGuid();

        try
        {
            NetworkStream stream = client.GetStream();

            // Mỗi dòng JSON là một thông điệp TCP hoàn chỉnh.
            using var reader = new StreamReader(
                stream, Encoding.UTF8, leaveOpen: true);

            var writer = new StreamWriter(
                stream, Encoding.UTF8, leaveOpen: true)
            {
                AutoFlush = true
            };

            var connection = new ClientConnection(client, writer);

            _clients.TryAdd(clientConnectionId, connection);

            while (!token.IsCancellationRequested)
            {
                // Đọc yêu cầu từ Client.
                string? line = await reader.ReadLineAsync(token);

                if (line == null)
                    break;

                try
                {
                    ClientRequest? request =
                        JsonSerializer.Deserialize<ClientRequest>(
                            line, JsonOptions);

                    if (request == null)
                        throw new Exception("Request khong hop le.");

                    await ProcessRequestAsync(
                        connection, request, token);
                }
                catch (Exception ex)
                {
                    await SendAsync(
                        connection,
                        new
                        {
                            Type = "Error",
                            Message = ex.Message
                        },
                        token);
                }
            }
        }
        catch (IOException)
        {
            Console.WriteLine("Client mat ket noi.");
        }
        catch (SocketException)
        {
            Console.WriteLine("Loi ket noi Client.");
        }
        catch (OperationCanceledException)
        {
            // Server đang dừng.
        }
        finally
        {
            if (_clients.TryRemove(
                clientConnectionId, out ClientConnection? connection))
            {
                connection.Writer.Dispose();
            }

            client.Close();
        }
    }

    /// <summary>
    /// Phân loại và chuyển yêu cầu đến đúng nghiệp vụ.
    /// </summary>
    private async Task ProcessRequestAsync(
        ClientConnection connection,
        ClientRequest request,
        CancellationToken token)
    {
        switch (request.Type)
        {
            // Yêu cầu bán hoặc nhập hàng.
            case "Inventory":
                {
                    var operation =
                        request.Payload.Deserialize<InventoryOperation>(
                            JsonOptions)
                        ?? throw new Exception("Inventory khong hop le.");

                    OperationResult result =
                        await _inventoryService.ApplyAsync(operation);

                    await SendAsync(
                        connection,
                        new { Type = "Result", Payload = result },
                        token);

                    // Chỉ Broadcast khi giao dịch mới thành công.
                    if (result.Success && !result.IsDuplicate)
                    {
                        await BroadcastAsync(
                            new
                            {
                                Type = "InventoryUpdated",
                                Payload = result
                            },
                            token);
                    }

                    break;
                }

            // Yêu cầu đổi tên sản phẩm.
            case "ProductUpdate":
                {
                    var update =
                        request.Payload.Deserialize<ProductUpdate>(
                            JsonOptions)
                        ?? throw new Exception("ProductUpdate khong hop le.");

                    OperationResult result =
                        await _productService.UpdateNameAsync(update);

                    await SendAsync(
                        connection,
                        new { Type = "Result", Payload = result },
                        token);

                    if (result.Success)
                    {
                        await BroadcastAsync(
                            new
                            {
                                Type = "ProductUpdated",
                                Payload = result
                            },
                            token);
                    }

                    break;
                }

            default:
                throw new Exception("Loai request khong duoc ho tro.");
        }
    }

    /// <summary>
    /// Gửi dữ liệu đến một Client.
    /// Dùng SemaphoreSlim để tránh ghi đồng thời
    /// vào cùng một kết nối.
    /// </summary>
    private async Task SendAsync(
        ClientConnection connection,
        object message,
        CancellationToken token)
    {
        string json = JsonSerializer.Serialize(message, JsonOptions);

        await connection.WriteLock.WaitAsync(token);

        try
        {
            await connection.Writer.WriteLineAsync(json);
            await connection.Writer.FlushAsync(token);
        }
        finally
        {
            connection.WriteLock.Release();
        }
    }

    /// <summary>
    /// Gửi thông báo đến tất cả Client đang kết nối.
    /// </summary>
    private async Task BroadcastAsync(
        object message,
        CancellationToken token)
    {
        string json = JsonSerializer.Serialize(message, JsonOptions);

        foreach (var item in _clients.ToArray())
        {
            try
            {
                await SendAsync(item.Value, message, token);
            }
            catch
            {
                // Xóa Client nếu không thể gửi dữ liệu.
                if (_clients.TryRemove(
                    item.Key, out ClientConnection? removed))
                {
                    removed.Client.Close();
                }
            }
        }
    }

    /// <summary>
    /// Đại diện cho một kết nối Client đang hoạt động.
    /// </summary>
    private sealed class ClientConnection
    {
        public TcpClient Client { get; }
        public StreamWriter Writer { get; }

        public SemaphoreSlim WriteLock { get; } = new(1, 1);

        public ClientConnection(
            TcpClient client,
            StreamWriter writer)
        {
            Client = client;
            Writer = writer;
        }
    }
}
