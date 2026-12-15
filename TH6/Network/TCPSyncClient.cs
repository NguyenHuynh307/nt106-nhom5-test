using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using TH6.Models;
using TH6.Storage;

namespace TH6.Network;

// [FILE 3/5] Network/TCPSyncClient.cs - Tầng TCP socket, heartbeat 1.5s, xả outbox tuần tự & đồng bộ
// LUỒNG: ConnectLoopAsync -> ReadLoopAsync + HeartbeatLoopAsync -> FlushOutboxAsync -> RequestFullSyncAsync

public class TcpSyncClient : IAsyncDisposable
{
    private readonly string _host;
    private readonly int _port;
    private readonly string _clientId;
    private readonly LocalStorageService _storage;

    private TcpClient? _tcpClient;
    private StreamReader? _reader;
    private StreamWriter? _writer;

    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly SemaphoreSlim _flushLock = new(1, 1);
    private CancellationTokenSource? _cts;

    private DateTime _lastServerActivityUtc = DateTime.MinValue;
    private bool _isOnline;
    private bool _pausedForConflict;

    // JSON phải nằm trên 1 dòng kết thúc '\n' (không xuống dòng giữa bản tin)
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    public event Action<bool>? OnlineStatusChanged;
    public event Action<List<ProductItem>>? SnapshotReceived;
    public event Action<ProductItem>? ProductUpdated;
    public event Action<WireMessage>? ConflictReceived;
    public event Action<int>? OutboxCountChanged;
    public event Action<string>? LogMessage;

    public bool IsOnline => _isOnline;

    public TcpSyncClient(string host, int port, string clientId, LocalStorageService storage)
    {
        _host = host;
        _port = port;
        _clientId = clientId;
        _storage = storage;
    }

    public void Start()
    {
        Stop();
        _cts = new CancellationTokenSource();
        _ = Task.Run(() => ConnectionSupervisorLoopAsync(_cts.Token));
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch { }
        CleanupSocket();
        SetOnline(false);
    }

    /// <summary>
    /// Ghi thao tác xuống đĩa trước, sau đó nếu đang online và không vướng xung đột thì xả hàng chờ.
    /// </summary>
    public async Task SubmitOperationAsync(OutboxOperation op)
    {
        op.ClientId = _clientId;
        op.State = OutboxStates.Pending;
        _storage.EnqueueOutbox(op);
        OutboxCountChanged?.Invoke(_storage.LoadOutbox().Count);

        if (_isOnline && !_pausedForConflict)
        {
            await FlushOutboxAsync();
        }
    }

    /// <summary>
    /// Gửi lại OP_SUBMIT với Resolution = KEEP_SERVER để Server cập nhật ConflictLogs và trả ACK.
    /// </summary>
    public async Task ResolveConflictKeepServerAsync(OutboxOperation op)
    {
        op.Resolution = ConflictResolutions.KeepServer;
        op.Force = false;
        op.State = OutboxStates.Pending;
        _storage.UpdateOutboxOperation(op);

        _pausedForConflict = false;
        if (_isOnline)
        {
            await FlushOutboxAsync();
        }
    }

    /// <summary>
    /// Gửi lại OP_SUBMIT với Resolution = OVERWRITE và BaseNameVersion mới để ghi đè tên theo lựa chọn.
    /// </summary>
    public async Task ResolveConflictOverwriteAsync(OutboxOperation resolvedOp)
    {
        resolvedOp.Resolution = ConflictResolutions.Overwrite;
        resolvedOp.Force = true;
        resolvedOp.State = OutboxStates.Pending;
        _storage.UpdateOutboxOperation(resolvedOp);

        _pausedForConflict = false;
        if (_isOnline)
        {
            await FlushOutboxAsync();
        }
    }

    public async Task RequestFullSyncAsync()
    {
        if (!_isOnline) return;
        await SendWireMessageAsync(new WireMessage
        {
            Type = MessageTypes.SyncFull,
            ClientId = _clientId
        });
    }

    // [HÀM ConnectionSupervisorLoopAsync: nối mạng, xả hàng chờ trước rồi mới xin SYNC_FULL]
    private async Task ConnectionSupervisorLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                Log($"Đang kết nối tới {_host}:{_port}...");
                var client = new TcpClient();
                using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                connectCts.CancelAfter(TimeSpan.FromSeconds(2));

                await client.ConnectAsync(_host, _port, connectCts.Token);
                client.NoDelay = true;

                var stream = client.GetStream();
                _tcpClient = client;
                _reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
                _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                _lastServerActivityUtc = DateTime.UtcNow;

                SetOnline(true);
                Log("Kết nối Server thành công (TRỰC TUYẾN).");

                using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var receiveTask = ReceiveLoopAsync(sessionCts.Token);
                var pingTask = HeartbeatLoopAsync(sessionCts.Token);

                // Xả hết hàng chờ trên đĩa trước khi xin SNAPSHOT chốt số chuẩn
                if (!_pausedForConflict)
                {
                    await FlushOutboxAsync();
                }

                await RequestFullSyncAsync();

                await Task.WhenAny(receiveTask, pingTask);
                sessionCts.Cancel();
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                if (_isOnline)
                {
                    Log($"Mất kết nối mạng: {ex.Message}");
                }
            }
            finally
            {
                CleanupSocket();
                SetOnline(false);
            }

            try { await Task.Delay(1500, ct); } catch { break; }
        }
    }

    // [HÀM HeartbeatLoopAsync: PING mỗi 1.5s, quá 3.5s không phản hồi thì chuyển Ngoại tuyến]
    private async Task HeartbeatLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _isOnline)
        {
            await Task.Delay(1500, ct);

            // Rút dây/tắt card mạng có thể không ném lỗi ngay nên phải dựa vào đồng hồ chờ PONG
            if ((DateTime.UtcNow - _lastServerActivityUtc).TotalMilliseconds > 3500)
            {
                Log("Quá 3.5s không nhận được phản hồi -> chuyển sang NGOẠI TUYẾN.");
                throw new TimeoutException("Heartbeat timeout");
            }

            await SendWireMessageAsync(new WireMessage
            {
                Type = MessageTypes.Ping,
                Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
        }
    }

    // [HÀM ReceiveLoopAsync: vòng đọc nền duy nhất đọc 1 dòng JSON kết thúc '\n' và phân loại theo Type]
    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _reader != null)
        {
            var line = await _reader.ReadLineAsync(ct);
            if (line == null)
            {
                throw new IOException("Server đã đóng kết nối.");
            }

            _lastServerActivityUtc = DateTime.UtcNow;
            if (string.IsNullOrWhiteSpace(line)) continue;

            WireMessage? msg;
            try
            {
                msg = JsonSerializer.Deserialize<WireMessage>(line, JsonOpts);
            }
            catch (Exception ex)
            {
                Log($"Lỗi giải mã JSON từ Server: {ex.Message}");
                continue;
            }

            if (msg == null) continue;
            await HandleIncomingMessageAsync(msg);
        }
    }

    private async Task HandleIncomingMessageAsync(WireMessage msg)
    {
        switch (msg.Type)
        {
            case MessageTypes.Pong:
                break;

            case MessageTypes.Snapshot:
                if (msg.Products != null)
                {
                    var merged = MergeSnapshotWithPendingOutbox(msg.Products, _storage.LoadOutbox());
                    _storage.SaveProducts(merged);
                    SnapshotReceived?.Invoke(merged);
                    Log($"Đã đồng bộ SNAPSHOT ({merged.Count} mặt hàng).");
                }
                break;

            case MessageTypes.Ack:
                if (!string.IsNullOrEmpty(msg.OpId))
                {
                    // Chỉ xóa phiếu khỏi đĩa sau khi nhận ACK (kể cả Duplicate=true hoặc Server báo lỗi để không kẹt mãi)
                    _storage.RemoveFromOutbox(msg.OpId);
                    var remaining = _storage.LoadOutbox().Count;
                    OutboxCountChanged?.Invoke(remaining);

                    if (!string.IsNullOrEmpty(msg.Error))
                    {
                        Log($"ACK cảnh báo phiếu {msg.OpId[..Math.Min(8, msg.OpId.Length)]}: {msg.Error}");
                    }

                    if (msg.Product != null)
                    {
                        var pendingForSku = _storage.LoadOutbox().Any(o => o.Sku == msg.Product.Sku);
                        if (!pendingForSku)
                        {
                            _storage.UpsertProduct(msg.Product);
                            ProductUpdated?.Invoke(msg.Product);
                        }
                    }

                    Log($"ACK phiếu {msg.OpId[..Math.Min(8, msg.OpId.Length)]} (Duplicate={msg.Duplicate ?? false}). Còn lại: {remaining}");
                }
                break;

            case MessageTypes.StateUpdate:
                if (msg.Product != null)
                {
                    var pendingForSku = _storage.LoadOutbox().Any(o => o.Sku == msg.Product.Sku);
                    if (!pendingForSku)
                    {
                        _storage.UpsertProduct(msg.Product);
                        ProductUpdated?.Invoke(msg.Product);
                    }
                    Log($"STATE_UPDATE: {msg.Product.Sku} -> Tên='{msg.Product.Name}', Tồn={msg.Product.Stock}");
                }
                break;

            case MessageTypes.Conflict:
                _pausedForConflict = true;
                if (!string.IsNullOrEmpty(msg.OpId))
                {
                    var op = _storage.LoadOutbox().FirstOrDefault(o => o.OpId == msg.OpId);
                    if (op != null)
                    {
                        op.State = OutboxStates.WaitingUser;
                        _storage.UpdateOutboxOperation(op);
                    }
                }
                Log($"CONFLICT đổi tên trên {msg.Sku}: Local='{msg.LocalName}' vs Server='{msg.ServerName}'");
                ConflictReceived?.Invoke(msg);
                break;
        }
    }

    // [HÀM FlushOutboxAsync: gửi tuần tự từng phiếu Pending, chờ ACK rồi mới xóa đĩa]
    public async Task FlushOutboxAsync()
    {
        if (!_isOnline || _pausedForConflict) return;
        if (!await _flushLock.WaitAsync(0)) return;

        try
        {
            while (_isOnline && !_pausedForConflict)
            {
                var nextOp = _storage.LoadOutbox().FirstOrDefault(o => o.State == OutboxStates.Pending);
                if (nextOp == null) break;

                var wire = new WireMessage
                {
                    Type = MessageTypes.OpSubmit,
                    OpId = nextOp.OpId,
                    ClientId = nextOp.ClientId,
                    OpType = nextOp.OpType,
                    Sku = nextOp.Sku,
                    Delta = nextOp.Delta,
                    NewName = nextOp.NewName,
                    BaseNameVersion = nextOp.BaseNameVersion,
                    Force = nextOp.Force,
                    Resolution = nextOp.Resolution
                };

                await SendWireMessageAsync(wire);

                var waitStart = DateTime.UtcNow;
                while (_isOnline && !_pausedForConflict &&
                       _storage.LoadOutbox().Any(x => x.OpId == nextOp.OpId && x.State == OutboxStates.Pending) &&
                       (DateTime.UtcNow - waitStart).TotalMilliseconds < 3000)
                {
                    await Task.Delay(50);
                }

                // Nếu hết 3s mà phiếu vẫn còn Pending (rớt mạng giữa chừng - D5), thoát vòng để lần nối lại gửi lại cùng OpId
                if (_storage.LoadOutbox().Any(x => x.OpId == nextOp.OpId && x.State == OutboxStates.Pending))
                {
                    break;
                }
            }
        }
        finally
        {
            _flushLock.Release();
        }
    }

    private async Task SendWireMessageAsync(WireMessage msg)
    {
        await _sendLock.WaitAsync();
        try
        {
            if (_writer == null || !_isOnline) return;
            var json = JsonSerializer.Serialize(msg, JsonOpts);
            await _writer.WriteLineAsync(json);
        }
        catch
        {
            CleanupSocket();
            SetOnline(false);
            throw;
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private static List<ProductItem> MergeSnapshotWithPendingOutbox(
        List<ProductItem> serverProducts,
        List<OutboxOperation> pendingOps)
    {
        var map = serverProducts.ToDictionary(p => p.Sku, p => new ProductItem
        {
            Sku = p.Sku,
            Name = p.Name,
            Stock = p.Stock,
            NameVersion = p.NameVersion
        }, StringComparer.OrdinalIgnoreCase);

        foreach (var op in pendingOps)
        {
            if (!map.TryGetValue(op.Sku, out var item)) continue;

            if (op.OpType == OperationTypes.StockDelta)
            {
                item.Stock += op.Delta;
            }
            else if (op.OpType == OperationTypes.Rename && !string.IsNullOrWhiteSpace(op.NewName))
            {
                item.Name = op.NewName;
            }
        }

        return map.Values.OrderBy(p => p.Sku).ToList();
    }

    private void SetOnline(bool online)
    {
        if (_isOnline == online) return;
        _isOnline = online;
        OnlineStatusChanged?.Invoke(online);
    }

    private void CleanupSocket()
    {
        try { _writer?.Dispose(); } catch { }
        try { _reader?.Dispose(); } catch { }
        try { _tcpClient?.Close(); } catch { }
        _writer = null;
        _reader = null;
        _tcpClient = null;
    }

    private void Log(string text) => LogMessage?.Invoke($"[{DateTime.Now:HH:mm:ss}] {text}");

    public async ValueTask DisposeAsync()
    {
        Stop();
        _sendLock.Dispose();
        _flushLock.Dispose();
        await Task.CompletedTask;
    }
}