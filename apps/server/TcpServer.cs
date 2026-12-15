// =========================================================================
// [SERVER 4/5] apps/server/TcpServer.cs
// VAI TRO: Lang nghe TcpListener đa Client, xu ly 8 loai ban tin NDJSON 1 dong,
//          dung SemaphoreSlim rieng tung phien khi gui ACK/STATE_UPDATE.
// LUONG CHINH: StartAsync -> AcceptTcpClientAsync -> HandleClientAsync (1 Task/Client)
//              -> ProcessMessageAsync -> SendAsync + BroadcastExceptAsync.
// =========================================================================
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Warehouse.Server.DataAccess;
using Warehouse.Server.Services;
using Warehouse.Shared;

namespace Warehouse.Server
{
    public sealed class TcpServer
    {
        private readonly TcpListener _listener;
        private readonly DatabaseService _databaseService;
        private readonly InventoryService _inventoryService;
        private readonly ProductService _productService;
        private readonly ConcurrentDictionary<Guid, ClientConnection> _clients = new();

        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

        public TcpServer(
            int port,
            DatabaseService databaseService,
            InventoryService inventoryService,
            ProductService productService)
        {
            _listener = new TcpListener(IPAddress.Any, port);
            _databaseService = databaseService ?? throw new ArgumentNullException(nameof(databaseService));
            _inventoryService = inventoryService ?? throw new ArgumentNullException(nameof(inventoryService));
            _productService = productService ?? throw new ArgumentNullException(nameof(productService));
        }

        public int BoundPort => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public async Task StartAsync(CancellationToken token)
        {
            _listener.Start();
            Console.WriteLine($"[SERVER] Dang lang nghe tai 0.0.0.0:{BoundPort}");

            try
            {
                while (!token.IsCancellationRequested)
                {
                    TcpClient client = await _listener.AcceptTcpClientAsync(token);
                    client.NoDelay = true;
                    _ = HandleClientAsync(client, token);
                }
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("[SERVER] Dang dung may chu...");
            }
            finally
            {
                try { _listener.Stop(); } catch { }
                foreach (ClientConnection conn in _clients.Values)
                {
                    try { conn.Client.Close(); } catch { }
                }
            }
        }

        // [HAM HandleClientAsync: 1 Task doc lap cho moi chi nhanh, han cho doc 10s de tu don khach chet]
        private async Task HandleClientAsync(TcpClient client, CancellationToken token)
        {
            Guid connId = Guid.NewGuid();
            string remote = client.Client.RemoteEndPoint?.ToString() ?? connId.ToString("N")[..8];
            Console.WriteLine($"[TCP +] Ket noi moi tu {remote}");

            ClientConnection? connection = null;
            try
            {
                NetworkStream stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
                using var writer = new StreamWriter(stream, Utf8NoBom, leaveOpen: true) { AutoFlush = true };

                connection = new ClientConnection(client, writer);
                _clients[connId] = connection;

                while (!token.IsCancellationRequested)
                {
                    using var readCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                    readCts.CancelAfter(TimeSpan.FromSeconds(10));

                    string? line = await reader.ReadLineAsync(readCts.Token);
                    if (line == null) break;
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    WireMessage? msg;
                    try
                    {
                        msg = JsonSerializer.Deserialize<WireMessage>(line, JsonProtocol.Options);
                    }
                    catch (Exception ex)
                    {
                        await SendAsync(connection, new WireMessage
                        {
                            Type = MessageTypes.Ack,
                            Error = $"JSON khong hop le: {ex.Message}",
                            Timestamp = DateTime.UtcNow.ToString("O")
                        }, token);
                        continue;
                    }

                    if (msg == null) continue;
                    await ProcessMessageAsync(connId, connection, msg, token);
                }
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                Console.WriteLine($"[TCP timeout] {remote} qua 10s khong co tin hieu.");
            }
            catch (OperationCanceledException)
            {
            }
            catch (IOException)
            {
                Console.WriteLine($"[TCP -] {remote} mat ket noi.");
            }
            catch (SocketException)
            {
                Console.WriteLine($"[TCP -] {remote} ngat socket.");
            }
            finally
            {
                if (_clients.TryRemove(connId, out _))
                {
                    Console.WriteLine($"[TCP -] Da dong phien {remote}. Con lai: {_clients.Count}");
                }
                connection?.Dispose();
                try { client.Close(); } catch { }
            }
        }

        private async Task ProcessMessageAsync(
            Guid senderConnId,
            ClientConnection connection,
            WireMessage msg,
            CancellationToken token)
        {
            switch (msg.Type)
            {
                case MessageTypes.Ping:
                    await SendAsync(connection, new WireMessage
                    {
                        Type = MessageTypes.Pong,
                        Timestamp = DateTime.UtcNow.ToString("O")
                    }, token);
                    break;

                case MessageTypes.SyncFull:
                    List<ProductItem> products = await _databaseService.GetAllProductsAsync();
                    await SendAsync(connection, new WireMessage
                    {
                        Type = MessageTypes.Snapshot,
                        Products = products,
                        Timestamp = DateTime.UtcNow.ToString("O")
                    }, token);
                    break;

                case MessageTypes.OpSubmit:
                    ServerOpOutcome outcome;
                    if (msg.OpType == OperationTypes.StockDelta)
                    {
                        outcome = await _inventoryService.ApplyStockDeltaAsync(msg);
                    }
                    else if (msg.OpType == OperationTypes.Rename)
                    {
                        outcome = await _productService.ApplyRenameAsync(msg);
                    }
                    else
                    {
                        outcome = new ServerOpOutcome(
                            new WireMessage
                            {
                                Type = MessageTypes.Ack,
                                OpId = msg.OpId,
                                Duplicate = false,
                                Error = $"OpType khong duoc ho tro: {msg.OpType}",
                                Timestamp = DateTime.UtcNow.ToString("O")
                            },
                            ShouldBroadcast: false);
                    }

                    // Gui ACK/CONFLICT cho nguoi gui TRUOC khi broadcast STATE_UPDATE cho chi nhanh khac.
                    await SendAsync(connection, outcome.Reply, token);

                    if (outcome.ShouldBroadcast && outcome.Reply.Product != null)
                    {
                        var broadcast = new WireMessage
                        {
                            Type = MessageTypes.StateUpdate,
                            Product = outcome.Reply.Product,
                            Timestamp = DateTime.UtcNow.ToString("O")
                        };
                        await BroadcastExceptAsync(senderConnId, broadcast, token);
                    }
                    break;
            }
        }

        private static async Task SendAsync(ClientConnection connection, WireMessage message, CancellationToken token)
        {
            string json = JsonSerializer.Serialize(message, JsonProtocol.Options);
            await connection.WriteLock.WaitAsync(token);
            try
            {
                await connection.Writer.WriteLineAsync(json);
            }
            finally
            {
                connection.WriteLock.Release();
            }
        }

        private async Task BroadcastExceptAsync(Guid senderConnId, WireMessage message, CancellationToken token)
        {
            foreach (var entry in _clients.ToArray())
            {
                if (entry.Key == senderConnId) continue;
                try
                {
                    await SendAsync(entry.Value, message, token);
                }
                catch
                {
                    if (_clients.TryRemove(entry.Key, out ClientConnection? removed))
                    {
                        try { removed.Client.Close(); } catch { }
                    }
                }
            }
        }

        private sealed class ClientConnection : IDisposable
        {
            public TcpClient Client { get; }
            public StreamWriter Writer { get; }
            public SemaphoreSlim WriteLock { get; } = new(1, 1);

            public ClientConnection(TcpClient client, StreamWriter writer)
            {
                Client = client;
                Writer = writer;
            }

            public void Dispose()
            {
                try { WriteLock.Dispose(); } catch { }
            }
        }
    }
}
