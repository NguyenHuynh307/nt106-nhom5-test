// =========================================================================
// [FILE 3/4 - CLIENT CORE] apps/client/Services/TcpWarehouseClientService.cs
// VAI TRO: Lop cau noi IWarehouseClientService cho UI, tinh Ton hien thi = ServerCache + Outbox
//          va luu nhat ky dong bo xuong Data\<BranchId>\client.log.
// LUONG CHINH: UI thao tac -> LocalStorageService + TcpSyncClient -> ComputeDisplayProducts -> UI.
// =========================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Warehouse.Client.Network;
using Warehouse.Client.Storage;
using Warehouse.Shared;

namespace Warehouse.Client.Services
{
    public sealed class TcpWarehouseClientService : IWarehouseClientService, IAsyncDisposable
    {
        private readonly string? _dataRootOverride;
        private LocalStorageService? _storage;
        private TcpSyncClient? _syncClient;
        private int _pendingQueueCount;

        public TcpWarehouseClientService() : this(null)
        {
        }

        public TcpWarehouseClientService(string? dataRootOverride)
        {
            _dataRootOverride = dataRootOverride;
        }

        public ConnectionStateKind ConnectionState { get; private set; } = ConnectionStateKind.Offline;
        public string BranchId { get; private set; } = "CN-A";
        public int PendingQueueCount => _pendingQueueCount;
        public string CurrentDataDirectory => EnsureStorage().DataDirectory;

        public event Action<ConnectionStateKind, string>? OnConnectionStateChanged;
        public event Action<IReadOnlyList<InventoryItem>>? OnInventorySnapshot;
        public event Action<InventoryItem>? OnItemUpdated;
        public event Action<int>? OnPendingCountChanged;
        public event Action<ConflictInfo>? OnConflictDetected;
        public event Action<string>? OnLog;

        // [HAM LoadLocalStateOnStartupAsync: doc cache + outbox tu Data\<BranchId>\ ngay khi mo app (D7)]
        public Task LoadLocalStateOnStartupAsync(string branchId)
        {
            BranchId = NormalizeBranchId(branchId);
            _storage = new LocalStorageService(BranchId, _dataRootOverride);

            List<OutboxOperation> outbox = _storage.LoadOutbox();
            _pendingQueueCount = outbox.Count;

            List<InventoryItem> displayItems = ComputeDisplayProducts();
            ConnectionState = ConnectionStateKind.Offline;

            OnConnectionStateChanged?.Invoke(ConnectionStateKind.Offline, "Ngoại tuyến (đã nạp dữ liệu từ đĩa)");
            OnPendingCountChanged?.Invoke(_pendingQueueCount);
            OnInventorySnapshot?.Invoke(displayItems);
            LogAndStore($"Đã nạp dữ liệu đĩa chi nhánh {BranchId}: {displayItems.Count} mặt hàng, {_pendingQueueCount} phiếu chờ.");

            // Neu tat dot ngot luc dang cho chon xung dot doi ten, hien lai hop thoai khi mo app (7.2d).
            OutboxOperation? waitingConflict = outbox.FirstOrDefault(
                o => o.State == OutboxStates.WaitingUser && o.OpType == OperationTypes.Rename);

            if (waitingConflict != null)
            {
                List<ProductItem> serverProducts = _storage.LoadProducts();
                ProductItem? serverItem = serverProducts.FirstOrDefault(
                    p => p.Sku.Equals(waitingConflict.Sku, StringComparison.OrdinalIgnoreCase));

                OnConflictDetected?.Invoke(new ConflictInfo(
                    OpId: waitingConflict.OpId,
                    Sku: waitingConflict.Sku,
                    LocalName: waitingConflict.NewName ?? string.Empty,
                    LocalVersion: waitingConflict.BaseNameVersion,
                    ServerName: serverItem?.Name ?? string.Empty,
                    ServerVersion: serverItem?.NameVersion ?? waitingConflict.BaseNameVersion,
                    DetectedAt: waitingConflict.CreatedAtUtc.ToLocalTime().ToString("HH:mm:ss")));
            }

            return Task.CompletedTask;
        }

        public async Task<ActionResult> ConnectAsync(string host, int port, string branchId)
        {
            if (string.IsNullOrWhiteSpace(host))
                return new ActionResult(false, "IP Server không được để trống.");
            if (port < 1 || port > 65535)
                return new ActionResult(false, "Cổng TCP không hợp lệ.");

            await StopClientInternalAsync();

            BranchId = NormalizeBranchId(branchId);
            _storage = new LocalStorageService(BranchId, _dataRootOverride);

            List<OutboxOperation> outbox = _storage.LoadOutbox();
            _pendingQueueCount = outbox.Count;
            OnPendingCountChanged?.Invoke(_pendingQueueCount);
            OnInventorySnapshot?.Invoke(ComputeDisplayProducts());

            var client = new TcpSyncClient(host.Trim(), port, BranchId, _storage);
            WireClientEvents(client);
            _syncClient = client;

            ConnectionState = ConnectionStateKind.Connecting;
            OnConnectionStateChanged?.Invoke(ConnectionStateKind.Connecting, $"Đang kết nối tới {host.Trim()}:{port}...");

            client.Start();
            return new ActionResult(true, $"Đang kết nối tới {host.Trim()}:{port} (chi nhánh {BranchId})...");
        }

        public async Task DisconnectAsync()
        {
            bool hadClient = _syncClient != null;
            await StopClientInternalAsync();

            ConnectionState = ConnectionStateKind.Offline;
            OnConnectionStateChanged?.Invoke(ConnectionStateKind.Offline, "Ngoại tuyến (đã ngắt kết nối)");
            if (hadClient)
            {
                LogAndStore($"Đã ngắt kết nối máy chủ (chi nhánh {BranchId}).");
            }
        }

        public async Task<ActionResult> RequestFullSyncAsync()
        {
            if (_syncClient == null || !_syncClient.IsOnline)
            {
                return new ActionResult(false, "Đang ngoại tuyến, chưa thể gửi SYNC_FULL tới máy chủ.");
            }

            ConnectionState = ConnectionStateKind.Syncing;
            OnConnectionStateChanged?.Invoke(ConnectionStateKind.Syncing, "Đang gửi yêu cầu đồng bộ toàn bộ...");
            await _syncClient.RequestFullSyncAsync();
            return new ActionResult(true, "Đã gửi yêu cầu SYNC_FULL tới máy chủ.");
        }

        public async Task<ActionResult> SubmitAdjustStockAsync(string sku, int delta)
        {
            if (string.IsNullOrWhiteSpace(sku))
                return new ActionResult(false, "Mã SKU không được để trống.");

            LocalStorageService storage = EnsureStorage();
            var op = new OutboxOperation
            {
                OpId = Guid.NewGuid().ToString("N"),
                ClientId = BranchId,
                OpType = OperationTypes.StockDelta,
                Sku = sku.Trim(),
                Delta = delta,
                State = OutboxStates.Pending,
                CreatedAtUtc = DateTime.UtcNow
            };

            if (_syncClient != null)
            {
                await _syncClient.SubmitOperationAsync(op);
            }
            else
            {
                storage.EnqueueOutbox(op);
                _pendingQueueCount = storage.LoadOutbox().Count;
                OnPendingCountChanged?.Invoke(_pendingQueueCount);
            }

            NotifyDisplayUpdated(op.Sku);
            LogAndStore($"Tạo phiếu {(delta < 0 ? "Bán" : "Nhập")} {op.Sku} (Delta={delta:+#;-#;0}, OpId={op.OpId[..8]}).");
            return new ActionResult(true, $"Đã ghi đĩa phiếu chênh lệch {op.Sku} ({delta:+#;-#;0}).");
        }

        // [HAM SubmitRenameAsync: giu nguyen BaseNameVersion goc neu SKU da co phieu RENAME cho (7.2c)]
        public async Task<ActionResult> SubmitRenameAsync(string sku, string newName, int baseVersion)
        {
            string cleanSku = sku.Trim();
            string cleanName = newName.Trim();
            if (string.IsNullOrWhiteSpace(cleanSku) || string.IsNullOrWhiteSpace(cleanName))
                return new ActionResult(false, "Mã SKU và tên mới không được để trống.");

            LocalStorageService storage = EnsureStorage();
            OutboxOperation? existingPendingRename = storage.LoadOutbox().FirstOrDefault(
                o => o.OpType == OperationTypes.Rename
                  && o.State == OutboxStates.Pending
                  && o.Sku.Equals(cleanSku, StringComparison.OrdinalIgnoreCase));

            if (existingPendingRename != null)
            {
                existingPendingRename.NewName = cleanName;
                existingPendingRename.CreatedAtUtc = DateTime.UtcNow;
                storage.UpdateOutboxOperation(existingPendingRename);

                if (_syncClient != null && _syncClient.IsOnline)
                {
                    _syncClient.TriggerFlushBackground();
                }

                NotifyDisplayUpdated(cleanSku);
                LogAndStore($"Cập nhật phiếu Đổi tên chờ cho {cleanSku} -> '{cleanName}' (giữ BaseVer=v{existingPendingRename.BaseNameVersion}).");
                return new ActionResult(true, $"Đã cập nhật phiếu đổi tên chờ cho {cleanSku}.");
            }

            ProductItem? serverItem = storage.LoadProducts().FirstOrDefault(
                p => p.Sku.Equals(cleanSku, StringComparison.OrdinalIgnoreCase));
            int capturedBaseVersion = serverItem?.NameVersion ?? (baseVersion > 0 ? baseVersion : 1);

            var op = new OutboxOperation
            {
                OpId = Guid.NewGuid().ToString("N"),
                ClientId = BranchId,
                OpType = OperationTypes.Rename,
                Sku = cleanSku,
                NewName = cleanName,
                BaseNameVersion = capturedBaseVersion,
                Resolution = null,
                State = OutboxStates.Pending,
                CreatedAtUtc = DateTime.UtcNow
            };

            if (_syncClient != null)
            {
                await _syncClient.SubmitOperationAsync(op);
            }
            else
            {
                storage.EnqueueOutbox(op);
                _pendingQueueCount = storage.LoadOutbox().Count;
                OnPendingCountChanged?.Invoke(_pendingQueueCount);
            }

            NotifyDisplayUpdated(cleanSku);
            LogAndStore($"Tạo phiếu Đổi tên {cleanSku} -> '{cleanName}' (BaseVer=v{capturedBaseVersion}, OpId={op.OpId[..8]}).");
            return new ActionResult(true, $"Đã ghi đĩa phiếu đổi tên {cleanSku} (dựa trên v{capturedBaseVersion}).");
        }

        public async Task<ActionResult> ResolveConflictAsync(ConflictInfo conflict, ConflictResolutionChoice choice)
        {
            LocalStorageService storage = EnsureStorage();
            OutboxOperation outboxOp = storage.LoadOutbox().FirstOrDefault(o => o.OpId == conflict.OpId)
                ?? new OutboxOperation
                {
                    OpId = conflict.OpId,
                    ClientId = BranchId,
                    OpType = OperationTypes.Rename,
                    Sku = conflict.Sku,
                    BaseNameVersion = conflict.ServerVersion
                };

            if (choice == ConflictResolutionChoice.KeepServer)
            {
                outboxOp.NewName = conflict.ServerName;
                outboxOp.BaseNameVersion = conflict.ServerVersion;
                if (_syncClient != null)
                {
                    await _syncClient.ResolveConflictKeepServerAsync(outboxOp);
                }
                else
                {
                    outboxOp.Resolution = ConflictResolutions.KeepServer;
                    outboxOp.State = OutboxStates.Pending;
                    storage.UpdateOutboxOperation(outboxOp);
                }

                OnInventorySnapshot?.Invoke(ComputeDisplayProducts());
                LogAndStore($"Xử lý xung đột {conflict.Sku}: KEEP_SERVER ('{conflict.ServerName}').");
                return new ActionResult(true, $"Đã chọn giữ tên máy chủ: \"{conflict.ServerName}\".");
            }

            outboxOp.NewName = conflict.LocalName;
            outboxOp.BaseNameVersion = conflict.ServerVersion;

            if (_syncClient != null)
            {
                await _syncClient.ResolveConflictOverwriteAsync(outboxOp);
            }
            else
            {
                outboxOp.Resolution = ConflictResolutions.Overwrite;
                outboxOp.State = OutboxStates.Pending;
                storage.UpdateOutboxOperation(outboxOp);
            }

            OnInventorySnapshot?.Invoke(ComputeDisplayProducts());
            LogAndStore($"Xử lý xung đột {conflict.Sku}: OVERWRITE ('{conflict.LocalName}', dựa trên Server v{conflict.ServerVersion}).");
            return new ActionResult(true, $"Đã gửi ghi đè bằng tên chi nhánh: \"{conflict.LocalName}\".");
        }

        // [HAM ComputeDisplayProducts: NOI DUY NHAT tinh Ton hien thi = ServerCache + tong phieu trong Outbox]
        public List<InventoryItem> ComputeDisplayProducts()
        {
            LocalStorageService storage = EnsureStorage();
            List<ProductItem> serverProducts = storage.LoadProducts();
            List<OutboxOperation> outbox = storage.LoadOutbox();

            var map = serverProducts.ToDictionary(
                p => p.Sku,
                p => new ProductItem
                {
                    Sku = p.Sku,
                    Name = p.Name,
                    Stock = p.Stock,
                    NameVersion = p.NameVersion
                },
                StringComparer.OrdinalIgnoreCase);

            foreach (OutboxOperation op in outbox)
            {
                if (!map.TryGetValue(op.Sku, out ProductItem? item))
                {
                    item = new ProductItem
                    {
                        Sku = op.Sku,
                        Name = op.NewName ?? op.Sku,
                        Stock = 0,
                        NameVersion = op.BaseNameVersion > 0 ? op.BaseNameVersion : 1
                    };
                    map[op.Sku] = item;
                }

                if (op.OpType == OperationTypes.StockDelta)
                {
                    item.Stock += op.Delta;
                }
                else if (op.OpType == OperationTypes.Rename && !string.IsNullOrWhiteSpace(op.NewName))
                {
                    item.Name = op.NewName;
                }
            }

            string nowLabel = DateTime.Now.ToString("HH:mm:ss");
            return map.Values
                .OrderBy(p => p.Sku, StringComparer.OrdinalIgnoreCase)
                .Select(p => new InventoryItem(p.Sku, p.Name, p.Stock, p.NameVersion, nowLabel))
                .ToList();
        }

        private async Task StopClientInternalAsync()
        {
            if (_syncClient != null)
            {
                UnwireClientEvents(_syncClient);
                await _syncClient.DisposeAsync();
                _syncClient = null;
            }
        }

        private void WireClientEvents(TcpSyncClient client)
        {
            client.OnlineStatusChanged += HandleOnlineStatusChanged;
            client.SnapshotReceived += HandleSnapshotReceived;
            client.ProductUpdated += HandleProductUpdated;
            client.ConflictReceived += HandleConflictReceived;
            client.OutboxCountChanged += HandleOutboxCountChanged;
            client.LogMessage += HandleLogMessage;
        }

        private void UnwireClientEvents(TcpSyncClient client)
        {
            client.OnlineStatusChanged -= HandleOnlineStatusChanged;
            client.SnapshotReceived -= HandleSnapshotReceived;
            client.ProductUpdated -= HandleProductUpdated;
            client.ConflictReceived -= HandleConflictReceived;
            client.OutboxCountChanged -= HandleOutboxCountChanged;
            client.LogMessage -= HandleLogMessage;
        }

        private void HandleOnlineStatusChanged(bool online)
        {
            ConnectionState = online ? ConnectionStateKind.Online : ConnectionStateKind.Offline;
            string statusText = online
                ? $"Trực tuyến (Chi nhánh {BranchId})"
                : $"Ngoại tuyến (Đang lưu cục bộ - Chi nhánh {BranchId})";
            OnConnectionStateChanged?.Invoke(ConnectionState, statusText);
        }

        private void HandleSnapshotReceived(List<ProductItem> _)
        {
            if (ConnectionState == ConnectionStateKind.Syncing)
            {
                ConnectionState = ConnectionStateKind.Online;
                OnConnectionStateChanged?.Invoke(ConnectionStateKind.Online, $"Trực tuyến (Đã đồng bộ - Chi nhánh {BranchId})");
            }
            OnInventorySnapshot?.Invoke(ComputeDisplayProducts());
        }

        private void HandleProductUpdated(ProductItem item)
        {
            NotifyDisplayUpdated(item.Sku);
        }

        private void HandleOutboxCountChanged(int count)
        {
            _pendingQueueCount = count;
            OnPendingCountChanged?.Invoke(count);
        }

        private void HandleConflictReceived(WireMessage msg)
        {
            LocalStorageService storage = EnsureStorage();
            OutboxOperation? op = !string.IsNullOrEmpty(msg.OpId)
                ? storage.LoadOutbox().FirstOrDefault(o => o.OpId == msg.OpId)
                : null;

            var info = new ConflictInfo(
                OpId: msg.OpId ?? Guid.NewGuid().ToString("N"),
                Sku: msg.Sku ?? string.Empty,
                LocalName: msg.LocalName ?? op?.NewName ?? string.Empty,
                LocalVersion: op?.BaseNameVersion ?? (msg.ServerVersion ?? 1),
                ServerName: msg.ServerName ?? string.Empty,
                ServerVersion: msg.ServerVersion ?? 1,
                DetectedAt: DateTime.Now.ToString("HH:mm:ss"));

            OnConflictDetected?.Invoke(info);
        }

        private void HandleLogMessage(string line) => LogAndStore(line);

        private void LogAndStore(string line)
        {
            _storage?.AppendLog(line);
            OnLog?.Invoke(line);
        }

        private void NotifyDisplayUpdated(string sku)
        {
            List<InventoryItem> all = ComputeDisplayProducts();
            InventoryItem? target = all.FirstOrDefault(p => p.Sku.Equals(sku, StringComparison.OrdinalIgnoreCase));
            if (target != null)
            {
                OnItemUpdated?.Invoke(target);
            }
            else
            {
                OnInventorySnapshot?.Invoke(all);
            }
        }

        private LocalStorageService EnsureStorage()
        {
            _storage ??= new LocalStorageService(BranchId, _dataRootOverride);
            return _storage;
        }

        private static string NormalizeBranchId(string branchId)
            => string.IsNullOrWhiteSpace(branchId) ? "CN-A" : branchId.Trim();

        public async ValueTask DisposeAsync()
        {
            await DisconnectAsync();
        }
    }
}
