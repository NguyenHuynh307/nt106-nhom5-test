// =========================================================================
// [FILE 4/5 - UI] apps/ui/Forms/FrmMain.cs — GIAO DIEN CHINH CUA NGUYEN
// LUONG CHINH: Nhan thao tac (Ket noi / Ban / Nhap / Doi ten / Xuat N phieu)
//              -> goi IWarehouseClientService -> lang nghe event qua RunOnUi.
// =========================================================================
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Warehouse.DesktopUI.Services;
using Warehouse.DesktopUI.UI;
using Warehouse.Shared;

namespace Warehouse.DesktopUI.Forms
{
    public sealed class FrmMain : Form
    {
        private readonly IWarehouseClientService _service;
        private readonly List<InventoryItem> _items = new();
        private string? _lastSelectedSku;
        private bool _handlingConflict;

        // Thanh ket noi & trang thai
        private readonly TextBox _txtHost = new() { Text = "127.0.0.1", Width = 135 };
        private readonly NumericUpDown _nudPort = new() { Minimum = 1024, Maximum = 65535, Value = 5000, Width = 80 };
        private readonly TextBox _txtBranch = new() { Text = "CN-A", Width = 85 };
        private readonly Button _btnConnect = new() { Text = "Kết nối" };
        private readonly Button _btnDisconnect = new() { Text = "Ngắt kết nối" };
        private readonly Button _btnSync = new() { Text = "Đồng bộ lại" };
        private readonly Label _lblConnBadge = new();
        private readonly Label _lblPendingBadge = new();
        private readonly Label _lblPreviewBanner = new();
        private readonly Label _lblActionStatus = new();

        // Bang ton kho (trai)
        private readonly DataGridView _dgvInventory = new();

        // Thao tac nghiep vu (phai)
        private readonly Label _lblSelectedSku = new();
        private readonly Label _lblSelectedDetail = new();
        private readonly NumericUpDown _nudQty = new() { Minimum = 1, Maximum = 1000, Value = 5, Width = 95 };
        private readonly Button _btnSell = new() { Text = "Bán hàng (-SL)" };
        private readonly Button _btnRestock = new() { Text = "Nhập hàng (+SL)" };
        private readonly NumericUpDown _nudBatchCount = new() { Minimum = 1, Maximum = 50, Value = 5, Width = 80 };
        private readonly Button _btnBatchSell = new() { Text = "Xuất nhanh N phiếu (-1/phiếu)" };
        private readonly TextBox _txtNewName = new() { Width = 240 };
        private readonly Button _btnRename = new() { Text = "Đổi tên mặt hàng" };
        private readonly Button _btnTestConflictUi = new() { Text = "Xem thử hộp thoại xung đột (D4)" };

        // Nhat ky (duoi)
        private readonly TextBox _txtLog = new();
        private readonly Button _btnClearLog = new() { Text = "Xóa nhật ký" };

        public FrmMain(IWarehouseClientService service)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            Text = "Kho hàng ngoại tuyến — Chi nhánh Desktop (NT106 Nhóm 5)";
            UiTheme.ApplyFormBase(this, new Size(1040, 700));
            Size = new Size(1120, 740);

            BuildLayout();
            WireServiceEvents();

            Shown += async (_, _) =>
            {
                string branch = string.IsNullOrWhiteSpace(_txtBranch.Text) ? "CN-A" : _txtBranch.Text.Trim();
                await _service.LoadLocalStateOnStartupAsync(branch);
            };
            FormClosing += async (_, _) =>
            {
                UnwireServiceEvents();
                try { await _service.DisconnectAsync(); } catch { }
            };
        }

        private void BuildLayout()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14),
                ColumnCount = 1,
                RowCount = 3
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 68f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 32f));

            root.Controls.Add(BuildTopCard(), 0, 0);
            root.Controls.Add(BuildMiddleArea(), 0, 1);
            root.Controls.Add(BuildLogCard(), 0, 2);

            Controls.Add(root);
        }

        private Control BuildTopCard()
        {
            var card = new Panel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 0, 0, 12) };
            UiTheme.StyleCard(card, 14);

            var stack = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 3
            };
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Hang 1: Tieu de + Badge Trang thai + Hang cho
            var headerRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblTitle = new Label
            {
                AutoSize = true,
                Font = UiTheme.FontTitle,
                Text = "Quản lý tồn kho chi nhánh",
                Margin = new Padding(0, 2, 18, 4)
            };

            _lblConnBadge.AutoSize = true;
            _lblConnBadge.Font = UiTheme.FontButton;
            _lblConnBadge.Padding = new Padding(10, 5, 10, 5);
            _lblConnBadge.Margin = new Padding(0, 2, 10, 4);

            _lblPendingBadge.AutoSize = true;
            _lblPendingBadge.Font = UiTheme.FontButton;
            _lblPendingBadge.Padding = new Padding(10, 5, 10, 5);
            _lblPendingBadge.BackColor = UiTheme.WarningSoft;
            _lblPendingBadge.ForeColor = UiTheme.Warning;
            _lblPendingBadge.Text = "Hàng chờ chưa gửi: 0 phiếu";
            _lblPendingBadge.Margin = new Padding(0, 2, 10, 4);

            _lblPreviewBanner.AutoSize = true;
            _lblPreviewBanner.Font = UiTheme.FontSmall;
            _lblPreviewBanner.ForeColor = UiTheme.Accent;
            _lblPreviewBanner.BackColor = UiTheme.AccentSoft;
            _lblPreviewBanner.Padding = new Padding(8, 6, 8, 6);
            _lblPreviewBanner.Text = "Chế độ xem trước giao diện (chưa nối Socket/CSDL thật)";
            _lblPreviewBanner.Visible = _service.IsPreviewMode;
            _lblPreviewBanner.Margin = new Padding(0, 2, 0, 4);

            headerRow.Controls.AddRange(new Control[] { lblTitle, _lblConnBadge, _lblPendingBadge, _lblPreviewBanner });

            // Hang 2: IP, Port, Chi nhanh, Nut ket noi
            var connRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 4)
            };

            UiTheme.StyleInput(_txtHost);
            UiTheme.StyleInput(_nudPort);
            UiTheme.StyleInput(_txtBranch);
            UiTheme.StylePrimaryButton(_btnConnect, 96, 36);
            UiTheme.StyleSecondaryButton(_btnDisconnect, 110, 36);
            UiTheme.StyleSecondaryButton(_btnSync, 110, 36);

            _btnConnect.Margin = new Padding(12, 0, 6, 0);
            _btnDisconnect.Margin = new Padding(0, 0, 6, 0);
            _btnSync.Margin = new Padding(0, 0, 12, 0);

            _btnConnect.Click += OnConnectClick;
            _btnDisconnect.Click += OnDisconnectClick;
            _btnSync.Click += OnSyncClick;

            connRow.Controls.Add(MakeInlineField("IP Server:", _txtHost));
            connRow.Controls.Add(MakeInlineField("Cổng:", _nudPort));
            connRow.Controls.Add(MakeInlineField("Chi nhánh:", _txtBranch));
            connRow.Controls.Add(_btnConnect);
            connRow.Controls.Add(_btnDisconnect);
            connRow.Controls.Add(_btnSync);

            // Hang 3: Trang thai thao tac gan nhat
            UiTheme.SetStatus(_lblActionStatus, "Sẵn sàng.", StatusKind.Idle);
            _lblActionStatus.Margin = new Padding(0, 4, 0, 0);

            stack.Controls.Add(headerRow, 0, 0);
            stack.Controls.Add(connRow, 0, 1);
            stack.Controls.Add(_lblActionStatus, 0, 2);
            card.Controls.Add(stack);

            UpdateConnectionBadge(ConnectionStateKind.Offline, "Ngoại tuyến");
            return card;
        }

        private Control BuildMiddleArea()
        {
            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 12)
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 63f));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37f));

            // Trai: Bang ton kho
            var gridCard = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 0) };
            UiTheme.StyleCard(gridCard, 14);
            var gridLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            gridLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            gridLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var lblGrid = new Label
            {
                AutoSize = true,
                Font = UiTheme.FontHeading,
                Text = "Bảng tồn kho hiện tại",
                Margin = new Padding(0, 0, 0, 8)
            };

            UiTheme.StyleGrid(_dgvInventory, allowEdit: false);
            _dgvInventory.Dock = DockStyle.Fill;
            _dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { Name = "colSku", HeaderText = "Mã SKU", FillWeight = 18 });
            _dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { Name = "colName", HeaderText = "Tên mặt hàng", FillWeight = 36 });
            _dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { Name = "colQty", HeaderText = "Tồn kho", FillWeight = 14 });
            _dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { Name = "colVer", HeaderText = "Phiên bản", FillWeight = 14 });
            _dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { Name = "colTime", HeaderText = "Cập nhật lúc", FillWeight = 18 });
            _dgvInventory.SelectionChanged += (_, _) => SyncSelectionToRightPanel();

            gridLayout.Controls.Add(lblGrid, 0, 0);
            gridLayout.Controls.Add(_dgvInventory, 0, 1);
            gridCard.Controls.Add(gridLayout);

            // Phai: Ban/Nhap, Tao nhieu phieu, Doi ten
            var actionCard = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2, 0, 0, 0) };
            UiTheme.StyleCard(actionCard, 14);
            var actionFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true
            };

            var lblActTitle = new Label
            {
                AutoSize = true,
                Font = UiTheme.FontHeading,
                Text = "Thao tác tại chi nhánh",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblSelectedSku.AutoSize = true;
            _lblSelectedSku.Font = UiTheme.FontButton;
            _lblSelectedSku.ForeColor = UiTheme.Accent;
            _lblSelectedSku.Text = "Chưa chọn mặt hàng";
            _lblSelectedSku.Margin = new Padding(0, 0, 0, 2);

            _lblSelectedDetail.AutoSize = true;
            _lblSelectedDetail.Font = UiTheme.FontSmall;
            _lblSelectedDetail.ForeColor = UiTheme.TextSecondary;
            _lblSelectedDetail.Text = "Chọn một dòng ở bảng bên trái để bán, nhập hoặc đổi tên.";
            _lblSelectedDetail.Margin = new Padding(0, 0, 0, 12);

            // Khoi 1: Ban / Nhap theo so chenh Delta
            var lblDeltaHdr = new Label
            {
                AutoSize = true,
                Font = UiTheme.FontButton,
                Text = "1. Bán hàng / Nhập hàng (gửi số chênh):",
                Margin = new Padding(0, 0, 0, 6)
            };
            UiTheme.StyleInput(_nudQty);
            var qtyRow = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 12) };
            UiTheme.StylePrimaryButton(_btnSell, 126, 36);
            UiTheme.StyleSecondaryButton(_btnRestock, 130, 36);
            _nudQty.Margin = new Padding(0, 5, 8, 4);
            _btnSell.Margin = new Padding(0, 0, 6, 4);
            _btnRestock.Margin = new Padding(0, 0, 0, 4);
            _btnSell.Click += async (_, _) => await AdjustSelectedStockAsync(-(int)_nudQty.Value, _btnSell);
            _btnRestock.Click += async (_, _) => await AdjustSelectedStockAsync((int)_nudQty.Value, _btnRestock);
            qtyRow.Controls.AddRange(new Control[] { _nudQty, _btnSell, _btnRestock });

            // Khoi 2: Tao nhanh N phieu (D5, D7)
            var lblBatchHdr = new Label
            {
                AutoSize = true,
                Font = UiTheme.FontButton,
                Text = "2. Tạo nhanh nhiều phiếu xuất (kiểm thử D5 / D7):",
                Margin = new Padding(0, 0, 0, 6)
            };
            UiTheme.StyleInput(_nudBatchCount);
            UiTheme.StyleSecondaryButton(_btnBatchSell, 220, 36);
            var batchRow = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 12) };
            _nudBatchCount.Margin = new Padding(0, 5, 8, 4);
            _btnBatchSell.Click += OnBatchSellClick;
            batchRow.Controls.AddRange(new Control[] { _nudBatchCount, _btnBatchSell });

            // Khoi 3: Doi ten kem BaseVersion (D4)
            var lblRenameHdr = new Label
            {
                AutoSize = true,
                Font = UiTheme.FontButton,
                Text = "3. Đổi tên mặt hàng (kiểm tra phiên bản):",
                Margin = new Padding(0, 0, 0, 6)
            };
            UiTheme.StyleInput(_txtNewName);
            _txtNewName.PlaceholderText = "Nhập tên mới...";
            _txtNewName.Margin = new Padding(0, 0, 0, 6);
            UiTheme.StyleSecondaryButton(_btnRename, 150, 36);
            _btnRename.Margin = new Padding(0, 0, 0, 12);
            _btnRename.Click += OnRenameClick;

            // Nut thu nghiem hop thoai xung dot (chi hien khi o che do xem truoc UI)
            UiTheme.StyleDangerButton(_btnTestConflictUi, 230, 36);
            _btnTestConflictUi.Visible = _service.IsPreviewMode;
            _btnTestConflictUi.Click += (_, _) =>
            {
                if (_service is UiPreviewClientService preview)
                {
                    string sku = GetSelectedItem()?.Sku ?? "SKU-100";
                    preview.TriggerSampleConflictForUiCheck(sku);
                }
            };

            actionFlow.Controls.AddRange(new Control[]
            {
                lblActTitle, _lblSelectedSku, _lblSelectedDetail,
                lblDeltaHdr, qtyRow,
                lblBatchHdr, batchRow,
                lblRenameHdr, _txtNewName, _btnRename,
                _btnTestConflictUi
            });
            actionCard.Controls.Add(actionFlow);

            split.Controls.Add(gridCard, 0, 0);
            split.Controls.Add(actionCard, 1, 0);
            return split;
        }

        private Control BuildLogCard()
        {
            var card = new Panel { Dock = DockStyle.Fill };
            UiTheme.StyleCard(card, 14);
            var tbl = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var lbl = new Label
            {
                AutoSize = true,
                Font = UiTheme.FontHeading,
                Text = "Nhật ký đồng bộ & thông điệp",
                Margin = new Padding(0, 0, 0, 6)
            };
            UiTheme.StyleSecondaryButton(_btnClearLog, 96, 30);
            _btnClearLog.Margin = new Padding(0, 0, 0, 6);
            _btnClearLog.Click += (_, _) => _txtLog.Clear();

            UiTheme.StyleLogBox(_txtLog);
            _txtLog.Dock = DockStyle.Fill;

            tbl.Controls.Add(lbl, 0, 0);
            tbl.Controls.Add(_btnClearLog, 1, 0);
            tbl.Controls.Add(_txtLog, 0, 1);
            tbl.SetColumnSpan(_txtLog, 2);
            card.Controls.Add(tbl);
            return card;
        }

        private static Control MakeInlineField(string labelText, Control input)
        {
            var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 10, 2) };
            var lbl = new Label
            {
                AutoSize = true,
                Font = UiTheme.FontBody,
                Text = labelText,
                Margin = new Padding(0, 5, 4, 0)
            };
            input.Margin = new Padding(0, 2, 0, 0);
            p.Controls.Add(lbl);
            p.Controls.Add(input);
            return p;
        }

        private void WireServiceEvents()
        {
            _service.OnConnectionStateChanged += HandleConnectionChanged;
            _service.OnInventorySnapshot += HandleInventorySnapshot;
            _service.OnItemUpdated += HandleItemUpdated;
            _service.OnPendingCountChanged += HandlePendingCountChanged;
            _service.OnConflictDetected += HandleConflictDetected;
            _service.OnLog += HandleLog;
        }

        private void UnwireServiceEvents()
        {
            _service.OnConnectionStateChanged -= HandleConnectionChanged;
            _service.OnInventorySnapshot -= HandleInventorySnapshot;
            _service.OnItemUpdated -= HandleItemUpdated;
            _service.OnPendingCountChanged -= HandlePendingCountChanged;
            _service.OnConflictDetected -= HandleConflictDetected;
            _service.OnLog -= HandleLog;
        }

        private void HandleConnectionChanged(ConnectionStateKind state, string message)
        {
            UiTheme.RunOnUi(this, () => UpdateConnectionBadge(state, message));
        }

        private void HandleInventorySnapshot(IReadOnlyList<InventoryItem> items)
        {
            UiTheme.RunOnUi(this, () =>
            {
                string? keepSku = GetSelectedItem()?.Sku;
                _items.Clear();
                _items.AddRange(items);
                RefreshGrid(keepSku);
            });
        }

        private void HandleItemUpdated(InventoryItem item)
        {
            UiTheme.RunOnUi(this, () =>
            {
                string? keepSku = GetSelectedItem()?.Sku ?? item.Sku;
                int idx = _items.FindIndex(x => string.Equals(x.Sku, item.Sku, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) _items[idx] = item;
                else _items.Add(item);
                RefreshGrid(keepSku);
            });
        }

        private void HandlePendingCountChanged(int count)
        {
            UiTheme.RunOnUi(this, () =>
            {
                _lblPendingBadge.Text = $"Hàng chờ chưa gửi: {count} phiếu";
                if (count > 0)
                {
                    _lblPendingBadge.BackColor = UiTheme.WarningSoft;
                    _lblPendingBadge.ForeColor = UiTheme.Warning;
                }
                else
                {
                    _lblPendingBadge.BackColor = UiTheme.SuccessSoft;
                    _lblPendingBadge.ForeColor = UiTheme.Success;
                }
            });
        }

        private void HandleConflictDetected(ConflictInfo conflict)
        {
            UiTheme.RunOnUi(this, async () => await ShowConflictDialogAsync(conflict));
        }

        private void HandleLog(string line) => UiTheme.AppendLog(_txtLog, line);

        private async Task ShowConflictDialogAsync(ConflictInfo conflict)
        {
            if (_handlingConflict || IsDisposed) return;
            _handlingConflict = true;
            try
            {
                using var dlg = new FrmConflictDialog(conflict);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    var res = await _service.ResolveConflictAsync(conflict, dlg.SelectedChoice, dlg.FinalName);
                    UiTheme.SetStatus(_lblActionStatus, res.Message, res.Success ? StatusKind.Success : StatusKind.Error);
                }
                else
                {
                    UiTheme.AppendLog(_txtLog, $"Người dùng tạm hoãn xử lý xung đột cho {conflict.Sku}.");
                }
            }
            finally
            {
                _handlingConflict = false;
            }
        }

        private void UpdateConnectionBadge(ConnectionStateKind state, string message)
        {
            switch (state)
            {
                case ConnectionStateKind.Online:
                    _lblConnBadge.Text = "TRẠNG THÁI: TRỰC TUYẾN";
                    _lblConnBadge.BackColor = UiTheme.SuccessSoft;
                    _lblConnBadge.ForeColor = UiTheme.Success;
                    UiTheme.SetStatus(_lblActionStatus, message, StatusKind.Success);
                    break;
                case ConnectionStateKind.Connecting:
                case ConnectionStateKind.Syncing:
                    _lblConnBadge.Text = state == ConnectionStateKind.Connecting
                        ? "TRẠNG THÁI: ĐANG KẾT NỐI..."
                        : "TRẠNG THÁI: ĐANG ĐỒNG BỘ...";
                    _lblConnBadge.BackColor = UiTheme.WarningSoft;
                    _lblConnBadge.ForeColor = UiTheme.Warning;
                    UiTheme.SetStatus(_lblActionStatus, message, StatusKind.Loading);
                    break;
                default:
                    _lblConnBadge.Text = "TRẠNG THÁI: NGOẠI TUYẾN";
                    _lblConnBadge.BackColor = UiTheme.ErrorSoft;
                    _lblConnBadge.ForeColor = UiTheme.Error;
                    UiTheme.SetStatus(_lblActionStatus, message, StatusKind.Warning);
                    break;
            }
        }

        private void RefreshGrid(string? selectSku)
        {
            _dgvInventory.Rows.Clear();
            int targetRow = -1;
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                int rowIdx = _dgvInventory.Rows.Add(it.Sku, it.Name, it.Quantity, $"v{it.Version}", it.UpdatedAt);
                _dgvInventory.Rows[rowIdx].Tag = it;
                if (selectSku != null && string.Equals(it.Sku, selectSku, StringComparison.OrdinalIgnoreCase))
                {
                    targetRow = rowIdx;
                }
            }

            if (_dgvInventory.Rows.Count > 0)
            {
                int pick = targetRow >= 0 ? targetRow : 0;
                _dgvInventory.ClearSelection();
                _dgvInventory.Rows[pick].Selected = true;
            }
            SyncSelectionToRightPanel();
        }

        private InventoryItem? GetSelectedItem()
        {
            if (_dgvInventory.SelectedRows.Count == 0) return null;
            return _dgvInventory.SelectedRows[0].Tag as InventoryItem;
        }

        private void SyncSelectionToRightPanel()
        {
            var item = GetSelectedItem();
            if (item == null)
            {
                _lblSelectedSku.Text = "Chưa chọn mặt hàng";
                _lblSelectedDetail.Text = "Chọn một dòng ở bảng bên trái để thao tác.";
                return;
            }

            _lblSelectedSku.Text = $"{item.Sku} — {item.Name}";
            _lblSelectedDetail.Text = $"Tồn hiện tại: {item.Quantity} | Phiên bản: v{item.Version} | Cập nhật: {item.UpdatedAt}";
            if (!string.Equals(_lastSelectedSku, item.Sku, StringComparison.OrdinalIgnoreCase))
            {
                _lastSelectedSku = item.Sku;
                _txtNewName.Text = item.Name;
            }
        }

        private async void OnConnectClick(object? sender, EventArgs e)
        {
            string host = _txtHost.Text.Trim();
            string branch = _txtBranch.Text.Trim();
            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(branch))
            {
                UiTheme.SetStatus(_lblActionStatus, "Vui lòng nhập đầy đủ IP Server và mã chi nhánh.", StatusKind.Error);
                return;
            }

            int port = (int)_nudPort.Value;
            await UiTheme.RunActionAsync(_btnConnect, "Đang nối...", _lblActionStatus, async () =>
            {
                var res = await _service.ConnectAsync(host, port, branch);
                UiTheme.SetStatus(_lblActionStatus, res.Message, res.Success ? StatusKind.Success : StatusKind.Error);
            });
        }

        private async void OnDisconnectClick(object? sender, EventArgs e)
        {
            await UiTheme.RunActionAsync(_btnDisconnect, "Đang ngắt...", _lblActionStatus, async () =>
            {
                await _service.DisconnectAsync();
                UiTheme.SetStatus(_lblActionStatus, "Đã ngắt kết nối.", StatusKind.Warning);
            });
        }

        private async void OnSyncClick(object? sender, EventArgs e)
        {
            await UiTheme.RunActionAsync(_btnSync, "Đang đồng bộ...", _lblActionStatus, async () =>
            {
                var res = await _service.RequestFullSyncAsync();
                UiTheme.SetStatus(_lblActionStatus, res.Message, res.Success ? StatusKind.Success : StatusKind.Error);
            });
        }

        private async Task AdjustSelectedStockAsync(int delta, Button sourceBtn)
        {
            var item = GetSelectedItem();
            if (item == null)
            {
                UiTheme.SetStatus(_lblActionStatus, "Vui lòng chọn một mặt hàng trong bảng.", StatusKind.Warning);
                return;
            }

            await UiTheme.RunActionAsync(sourceBtn, "Đang tạo phiếu...", _lblActionStatus, async () =>
            {
                var res = await _service.SubmitAdjustStockAsync(item.Sku, delta);
                UiTheme.SetStatus(_lblActionStatus, res.Message, res.Success ? StatusKind.Success : StatusKind.Error);
            });
        }

        private async void OnBatchSellClick(object? sender, EventArgs e)
        {
            var item = GetSelectedItem();
            if (item == null)
            {
                UiTheme.SetStatus(_lblActionStatus, "Vui lòng chọn một mặt hàng để tạo hàng loạt phiếu xuất.", StatusKind.Warning);
                return;
            }

            int count = (int)_nudBatchCount.Value;
            await UiTheme.RunActionAsync(_btnBatchSell, $"Đang tạo {count} phiếu...", _lblActionStatus, async () =>
            {
                int ok = 0;
                for (int i = 0; i < count; i++)
                {
                    var res = await _service.SubmitAdjustStockAsync(item.Sku, -1);
                    if (res.Success) ok++;
                }
                UiTheme.SetStatus(_lblActionStatus, $"Đã tạo {ok}/{count} phiếu xuất (-1/phiếu) cho {item.Sku}.",
                    ok == count ? StatusKind.Success : StatusKind.Warning);
            });
        }

        private async void OnRenameClick(object? sender, EventArgs e)
        {
            var item = GetSelectedItem();
            if (item == null)
            {
                UiTheme.SetStatus(_lblActionStatus, "Vui lòng chọn mặt hàng cần đổi tên.", StatusKind.Warning);
                return;
            }

            string newName = _txtNewName.Text.Trim();
            if (string.IsNullOrWhiteSpace(newName))
            {
                UiTheme.SetStatus(_lblActionStatus, "Tên mặt hàng mới không được để trống.", StatusKind.Error);
                _txtNewName.Focus();
                return;
            }

            await UiTheme.RunActionAsync(_btnRename, "Đang gửi...", _lblActionStatus, async () =>
            {
                var res = await _service.SubmitRenameAsync(item.Sku, newName, item.Version);
                UiTheme.SetStatus(_lblActionStatus, res.Message, res.Success ? StatusKind.Success : StatusKind.Error);
            });
        }
    }
}
