// =========================================================================
// [FILE 2/4 - CLIENT CORE] apps/client/Network/TcpSyncClient.cs
// VAI TRO: Tang TCP socket 1 dong JSON ('\n'), Heartbeat PING/PONG <= 3.5-4s, xa outbox theo TCS.
// LUONG CHINH: ConnectionSupervisorLoopAsync -> (ReceiveLoopAsync + HeartbeatLoopAsync)
//              -> FlushOutboxAsync -> RequestFullSyncAsync.
// =========================================================================
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Warehouse.Client.Storage;
using Warehouse.Shared;

namespace Warehouse.Client.Network
{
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
        private readonly ConcurrentDictionary<string, TaskCompletionSource<WireMessage>> _pendingResponses = new(StringComparer.Ordinal);

        private CancellationTokenSource? _cts;
        private CancellationTokenSource? _sessionCts;
        private DateTime _lastServerActivityUtc = DateTime.MinValue;
        private volatile bool _isOnline;
        private int _rescanRequested;

        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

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
            _ = RunSupervisorBackgroundAsync(_cts.Token);
        }

        public void Stop()
        {
            try { _cts?.Cancel(); } catch { }
            try { _sessionCts?.Cancel(); } catch { }
            CancelAllPendingResponses();
            CleanupSocket();
            SetOnline(false);
        }

        // [HAM SubmitOperationAsync: ghi dia truoc -> bao UI -> kich xa nen, tra ve ngay de UI khong do]
        public Task SubmitOperationAsync(OutboxOperation op)
        {
            op.ClientId = _clientId;
            op.State = OutboxStates.Pending;
            op.Resolution = null;

            // Ghi dia xong moi bao su kien hang cho, tranh mat phieu khi tat nong (D7).
            _storage.EnqueueOutbox(op);
            OutboxCountChanged?.Invoke(_storage.LoadOutbox().Count);

            if (_isOnline)
            {
                TriggerFlushBackground();
            }

            return Task.CompletedTask;
        }

        public void TriggerFlushBackground()
        {
            Interlocked.Exchange(ref _rescanRequested, 1);
            if (!_isOnline) return;
            _ = ExecuteFlushBackgroundSafeAsync();
        }

        public Task ResolveConflictKeepServerAsync(OutboxOperation op)
        {
            op.ClientId = _clientId;
            op.Resolution = ConflictResolutions.KeepServer;
            op.State = OutboxStates.Pending;
            _storage.UpdateOutboxOperation(op);

            TriggerFlushBackground();
            return Task.CompletedTask;
        }

        public Task ResolveConflictOverwriteAsync(OutboxOperation resolvedOp)
        {
            resolvedOp.ClientId = _clientId;
            resolvedOp.Resolution = ConflictResolutions.Overwrite;
            resolvedOp.State = OutboxStates.Pending;
            _storage.UpdateOutboxOperation(resolvedOp);

            TriggerFlushBackground();
            return Task.CompletedTask;
        }

        public async Task RequestFullSyncAsync()
        {
            if (!_isOnline) return;
            await SendWireMessageAsync(new WireMessage
            {
                Type = MessageTypes.SyncFull,
                ClientId = _clientId,
                Timestamp = DateTime.UtcNow.ToString("O")
            });
        }

        private async Task RunSupervisorBackgroundAsync(CancellationToken ct)
        {
            try
            {
                await ConnectionSupervisorLoopAsync(ct);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Log($"Luong giam sat ket noi dung dot ngot: {ex.Message}");
            }
        }

        private async Task ExecuteFlushBackgroundSafeAsync()
        {
            try
            {
                CancellationToken sessionCt = _sessionCts?.Token ?? _cts?.Token ?? CancellationToken.None;
                bool flushedAny = await FlushOutboxAsync(sessionCt);
                if (flushedAny && _isOnline)
                {
                    await RequestFullSyncAsync();
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Log($"Loi xa hang cho nen: {ex.Message}");
            }
        }

        // [HAM ConnectionSupervisorLoopAsync: noi mang han 2s -> bat doc/heartbeat -> xa hang cho -> xin SYNC_FULL]
        private async Task ConnectionSupervisorLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    Log($"Dang ket noi toi {_host}:{_port}...");
                    var client = new TcpClient();
                    using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    connectCts.CancelAfter(TimeSpan.FromSeconds(2));

                    await client.ConnectAsync(_host, _port, connectCts.Token);
                    client.NoDelay = true;

                    var stream = client.GetStream();
                    _tcpClient = client;
                    _reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
                    _writer = new StreamWriter(stream, Utf8NoBom) { AutoFlush = true };
                    _lastServerActivityUtc = DateTime.UtcNow;

                    SetOnline(true);
                    Log("Ket noi Server thanh cong (TRUC TUYEN).");

                    using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    _sessionCts = sessionCts;

                    Task receiveTask = ReceiveLoopAsync(sessionCts.Token);
                    Task pingTask = HeartbeatLoopAsync(sessionCts.Token);

                    // Xa het phieu Pending tren dia truoc khi xin SNAPSHOT de chot so chuan (D3/D5).
                    await FlushOutboxAsync(sessionCts.Token);
                    if (_isOnline && !sessionCts.IsCancellationRequested)
                    {
                        await RequestFullSyncAsync();
                    }

                    await Task.WhenAny(receiveTask, pingTask);
                    sessionCts.Cancel();
                    _sessionCts = null;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    if (_isOnline || !ct.IsCancellationRequested)
                    {
                        Log($"Mat ket noi mang: {ex.Message}");
                    }
                }
                finally
                {
                    _sessionCts = null;
                    CancelAllPendingResponses();
                    CleanupSocket();
                    SetOnline(false);
                }

                try { await Task.Delay(1500, ct); } catch { break; }
            }
        }

        // [HAM HeartbeatLoopAsync: kiem tra moi 500ms, gui PING moi 1.5s, qua 3.5s khong PONG -> Offline (< 5s cho D2)]
        private async Task HeartbeatLoopAsync(CancellationToken ct)
        {
            DateTime lastPingSentUtc = DateTime.UtcNow;

            while (!ct.IsCancellationRequested && _isOnline)
            {
                await Task.Delay(500, ct);

                // Rut day / tat card mang khong nem loi ngay nen bat buoc do dong ho cho PONG (D2).
                if ((DateTime.UtcNow - _lastServerActivityUtc).TotalMilliseconds > 3500)
                {
                    Log("Qua 3.5s khong nhan duoc phan hoi -> chuyen sang NGOAI TUYEN.");
                    throw new TimeoutException("Heartbeat timeout");
                }

                if ((DateTime.UtcNow - lastPingSentUtc).TotalMilliseconds >= 1500)
                {
                    lastPingSentUtc = DateTime.UtcNow;
                    await SendWireMessageAsync(new WireMessage
                    {
                        Type = MessageTypes.Ping,
                        Timestamp = DateTime.UtcNow.ToString("O")
                    });
                }
            }
        }

        // [HAM ReceiveLoopAsync: vong doc nen DUY NHAT doc 1 dong JSON ('\n') va phan loai theo Type]
        private async Task ReceiveLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _reader != null)
            {
                string? line = await _reader.ReadLineAsync(ct);
                if (line == null)
                {
                    throw new IOException("Server da dong ket noi.");
                }

                _lastServerActivityUtc = DateTime.UtcNow;
                if (string.IsNullOrWhiteSpace(line)) continue;

                WireMessage? msg;
                try
                {
                    msg = JsonSerializer.Deserialize<WireMessage>(line, JsonProtocol.Options);
                }
                catch (Exception ex)
                {
                    Log($"Loi giai ma JSON tu Server: {ex.Message}");
                    continue;
                }

                if (msg == null) continue;
                HandleIncomingMessage(msg);
            }
        }

        private void HandleIncomingMessage(WireMessage msg)
        {
            switch (msg.Type)
            {
                case MessageTypes.Pong:
                    break;

                case MessageTypes.Snapshot:
                    if (msg.Products != null)
                    {
                        // Chi luu nguyen ban server vao products.json, khong tron outbox vao dia (tranh tru 2 lan).
                        _storage.SaveProducts(msg.Products);
                        SnapshotReceived?.Invoke(msg.Products);
                        Log($"Da dong bo SNAPSHOT ({msg.Products.Count} mat hang).");
                    }
                    break;

                case MessageTypes.Ack:
                    if (!string.IsNullOrEmpty(msg.OpId))
                    {
                        // Chi xoa phieu khoi dia sau khi nhan ACK (ke ca Duplicate=true hay Server bao loi Error).
                        _storage.RemoveFromOutbox(msg.OpId);
                        int remaining = _storage.LoadOutbox().Count;
                        OutboxCountChanged?.Invoke(remaining);

                        if (!string.IsNullOrEmpty(msg.Error))
                        {
                            Log($"ACK canh bao phieu {ShortOpId(msg.OpId)}: {msg.Error}");
                        }

                        if (msg.Product != null)
                        {
                            _storage.UpsertProduct(msg.Product);
                            ProductUpdated?.Invoke(msg.Product);
                        }

                        Log($"ACK phieu {ShortOpId(msg.OpId)} (Duplicate={msg.Duplicate ?? false}). Con lai: {remaining}");
                        TryCompletePendingResponse(msg.OpId, msg);
                    }
                    break;

                case MessageTypes.StateUpdate:
                    if (msg.Product != null)
                    {
                        _storage.UpsertProduct(msg.Product);
                        ProductUpdated?.Invoke(msg.Product);
                        Log($"STATE_UPDATE: {msg.Product.Sku} -> Ten='{msg.Product.Name}', TonServer={msg.Product.Stock}");
                    }
                    break;

                case MessageTypes.Conflict:
                    if (!string.IsNullOrEmpty(msg.OpId))
                    {
                        var op = _storage.LoadOutbox().FirstOrDefault(o => o.OpId == msg.OpId);
                        if (op != null)
                        {
                            op.State = OutboxStates.WaitingUser;
                            _storage.UpdateOutboxOperation(op);
                        }

                        // Danh thuc FlushOutboxAsync de tiep tuc xa cac phieu STOCK_DELTA phia sau khong bi ket.
                        TryCompletePendingResponse(msg.OpId, msg);
                    }

                    Log($"CONFLICT doi ten tren {msg.Sku}: Local='{msg.LocalName}' vs Server='{msg.ServerName}' (v{msg.ServerVersion})");
                    ConflictReceived?.Invoke(msg);
                    break;
            }
        }

        // [HAM FlushOutboxAsync: xa tuan tu tung phieu Pending, cho phan hoi bang TaskCompletionSource theo OpId]
        public async Task<bool> FlushOutboxAsync(CancellationToken ct = default)
        {
            if (!_isOnline) return false;

            bool flushedAny = false;

            while (_isOnline && !ct.IsCancellationRequested)
            {
                if (!await _flushLock.WaitAsync(0, ct))
                {
                    return flushedAny;
                }

                try
                {
                    Interlocked.Exchange(ref _rescanRequested, 0);

                    while (_isOnline && !ct.IsCancellationRequested)
                    {
                        OutboxOperation? nextOp = _storage.LoadOutbox().FirstOrDefault(o => o.State == OutboxStates.Pending);
                        if (nextOp == null) break;

                        var tcs = new TaskCompletionSource<WireMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
                        _pendingResponses[nextOp.OpId] = tcs;

                        try
                        {
                            var wire = new WireMessage
                            {
                                Type = MessageTypes.OpSubmit,
                                OpId = nextOp.OpId,
                                ClientId = nextOp.ClientId,
                                OpType = nextOp.OpType,
                                Sku = nextOp.Sku,
                                Delta = nextOp.OpType == OperationTypes.StockDelta ? nextOp.Delta : null,
                                NewName = nextOp.NewName,
                                BaseNameVersion = nextOp.OpType == OperationTypes.Rename ? nextOp.BaseNameVersion : null,
                                Resolution = nextOp.Resolution,
                                Timestamp = DateTime.UtcNow.ToString("O")
                            };

                            await SendWireMessageAsync(wire);

                            using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                            waitCts.CancelAfter(TimeSpan.FromMilliseconds(3000));
                            await tcs.Task.WaitAsync(waitCts.Token);

                            flushedAny = true;
                        }
                        catch (OperationCanceledException)
                        {
                            // Het 3s hoac mat mang giua chung: giu nguyen phieu Pending tren dia de gui lai cung OpId (D5).
                            return flushedAny;
                        }
                        finally
                        {
                            _pendingResponses.TryRemove(nextOp.OpId, out _);
                        }
                    }
                }
                finally
                {
                    _flushLock.Release();
                }

                if (Interlocked.CompareExchange(ref _rescanRequested, 0, 1) == 0)
                {
                    break;
                }
            }

            return flushedAny;
        }

        private async Task SendWireMessageAsync(WireMessage msg)
        {
            await _sendLock.WaitAsync();
            try
            {
                if (_writer == null || !_isOnline) return;
                string json = JsonSerializer.Serialize(msg, JsonProtocol.Options);
                await _writer.WriteLineAsync(json);
            }
            catch
            {
                CancelAllPendingResponses();
                CleanupSocket();
                SetOnline(false);
                throw;
            }
            finally
            {
                _sendLock.Release();
            }
        }

        private void TryCompletePendingResponse(string opId, WireMessage response)
        {
            if (_pendingResponses.TryRemove(opId, out var tcs))
            {
                tcs.TrySetResult(response);
            }
        }

        private void CancelAllPendingResponses()
        {
            foreach (string key in _pendingResponses.Keys.ToArray())
            {
                if (_pendingResponses.TryRemove(key, out var tcs))
                {
                    tcs.TrySetCanceled();
                }
            }
        }

        private static string ShortOpId(string opId) => opId[..Math.Min(8, opId.Length)];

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

        private void Log(string text) => LogMessage?.Invoke(text);

        public async ValueTask DisposeAsync()
        {
            Stop();
            _sendLock.Dispose();
            _flushLock.Dispose();
            await Task.CompletedTask;
        }
    }
}
