// =========================================================================
// [FILE 3/5 - UI] apps/ui/Services/UiPreviewClientService.cs — MO PHONG CUC BO UI
// VAI TRO: Chi chay tren RAM de xem truoc va thu nghiem giao dien cua Nguyen.
// Khong dung Socket hay hang cho o dia that (phan do do Nhat Minh cai dat).
// =========================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Warehouse.Shared;

namespace Warehouse.DesktopUI.Services
{
    public sealed class UiPreviewClientService : IWarehouseClientService
    {
        private readonly List<InventoryItem> _items = new()
        {
            new InventoryItem("SKU-100", "Bút bi Thiên Long", 50, 1, DateTime.Now.ToString("HH:mm:ss")),
            new InventoryItem("SKU-101", "Vở 200 trang", 30, 1, DateTime.Now.ToString("HH:mm:ss")),
            new InventoryItem("SKU-102", "Thước kẻ 20cm", 25, 1, DateTime.Now.ToString("HH:mm:ss"))
        };

        public ConnectionStateKind ConnectionState { get; private set; } = ConnectionStateKind.Offline;
        public string BranchId { get; private set; } = "CN-A";
        public int PendingQueueCount { get; private set; }
        public bool IsPreviewMode => true;

        public event Action<ConnectionStateKind, string>? OnConnectionStateChanged;
        public event Action<IReadOnlyList<InventoryItem>>? OnInventorySnapshot;
        public event Action<InventoryItem>? OnItemUpdated;
        public event Action<int>? OnPendingCountChanged;
        public event Action<ConflictInfo>? OnConflictDetected;
        public event Action<string>? OnLog;

        public Task LoadLocalStateOnStartupAsync(string branchId)
        {
            BranchId = branchId;
            OnLog?.Invoke("[XEM TRƯỚC UI - CHƯA NỐI MẠNG THẬT] Khởi tạo bảng dữ liệu mẫu cục bộ.");
            OnConnectionStateChanged?.Invoke(ConnectionState, "Chưa kết nối máy chủ (chế độ xem trước UI)");
            OnPendingCountChanged?.Invoke(PendingQueueCount);
            OnInventorySnapshot?.Invoke(_items.ToList());
            return Task.CompletedTask;
        }

        public async Task<ActionResult> ConnectAsync(string host, int port, string branchId)
        {
            BranchId = branchId;
            ConnectionState = ConnectionStateKind.Connecting;
            OnConnectionStateChanged?.Invoke(ConnectionState, $"Đang mô phỏng kết nối tới {host}:{port}...");
            await Task.Delay(250);

            ConnectionState = ConnectionStateKind.Online;
            if (PendingQueueCount > 0)
            {
                OnLog?.Invoke($"[XEM TRƯỚC UI] Mô phỏng đồng bộ xong {PendingQueueCount} phiếu trong RAM.");
                PendingQueueCount = 0;
                OnPendingCountChanged?.Invoke(PendingQueueCount);
            }

            OnConnectionStateChanged?.Invoke(ConnectionState, $"Trực tuyến (Xem trước UI tại {host}:{port})");
            OnInventorySnapshot?.Invoke(_items.ToList());
            OnLog?.Invoke($"[XEM TRƯỚC UI] Đã nạp tồn kho mẫu cho chi nhánh {BranchId}.");
            return new ActionResult(true, "Đã vào chế độ xem trước trực tuyến.");
        }

        public Task DisconnectAsync()
        {
            ConnectionState = ConnectionStateKind.Offline;
            OnConnectionStateChanged?.Invoke(ConnectionState, "Ngoại tuyến (ngắt kết nối mô phỏng)");
            OnLog?.Invoke("[XEM TRƯỚC UI] Đã chuyển sang trạng thái Ngoại tuyến. Thao tác mới sẽ đếm tạm vào hàng chờ UI.");
            return Task.CompletedTask;
        }

        public async Task<ActionResult> RequestFullSyncAsync()
        {
            if (ConnectionState == ConnectionStateKind.Offline)
            {
                return new ActionResult(false, "Đang ngoại tuyến, không thể đồng bộ máy chủ.");
            }

            ConnectionState = ConnectionStateKind.Syncing;
            OnConnectionStateChanged?.Invoke(ConnectionState, "Đang đồng bộ danh sách mẫu...");
            await Task.Delay(200);
            PendingQueueCount = 0;
            OnPendingCountChanged?.Invoke(PendingQueueCount);
            ConnectionState = ConnectionStateKind.Online;
            OnConnectionStateChanged?.Invoke(ConnectionState, "Trực tuyến (Xem trước UI)");
            OnInventorySnapshot?.Invoke(_items.ToList());
            return new ActionResult(true, "Đã đồng bộ dữ liệu mẫu.");
        }

        public Task<ActionResult> SubmitAdjustStockAsync(string sku, int delta)
        {
            int idx = _items.FindIndex(x => string.Equals(x.Sku, sku, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) return Task.FromResult(new ActionResult(false, $"Không tìm thấy mã {sku}."));

            var cur = _items[idx];
            var updated = cur with
            {
                Quantity = cur.Quantity + delta,
                Version = cur.Version + 1,
                UpdatedAt = DateTime.Now.ToString("HH:mm:ss")
            };
            _items[idx] = updated;
            OnItemUpdated?.Invoke(updated);

            if (ConnectionState == ConnectionStateKind.Offline)
            {
                PendingQueueCount++;
                OnPendingCountChanged?.Invoke(PendingQueueCount);
                OnLog?.Invoke($"[XEM TRƯỚC UI - NGOẠI TUYẾN] Tạo phiếu chênh lệch {sku} ({delta:+#;-#;0}), chờ kết nối.");
            }
            else
            {
                OnLog?.Invoke($"[XEM TRƯỚC UI - TRỰC TUYẾN] Gửi phiếu chênh lệch {sku} ({delta:+#;-#;0}) -> tồn mẫu {updated.Quantity}.");
            }

            return Task.FromResult(new ActionResult(true, "Đã cập nhật phiếu xem trước."));
        }

        public Task<ActionResult> SubmitRenameAsync(string sku, string newName, int baseVersion)
        {
            int idx = _items.FindIndex(x => string.Equals(x.Sku, sku, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) return Task.FromResult(new ActionResult(false, $"Không tìm thấy mã {sku}."));

            var cur = _items[idx];
            var updated = cur with
            {
                Name = newName,
                Version = cur.Version + 1,
                UpdatedAt = DateTime.Now.ToString("HH:mm:ss")
            };
            _items[idx] = updated;
            OnItemUpdated?.Invoke(updated);

            if (ConnectionState == ConnectionStateKind.Offline)
            {
                PendingQueueCount++;
                OnPendingCountChanged?.Invoke(PendingQueueCount);
            }

            OnLog?.Invoke($"[XEM TRƯỚC UI] Đổi tên {sku} (base v{baseVersion}) -> \"{newName}\".");
            return Task.FromResult(new ActionResult(true, "Đã cập nhật tên trong chế độ xem trước."));
        }

        public Task<ActionResult> ResolveConflictAsync(ConflictInfo conflict, ConflictResolutionChoice choice, string? customName = null)
        {
            string resolved = choice switch
            {
                ConflictResolutionChoice.KeepLocal => conflict.LocalName,
                ConflictResolutionChoice.CustomName when !string.IsNullOrWhiteSpace(customName) => customName.Trim(),
                _ => conflict.ServerName
            };

            int idx = _items.FindIndex(x => string.Equals(x.Sku, conflict.Sku, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                var updated = _items[idx] with
                {
                    Name = resolved,
                    Version = Math.Max(_items[idx].Version, conflict.ServerVersion) + 1,
                    UpdatedAt = DateTime.Now.ToString("HH:mm:ss")
                };
                _items[idx] = updated;
                OnItemUpdated?.Invoke(updated);
            }

            OnLog?.Invoke($"[XEM TRƯỚC UI] Đã xử lý xung đột {conflict.Sku} theo lựa chọn {choice} -> \"{resolved}\".");
            return Task.FromResult(new ActionResult(true, $"Đã chọn tên \"{resolved}\"."));
        }

        public void TriggerSampleConflictForUiCheck(string sku)
        {
            var cur = _items.FirstOrDefault(x => string.Equals(x.Sku, sku, StringComparison.OrdinalIgnoreCase)) ?? _items[0];
            var sample = new ConflictInfo(
                OpId: Guid.NewGuid().ToString("N"),
                Sku: cur.Sku,
                LocalName: "Bút bi xanh",
                LocalVersion: cur.Version,
                ServerName: "Bút bi xanh Thiên Long",
                ServerVersion: cur.Version + 1,
                DetectedAt: DateTime.Now.ToString("HH:mm:ss")
            );
            OnConflictDetected?.Invoke(sample);
        }
    }
}
