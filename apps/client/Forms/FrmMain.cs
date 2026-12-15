// =========================================================================
// [GIAO DIEN CHINH] apps/client/Forms/FrmMain.cs — MAN HINH CHI NHANH
// LUONG CHINH: Ket noi / Ngat ket noi, Ban / Nhap (Delta), Dat ton moi (D1),
//              Xuat nhanh N phieu (D5/D7), Doi ten kem BaseVersion (D4) va mo thu muc Data.
// =========================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Warehouse.Client.UI;
using Warehouse.Shared;

namespace Warehouse.Client.Forms
{
    public sealed class FrmMain : Form
    {
        private readonly IWarehouseClientService _service;
        private readonly List<InventoryItem> _items = new();
        private string? _lastSelectedSku;
        private bool _handlingConflict;
        private bool _isConnectionActive;

        // Thanh ket noi & trang thai
        private readonly TextBox _txtHost = new() { Text = "127.0.0.1", Width = 145 };
        private readonly NumericUpDown _nudPort = new() { Minimum = 1024, Maximum = 65535, Value = 9000, Width = 85 };
        private readonly TextBox _txtBranch = new() { Text = "CN-A", Width = 90 };
        private readonly Button _btnToggleConnect = new() { Text = "Kết nối" };
        private readonly Label _lblConnBadge = new();
        private readonly Label _lblPendingBadge = new();
        private readonly Label _lblActionStatus = new();

        // Bang ton kho (trai)
        private readonly DataGridView _dgvInventory = new();

        // Thao tac nghiep vu (phai)
        private readonly Label _lblSelectedSku = new();
        private readonly Label _lblSelectedDetail = new();
        private readonly NumericUpDown _nudQty = new() { Minimum = 1, Maximum = 1000, Value = 5 };
        private readonly Button _btnSell = new() { Text = "Bán (-SL)" };
        private readonly Button _btnRestock = new() { Text = "Nhập (+SL)" };
        private readonly NumericUpDown _nudTargetStock = new() { Minimum = -100000, Maximum = 100000, Value = 45 };
        private readonly Button _btnSetStock = new() { Text = "Đặt tồn mới" };
        private readonly NumericUpDown _nudBatchCount = new() { Minimum = 1, Maximum = 50, Value = 5 };
        private readonly Button _btnBatchSell = new() { Text = "Tạo N phiếu xuất (-1/phiếu)" };
        private readonly TextBox _txtNewName = new();
        private readonly Button _btnRename = new() { Text = "Đổi tên" };

        // Nhat ky (duoi)
        private readonly TextBox _txtLog = new();
        private readonly Button _btnOpenDataDir = new() { Text = "Mở thư mục Data" };
        private readonly Button _btnClearLog = new() { Text = "Xóa log" };

        public FrmMain(IWarehouseClientService service)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            Text = "Kho hàng ngoại tuyến — Chi nhánh Desktop (NT106 Nhóm 5)";
            UiTheme.ApplyFormBase(this, new Size(1100, 760));
            ClientSize = new Size(1220, 780);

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
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 72f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 28f));

            root.Controls.Add(BuildTopCard(), 0, 0);
            root.Controls.Add(BuildMiddleArea(), 0, 1);
            root.Controls.Add(BuildLogCard(), 0, 2);

            Controls.Add(root);
        }

        private Control BuildTopCard()
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, 0, 10)
            };
            UiTheme.StyleCard(card, 12);

            var stack = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 3
            };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var headerRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0, 0, 0, 6)
            };

            var lblTitle = new Label
            {
                AutoSize = true,
                UseMnemonic = false,
                Font = UiTheme.FontTitle,
                Text = "Quản lý tồn kho chi nhánh",
                Margin = new Padding(0, 2, 18, 2)
            };

            _lblConnBadge.AutoSize = true;
            _lblConnBadge.UseMnemonic = false;
            _lblConnBadge.Font = UiTheme.FontButton;
            _lblConnBadge.Padding = new Padding(10, 5, 10, 5);
            _lblConnBadge.Margin = new Padding(0, 2, 10, 2);

            _lblPendingBadge.AutoSize = true;
            _lblPendingBadge.UseMnemonic = false;
            _lblPendingBadge.Font = UiTheme.FontButton;
            _lblPendingBadge.Padding = new Padding(10, 5, 10, 5);
            _lblPendingBadge.BackColor = UiTheme.SuccessSoft;
            _lblPendingBadge.ForeColor = UiTheme.Success;
            _lblPendingBadge.Text = "Hàng chờ: 0 phiếu";
            _lblPendingBadge.Margin = new Padding(0, 2, 0, 2);

            headerRow.Controls.AddRange(new Control[] { lblTitle, _lblConnBadge, _lblPendingBadge });

            var connRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0, 0, 0, 4)
            };

            UiTheme.StyleInput(_txtHost);
            UiTheme.StyleInput(_nudPort);
            UiTheme.StyleInput(_txtBranch);
            SetConnectButtonState(false);

            _btnToggleConnect.Margin = new Padding(12, 0, 0, 0);
            _btnToggleConnect.Click += OnToggleConnectClick;

            connRow.Controls.Add(MakeInlineField("IP Server:", _txtHost));
            connRow.Controls.Add(MakeInlineField("Cổng:", _nudPort));
            connRow.Controls.Add(MakeInlineField("Chi nhánh:", _txtBranch));
            connRow.Controls.Add(_btnToggleConnect);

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
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56f));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44f));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // Trai: Bang ton kho 4 cot thoang rong
            var gridCard = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 0) };
            UiTheme.StyleCard(gridCard, 14);
            var gridLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            gridLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            gridLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            gridLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var lblGrid = new Label
            {
                AutoSize = true,
                UseMnemonic = false,
                Font = UiTheme.FontHeading,
                Text = "Bảng tồn kho hiện tại",
                Margin = new Padding(0, 0, 0, 8)
            };

            UiTheme.StyleGrid(_dgvInventory, allowEdit: false);
            _dgvInventory.Dock = DockStyle.Fill;
            _dgvInventory.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;

            var colSku = new DataGridViewTextBoxColumn
            {
                Name = "colSku",
                HeaderText = "Mã SKU",
                FillWeight = 18,
                MinimumWidth = 85
            };
            var colName = new DataGridViewTextBoxColumn
            {
                Name = "colName",
                HeaderText = "Tên mặt hàng",
                FillWeight = 42,
                MinimumWidth = 150
            };
            var colQty = new DataGridViewTextBoxColumn
            {
                Name = "colQty",
                HeaderText = "Tồn kho",
                FillWeight = 18,
                MinimumWidth = 85
            };
            colQty.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colQty.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

            var colVer = new DataGridViewTextBoxColumn
            {
                Name = "colVer",
                HeaderText = "Phiên bản",
                FillWeight = 22,
                MinimumWidth = 105
            };
            colVer.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colVer.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

            _dgvInventory.Columns.AddRange(colSku, colName, colQty, colVer);
            _dgvInventory.SelectionChanged += (_, _) => SyncSelectionToRightPanel();

            gridLayout.Controls.Add(lblGrid, 0, 0);
            gridLayout.Controls.Add(_dgvInventory, 0, 1);
            gridCard.Controls.Add(gridLayout);

            // Phai: Thao tac chi nhanh bang TableLayoutPanel chong cat/tran chu
            var actionCard = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2, 0, 0, 0) };
            UiTheme.StyleCard(actionCard, 14);

            var scrollHost = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true
            };

            var actionStack = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 11,
                Padding = new Padding(0, 0, 4, 0)
            };
            actionStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 11; i++)
            {
                actionStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }

            var lblActTitle = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                UseMnemonic = false,
                Font = UiTheme.FontHeading,
                Text = "Thao tác chi nhánh",
                Margin = new Padding(0, 0, 0, 6)
            };

            _lblSelectedSku.Dock = DockStyle.Fill;
            _lblSelectedSku.AutoSize = true;
            _lblSelectedSku.UseMnemonic = false;
            _lblSelectedSku.Font = UiTheme.FontButton;
            _lblSelectedSku.ForeColor = UiTheme.Accent;
            _lblSelectedSku.Text = "Chưa chọn mặt hàng";
            _lblSelectedSku.Margin = new Padding(0, 0, 0, 2);

            _lblSelectedDetail.Dock = DockStyle.Fill;
            _lblSelectedDetail.AutoSize = true;
            _lblSelectedDetail.UseMnemonic = false;
            _lblSelectedDetail.Font = UiTheme.FontSmall;
            _lblSelectedDetail.ForeColor = UiTheme.TextSecondary;
            _lblSelectedDetail.Text = "Bấm Kết nối để tải bảng tồn kho từ máy chủ.";
            _lblSelectedDetail.Margin = new Padding(0, 0, 0, 6);

            // Khoi 1: Ban / Nhap hang (D3)
            var lblDeltaHdr = MakeSectionHeader("1. Bán / Nhập hàng (gửi số chênh lệch):");
            var qtyGrid = MakeActionRowGrid(3, new ColumnStyle(SizeType.Absolute, 90f),
                new ColumnStyle(SizeType.Percent, 50f), new ColumnStyle(SizeType.Percent, 50f));
            UiTheme.StyleInput(_nudQty);
            _nudQty.Dock = DockStyle.Fill;
            _nudQty.Margin = new Padding(0, 5, 8, 5);
            UiTheme.StylePrimaryButton(_btnSell, 90, 34, fillCell: true);
            _btnSell.Margin = new Padding(0, 0, 8, 0);
            UiTheme.StyleSecondaryButton(_btnRestock, 90, 34, fillCell: true);
            _btnRestock.Margin = new Padding(0);
            _btnSell.Click += async (_, _) => await AdjustSelectedStockAsync(-(int)_nudQty.Value, _btnSell);
            _btnRestock.Click += async (_, _) => await AdjustSelectedStockAsync((int)_nudQty.Value, _btnRestock);
            qtyGrid.Controls.Add(_nudQty, 0, 0);
            qtyGrid.Controls.Add(_btnSell, 1, 0);
            qtyGrid.Controls.Add(_btnRestock, 2, 0);

            // Khoi 2: Sua ton kho (D1)
            var lblSetStockHdr = MakeSectionHeader("2. Sửa tồn kho (đặt số tồn mới):");
            var setStockGrid = MakeActionRowGrid(2, new ColumnStyle(SizeType.Absolute, 90f),
                new ColumnStyle(SizeType.Percent, 100f));
            UiTheme.StyleInput(_nudTargetStock);
            _nudTargetStock.Dock = DockStyle.Fill;
            _nudTargetStock.Margin = new Padding(0, 5, 8, 5);
            UiTheme.StyleSecondaryButton(_btnSetStock, 110, 34, fillCell: true);
            _btnSetStock.Margin = new Padding(0);
            _btnSetStock.Click += OnSetStockClick;
            setStockGrid.Controls.Add(_nudTargetStock, 0, 0);
            setStockGrid.Controls.Add(_btnSetStock, 1, 0);

            // Khoi 3: Xuat nhanh nhieu phieu (D5 / D7)
            var lblBatchHdr = MakeSectionHeader("3. Xuất nhanh nhiều phiếu (kiểm thử D5 / D7):");
            var batchGrid = MakeActionRowGrid(2, new ColumnStyle(SizeType.Absolute, 90f),
                new ColumnStyle(SizeType.Percent, 100f));
            UiTheme.StyleInput(_nudBatchCount);
            _nudBatchCount.Dock = DockStyle.Fill;
            _nudBatchCount.Margin = new Padding(0, 5, 8, 5);
            UiTheme.StyleSecondaryButton(_btnBatchSell, 140, 34, fillCell: true);
            _btnBatchSell.Margin = new Padding(0);
            _btnBatchSell.Click += OnBatchSellClick;
            batchGrid.Controls.Add(_nudBatchCount, 0, 0);
            batchGrid.Controls.Add(_btnBatchSell, 1, 0);

            // Khoi 4: Doi ten mat hang (D4)
            var lblRenameHdr = MakeSectionHeader("4. Đổi tên mặt hàng (kiểm tra phiên bản):");
            var renameGrid = MakeActionRowGrid(2, new ColumnStyle(SizeType.Percent, 100f),
                new ColumnStyle(SizeType.Absolute, 120f));
            UiTheme.StyleInput(_txtNewName);
            _txtNewName.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _txtNewName.PlaceholderText = "Nhập tên mới...";
            _txtNewName.Margin = new Padding(0, 5, 8, 4);
            UiTheme.StyleSecondaryButton(_btnRename, 110, 34, fillCell: true);
            _btnRename.Margin = new Padding(0);
            _btnRename.Click += OnRenameClick;
            renameGrid.Controls.Add(_txtNewName, 0, 0);
            renameGrid.Controls.Add(_btnRename, 1, 0);

            actionStack.Controls.Add(lblActTitle, 0, 0);
            actionStack.Controls.Add(_lblSelectedSku, 0, 1);
            actionStack.Controls.Add(_lblSelectedDetail, 0, 2);
            actionStack.Controls.Add(lblDeltaHdr, 0, 3);
            actionStack.Controls.Add(qtyGrid, 0, 4);
            actionStack.Controls.Add(lblSetStockHdr, 0, 5);
            actionStack.Controls.Add(setStockGrid, 0, 6);
            actionStack.Controls.Add(lblBatchHdr, 0, 7);
            actionStack.Controls.Add(batchGrid, 0, 8);
            actionStack.Controls.Add(lblRenameHdr, 0, 9);
            actionStack.Controls.Add(renameGrid, 0, 10);

            scrollHost.Controls.Add(actionStack);
            actionCard.Controls.Add(scrollHost);

            split.Controls.Add(gridCard, 0, 0);
            split.Controls.Add(actionCard, 1, 0);
            return split;
        }

        private Control BuildLogCard()
        {
            var card = new Panel { Dock = DockStyle.Fill };
            UiTheme.StyleCard(card, 14);
            var tbl = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2 };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var lbl = new Label
            {
                AutoSize = true,
                UseMnemonic = false,
                Font = UiTheme.FontHeading,
                Text = "Nhật ký hoạt động",
                Margin = new Padding(0, 2, 0, 6)
            };

            UiTheme.StyleSecondaryButton(_btnOpenDataDir, 130, 30);
            _btnOpenDataDir.Margin = new Padding(0, 0, 8, 6);
            _btnOpenDataDir.Click += OnOpenDataDirClick;

            UiTheme.StyleSecondaryButton(_btnClearLog, 84, 30);
            _btnClearLog.Margin = new Padding(0, 0, 0, 6);
            _btnClearLog.Click += (_, _) => _txtLog.Clear();

            UiTheme.StyleLogBox(_txtLog);
            _txtLog.Dock = DockStyle.Fill;

            tbl.Controls.Add(lbl, 0, 0);
            tbl.Controls.Add(_btnOpenDataDir, 1, 0);
            tbl.Controls.Add(_btnClearLog, 2, 0);
            tbl.Controls.Add(_txtLog, 0, 1);
            tbl.SetColumnSpan(_txtLog, 3);
            card.Controls.Add(tbl);
            return card;
        }

        private static Label MakeSectionHeader(string text)
        {
            return new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                UseMnemonic = false,
                Font = UiTheme.FontButton,
                Text = text,
                Margin = new Padding(0, 2, 0, 2)
            };
        }

        private static TableLayoutPanel MakeActionRowGrid(int columnCount, params ColumnStyle[] colStyles)
        {
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 38,
                ColumnCount = columnCount,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 5)
            };
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            foreach (ColumnStyle colStyle in colStyles)
            {
                grid.ColumnStyles.Add(colStyle);
            }
            return grid;
        }

        private static Control MakeInlineField(string labelText, Control input)
        {
            var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 10, 2) };
            var lbl = new Label
            {
                AutoSize = true,
                UseMnemonic = false,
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
                _lblPendingBadge.Text = $"Hàng chờ: {count} phiếu";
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
                    ActionResult res = await _service.ResolveConflictAsync(conflict, dlg.SelectedChoice);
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

        private void SetConnectButtonState(bool active)
        {
            _isConnectionActive = active;
            _txtHost.Enabled = !active;
            _nudPort.Enabled = !active;
            _txtBranch.Enabled = !active;

            if (active)
            {
                _btnToggleConnect.Text = "Ngắt kết nối";
                UiTheme.StyleSecondaryButton(_btnToggleConnect, 126, 36);
            }
            else
            {
                _btnToggleConnect.Text = "Kết nối";
                UiTheme.StylePrimaryButton(_btnToggleConnect, 126, 36);
            }
        }

        private void RefreshGrid(string? selectSku)
        {
            _dgvInventory.Rows.Clear();
            int targetRow = -1;
            for (int i = 0; i < _items.Count; i++)
            {
                InventoryItem it = _items[i];
                int rowIdx = _dgvInventory.Rows.Add(it.Sku, it.Name, it.Quantity, $"v{it.Version}");
                _dgvInventory.Rows[rowIdx].Tag = it;
                if (it.Quantity < 0)
                {
                    _dgvInventory.Rows[rowIdx].Cells["colQty"].Style.ForeColor = UiTheme.Error;
                    _dgvInventory.Rows[rowIdx].Cells["colQty"].Style.SelectionForeColor = UiTheme.Error;
                }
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
            InventoryItem? item = GetSelectedItem();
            if (item == null)
            {
                _lblSelectedSku.Text = "Chưa chọn mặt hàng";
                _lblSelectedDetail.Text = _items.Count == 0
                    ? "Bấm Kết nối để tải bảng tồn kho từ máy chủ."
                    : "Chọn một dòng ở bảng bên trái để thao tác.";
                return;
            }

            _lblSelectedSku.Text = $"{item.Sku} — {item.Name}";
            _lblSelectedDetail.Text = item.Quantity < 0
                ? $"Cảnh báo tồn âm: {item.Quantity} | Phiên bản: v{item.Version}"
                : $"Tồn hiện tại: {item.Quantity} | Phiên bản: v{item.Version}";

            if (!string.Equals(_lastSelectedSku, item.Sku, StringComparison.OrdinalIgnoreCase))
            {
                _lastSelectedSku = item.Sku;
                _txtNewName.Text = item.Name;
                _nudTargetStock.Value = Math.Clamp(item.Quantity, (int)_nudTargetStock.Minimum, (int)_nudTargetStock.Maximum);
            }
        }

        private async void OnToggleConnectClick(object? sender, EventArgs e)
        {
            if (_isConnectionActive)
            {
                SetConnectButtonState(false);
                _btnToggleConnect.Enabled = false;
                try
                {
                    await _service.DisconnectAsync();
                    UiTheme.SetStatus(_lblActionStatus, "Đã ngắt kết nối.", StatusKind.Warning);
                }
                finally
                {
                    if (!_btnToggleConnect.IsDisposed)
                        _btnToggleConnect.Enabled = true;
                }
                return;
            }

            string host = _txtHost.Text.Trim();
            string branch = _txtBranch.Text.Trim();
            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(branch))
            {
                UiTheme.SetStatus(_lblActionStatus, "Vui lòng nhập đầy đủ IP Server và mã chi nhánh.", StatusKind.Error);
                return;
            }

            int port = (int)_nudPort.Value;
            _btnToggleConnect.Enabled = false;
            try
            {
                ActionResult res = await _service.ConnectAsync(host, port, branch);
                if (res.Success)
                {
                    SetConnectButtonState(true);
                    UiTheme.SetStatus(_lblActionStatus, res.Message, StatusKind.Loading);
                }
                else
                {
                    SetConnectButtonState(false);
                    UiTheme.SetStatus(_lblActionStatus, res.Message, StatusKind.Error);
                }
            }
            catch (Exception ex)
            {
                SetConnectButtonState(false);
                UiTheme.SetStatus(_lblActionStatus, $"Lỗi: {ex.Message}", StatusKind.Error);
            }
            finally
            {
                if (!_btnToggleConnect.IsDisposed)
                    _btnToggleConnect.Enabled = true;
            }
        }

        private void OnOpenDataDirClick(object? sender, EventArgs e)
        {
            try
            {
                string dir = _service.CurrentDataDirectory;
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                UiTheme.SetStatus(_lblActionStatus, $"Không mở được thư mục Data: {ex.Message}", StatusKind.Error);
            }
        }

        private async Task AdjustSelectedStockAsync(int delta, Button sourceBtn)
        {
            InventoryItem? item = GetSelectedItem();
            if (item == null)
            {
                UiTheme.SetStatus(_lblActionStatus, "Vui lòng chọn một mặt hàng trong bảng.", StatusKind.Warning);
                return;
            }

            await UiTheme.RunActionAsync(sourceBtn, "Đang ghi...", _lblActionStatus, async () =>
            {
                ActionResult res = await _service.SubmitAdjustStockAsync(item.Sku, delta);
                UiTheme.SetStatus(_lblActionStatus, res.Message, res.Success ? StatusKind.Success : StatusKind.Error);
            });
        }

        // [HAM OnSetStockClick: tinh delta = ton moi - ton hien tai roi gui phieu chenh lech (D1/D3)]
        private async void OnSetStockClick(object? sender, EventArgs e)
        {
            InventoryItem? item = GetSelectedItem();
            if (item == null)
            {
                UiTheme.SetStatus(_lblActionStatus, "Vui lòng chọn một mặt hàng trong bảng.", StatusKind.Warning);
                return;
            }

            int target = (int)_nudTargetStock.Value;
            int delta = target - item.Quantity;
            if (delta == 0)
            {
                UiTheme.SetStatus(_lblActionStatus, "Tồn mới bằng tồn hiện tại, không tạo phiếu.", StatusKind.Warning);
                return;
            }

            await AdjustSelectedStockAsync(delta, _btnSetStock);
        }

        private async void OnBatchSellClick(object? sender, EventArgs e)
        {
            InventoryItem? item = GetSelectedItem();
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
                    ActionResult res = await _service.SubmitAdjustStockAsync(item.Sku, -1);
                    if (res.Success) ok++;
                }
                UiTheme.SetStatus(_lblActionStatus, $"Đã tạo {ok}/{count} phiếu xuất (-1/phiếu) cho {item.Sku}.",
                    ok == count ? StatusKind.Success : StatusKind.Warning);
            });
        }

        private async void OnRenameClick(object? sender, EventArgs e)
        {
            InventoryItem? item = GetSelectedItem();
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
                ActionResult res = await _service.SubmitRenameAsync(item.Sku, newName, item.Version);
                UiTheme.SetStatus(_lblActionStatus, res.Message, res.Success ? StatusKind.Success : StatusKind.Error);
            });
        }
    }
}
