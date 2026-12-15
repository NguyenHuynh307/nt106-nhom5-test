using TH6.Models;
using TH6.Network;
using TH6.Storage;

namespace TH6;

// [FILE 5/5] Forms/MainForm.cs - Giao diện WinForms chi nhánh, hiển thị tồn + outbox & gọi SyncClient
// LUỒNG: LoadLocalData (khi mở app) -> người dùng thao tác -> SyncClient -> BeginInvoke cập nhật UI

public class MainForm : Form
{
    private TextBox _txtClientId = null!;
    private TextBox _txtHost = null!;
    private TextBox _txtPort = null!;
    private Button _btnConnect = null!;
    private Label _lblStatus = null!;
    private Label _lblOutboxCount = null!;

    private DataGridView _dgvProducts = null!;
    private TextBox _txtSku = null!;
    private NumericUpDown _numQty = null!;
    private Button _btnSell = null!;
    private Button _btnImport = null!;
    private TextBox _txtNewName = null!;
    private Button _btnRename = null!;
    private ListBox _lstLog = null!;

    private LocalStorageService? _storage;
    private TcpSyncClient? _syncClient;
    private List<ProductItem> _serverProducts = [];
    private bool _isHandlingConflict;

    public MainForm()
    {
        InitializeUi();
        Load += (_, _) => LoadLocalDataFromDisk();
    }

    private void InitializeUi()
    {
        Text = "Kho Hàng Ngoại Tuyến - Chi Nhánh Client (.NET 10)";
        Width = 920;
        Height = 620;
        StartPosition = FormStartPosition.CenterScreen;

        var pnlTop = new Panel { Dock = DockStyle.Top, Height = 78, Padding = new Padding(12) };

        var lblClient = new Label { Left = 12, Top = 14, AutoSize = true, Text = "Client ID:" };
        _txtClientId = new TextBox { Left = 75, Top = 10, Width = 120, Text = Environment.MachineName };

        var lblHost = new Label { Left = 210, Top = 14, AutoSize = true, Text = "Server IP:" };
        _txtHost = new TextBox { Left = 275, Top = 10, Width = 130, Text = "127.0.0.1" };

        var lblPort = new Label { Left = 415, Top = 14, AutoSize = true, Text = "Port:" };
        _txtPort = new TextBox { Left = 455, Top = 10, Width = 65, Text = "9000" };

        _btnConnect = new Button { Left = 535, Top = 9, Width = 140, Height = 27, Text = "Kết nối & Đồng bộ" };
        _btnConnect.Click += BtnConnect_Click;

        _lblStatus = new Label
        {
            Left = 12,
            Top = 46,
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            ForeColor = Color.Firebrick,
            Text = "● NGOẠI TUYẾN (Chưa kết nối)"
        };

        _lblOutboxCount = new Label
        {
            Left = 320,
            Top = 46,
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Text = "Hàng chờ trên đĩa (Outbox): 0 phiếu"
        };

        pnlTop.Controls.AddRange([
            lblClient, _txtClientId, lblHost, _txtHost, lblPort, _txtPort,
            _btnConnect, _lblStatus, _lblOutboxCount
        ]);

        _dgvProducts = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        _dgvProducts.SelectionChanged += (_, _) =>
        {
            if (_dgvProducts.CurrentRow?.DataBoundItem is ProductItem item)
            {
                _txtSku.Text = item.Sku;
                _txtNewName.Text = item.Name;
            }
        };

        var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 230, Padding = new Padding(12) };

        var lblSku = new Label { Left = 12, Top = 14, AutoSize = true, Text = "Mã SKU:" };
        _txtSku = new TextBox { Left = 75, Top = 10, Width = 130, Text = "SKU-100" };

        var lblQty = new Label { Left = 220, Top = 14, AutoSize = true, Text = "Số lượng:" };
        _numQty = new NumericUpDown { Left = 285, Top = 10, Width = 80, Minimum = 1, Maximum = 10000, Value = 1 };

        _btnSell = new Button { Left = 380, Top = 9, Width = 135, Height = 28, Text = "Bán hàng (-SL)" };
        _btnSell.Click += async (_, _) => await CreateStockDeltaAsync(-(int)_numQty.Value);

        _btnImport = new Button { Left = 525, Top = 9, Width = 135, Height = 28, Text = "Nhập hàng (+SL)" };
        _btnImport.Click += async (_, _) => await CreateStockDeltaAsync((int)_numQty.Value);

        var lblName = new Label { Left = 12, Top = 50, AutoSize = true, Text = "Tên mới:" };
        _txtNewName = new TextBox { Left = 75, Top = 46, Width = 290 };

        _btnRename = new Button { Left = 380, Top = 45, Width = 150, Height = 28, Text = "Đổi tên mặt hàng" };
        _btnRename.Click += async (_, _) => await CreateRenameAsync();

        _lstLog = new ListBox
        {
            Left = 12,
            Top = 84,
            Width = 875,
            Height = 130,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
        };

        pnlBottom.Controls.AddRange([
            lblSku, _txtSku, lblQty, _numQty, _btnSell, _btnImport,
            lblName, _txtNewName, _btnRename, _lstLog
        ]);

        Controls.Add(_dgvProducts);
        Controls.Add(pnlBottom);
        Controls.Add(pnlTop);
    }

    // Đọc dữ liệu có sẵn từ đĩa ngay khi mở app để chạy D7 và xem kho cục bộ trước khi nối mạng
    private void LoadLocalDataFromDisk()
    {
        var clientId = _txtClientId.Text.Trim();
        if (string.IsNullOrWhiteSpace(clientId)) return;

        _storage = new LocalStorageService(clientId);
        _serverProducts = _storage.LoadProducts();
        var outbox = _storage.LoadOutbox();

        RefreshDisplayGrid();
        UpdateOutboxLabel(outbox.Count);

        var waitingConflict = outbox.FirstOrDefault(o => o.State == OutboxStates.WaitingUser && o.OpType == OperationTypes.Rename);
        if (waitingConflict != null)
        {
            var serverItem = _serverProducts.FirstOrDefault(p => p.Sku.Equals(waitingConflict.Sku, StringComparison.OrdinalIgnoreCase));
            BeginInvoke(async () => await HandleConflictAsync(new WireMessage
            {
                Type = MessageTypes.Conflict,
                OpId = waitingConflict.OpId,
                Sku = waitingConflict.Sku,
                LocalName = waitingConflict.NewName,
                ServerName = serverItem?.Name ?? string.Empty,
                ServerVersion = serverItem?.NameVersion ?? waitingConflict.BaseNameVersion
            }));
        }
    }

    private void BtnConnect_Click(object? sender, EventArgs e)
    {
        var clientId = _txtClientId.Text.Trim();
        var host = _txtHost.Text.Trim();
        if (string.IsNullOrWhiteSpace(clientId))
        {
            MessageBox.Show("Client ID không được để trống.");
            return;
        }
        if (!int.TryParse(_txtPort.Text.Trim(), out var port))
        {
            MessageBox.Show("Port không hợp lệ.");
            return;
        }

        _syncClient?.Stop();

        _storage = new LocalStorageService(clientId);
        _serverProducts = _storage.LoadProducts();
        RefreshDisplayGrid();
        UpdateOutboxLabel(_storage.LoadOutbox().Count);

        _syncClient = new TcpSyncClient(host, port, clientId, _storage);
        _syncClient.OnlineStatusChanged += online => BeginInvoke(() => UpdateStatusLabel(online));
        _syncClient.OutboxCountChanged += count => BeginInvoke(() => UpdateOutboxLabel(count));
        _syncClient.LogMessage += text => BeginInvoke(() => AppendLog(text));

        _syncClient.SnapshotReceived += list => BeginInvoke(() =>
        {
            _serverProducts = list;
            RefreshDisplayGrid();
        });

        _syncClient.ProductUpdated += item => BeginInvoke(() =>
        {
            UpsertServerProduct(item);
            RefreshDisplayGrid();
        });

        _syncClient.ConflictReceived += conflict => BeginInvoke(async () => await HandleConflictAsync(conflict));

        _syncClient.Start();
    }

    // [HÀM CreateStockDeltaAsync: tạo phiếu chênh lệch STOCK_DELTA, không bao giờ gửi số tồn tuyệt đối]
    private async Task CreateStockDeltaAsync(int delta)
    {
        if (_storage == null)
        {
            LoadLocalDataFromDisk();
        }
        if (_storage == null) return;

        var sku = _txtSku.Text.Trim();
        if (string.IsNullOrEmpty(sku)) return;

        var op = new OutboxOperation
        {
            OpId = Guid.NewGuid().ToString("N"),
            OpType = OperationTypes.StockDelta,
            Sku = sku,
            Delta = delta,
            State = OutboxStates.Pending
        };

        AppendLog($"[{DateTime.Now:HH:mm:ss}] Tạo phiếu {(delta < 0 ? "Bán" : "Nhập")} {Math.Abs(delta)} x {sku} (Delta={delta}, OpId={op.OpId[..8]})");

        if (_syncClient != null)
        {
            await _syncClient.SubmitOperationAsync(op);
        }
        else
        {
            _storage.EnqueueOutbox(op);
            UpdateOutboxLabel(_storage.LoadOutbox().Count);
        }

        RefreshDisplayGrid();
    }

    // [HÀM CreateRenameAsync: chụp BaseNameVersion lúc tạo phiếu; nếu đã có phiếu RENAME chờ cho SKU thì gộp tên mới]
    private async Task CreateRenameAsync()
    {
        if (_storage == null)
        {
            LoadLocalDataFromDisk();
        }
        if (_storage == null) return;

        var sku = _txtSku.Text.Trim();
        var newName = _txtNewName.Text.Trim();
        if (string.IsNullOrEmpty(sku) || string.IsNullOrEmpty(newName)) return;

        var existingPendingRename = _storage.LoadOutbox()
            .FirstOrDefault(o => o.OpType == OperationTypes.Rename && o.Sku.Equals(sku, StringComparison.OrdinalIgnoreCase));

        if (existingPendingRename != null)
        {
            existingPendingRename.NewName = newName;
            _storage.UpdateOutboxOperation(existingPendingRename);
            AppendLog($"[{DateTime.Now:HH:mm:ss}] Cập nhật phiếu Đổi tên chờ cho {sku} -> '{newName}' (giữ BaseVer={existingPendingRename.BaseNameVersion})");
            if (_syncClient != null && _syncClient.IsOnline)
            {
                await _syncClient.FlushOutboxAsync();
            }
            RefreshDisplayGrid();
            return;
        }

        var serverItem = _serverProducts.FirstOrDefault(p => p.Sku.Equals(sku, StringComparison.OrdinalIgnoreCase));
        var baseVersion = serverItem?.NameVersion ?? 1;

        var op = new OutboxOperation
        {
            OpId = Guid.NewGuid().ToString("N"),
            OpType = OperationTypes.Rename,
            Sku = sku,
            NewName = newName,
            BaseNameVersion = baseVersion,
            Force = false,
            State = OutboxStates.Pending
        };

        AppendLog($"[{DateTime.Now:HH:mm:ss}] Tạo phiếu Đổi tên {sku} -> '{newName}' (BaseVer={baseVersion})");

        if (_syncClient != null)
        {
            await _syncClient.SubmitOperationAsync(op);
        }
        else
        {
            _storage.EnqueueOutbox(op);
            UpdateOutboxLabel(_storage.LoadOutbox().Count);
        }

        RefreshDisplayGrid();
    }

    private async Task HandleConflictAsync(WireMessage conflict)
    {
        if (_storage == null || string.IsNullOrEmpty(conflict.OpId)) return;
        if (_isHandlingConflict) return;

        _isHandlingConflict = true;
        try
        {
            using var dlg = new ConflictDialog(conflict);
            dlg.ShowDialog(this);

            var outboxOp = _storage.LoadOutbox().FirstOrDefault(o => o.OpId == conflict.OpId)
                ?? new OutboxOperation
                {
                    OpId = conflict.OpId,
                    ClientId = _txtClientId.Text.Trim(),
                    OpType = OperationTypes.Rename,
                    Sku = conflict.Sku ?? string.Empty,
                    BaseNameVersion = conflict.ServerVersion ?? 1
                };

            if (dlg.Choice == ConflictResolutionChoice.AcceptServer)
            {
                outboxOp.NewName = conflict.ServerName;
                if (_syncClient != null)
                {
                    await _syncClient.ResolveConflictKeepServerAsync(outboxOp);
                }
                else
                {
                    _storage.RemoveFromOutbox(outboxOp.OpId);
                    UpdateOutboxLabel(_storage.LoadOutbox().Count);
                }
                AppendLog($"[{DateTime.Now:HH:mm:ss}] Xử lý xung đột {conflict.Sku}: KEEP_SERVER ('{conflict.ServerName}').");
            }
            else
            {
                outboxOp.NewName = dlg.Choice == ConflictResolutionChoice.KeepLocal
                    ? conflict.LocalName
                    : dlg.CustomName;
                outboxOp.BaseNameVersion = conflict.ServerVersion ?? outboxOp.BaseNameVersion;

                if (_syncClient != null)
                {
                    await _syncClient.ResolveConflictOverwriteAsync(outboxOp);
                }
                else
                {
                    outboxOp.Resolution = ConflictResolutions.Overwrite;
                    outboxOp.Force = true;
                    outboxOp.State = OutboxStates.Pending;
                    _storage.UpdateOutboxOperation(outboxOp);
                }
                AppendLog($"[{DateTime.Now:HH:mm:ss}] Xử lý xung đột {conflict.Sku}: OVERWRITE ('{outboxOp.NewName}').");
            }

            RefreshDisplayGrid();
        }
        finally
        {
            _isHandlingConflict = false;
        }
    }

    private void UpsertServerProduct(ProductItem item)
    {
        var idx = _serverProducts.FindIndex(p => p.Sku.Equals(item.Sku, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0) _serverProducts[idx] = item;
        else _serverProducts.Add(item);
        _storage?.SaveProducts(_serverProducts);
    }

    // Tồn hiển thị = tồn từ Server + tổng Delta phiếu đang nằm trong outbox (Mục 7.5)
    private void RefreshDisplayGrid()
    {
        var pendingOps = _storage?.LoadOutbox() ?? [];
        var map = _serverProducts.ToDictionary(p => p.Sku, p => new ProductItem
        {
            Sku = p.Sku,
            Name = p.Name,
            Stock = p.Stock,
            NameVersion = p.NameVersion
        }, StringComparer.OrdinalIgnoreCase);

        foreach (var op in pendingOps)
        {
            if (!map.TryGetValue(op.Sku, out var item))
            {
                item = new ProductItem { Sku = op.Sku, Name = op.NewName ?? string.Empty, Stock = 0, NameVersion = 1 };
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

        var selectedSku = (_dgvProducts.CurrentRow?.DataBoundItem as ProductItem)?.Sku;
        _dgvProducts.DataSource = null;
        _dgvProducts.DataSource = map.Values.OrderBy(p => p.Sku).ToList();

        if (_dgvProducts.Columns["Sku"] != null) _dgvProducts.Columns["Sku"]!.HeaderText = "Mã SKU";
        if (_dgvProducts.Columns["Name"] != null) _dgvProducts.Columns["Name"]!.HeaderText = "Tên mặt hàng";
        if (_dgvProducts.Columns["Stock"] != null) _dgvProducts.Columns["Stock"]!.HeaderText = "Tồn kho";
        if (_dgvProducts.Columns["NameVersion"] != null) _dgvProducts.Columns["NameVersion"]!.HeaderText = "Phiên bản tên";

        if (!string.IsNullOrEmpty(selectedSku))
        {
            foreach (DataGridViewRow row in _dgvProducts.Rows)
            {
                if (row.DataBoundItem is ProductItem p && p.Sku == selectedSku)
                {
                    row.Selected = true;
                    break;
                }
            }
        }
    }

    private void UpdateStatusLabel(bool online)
    {
        _lblStatus.Text = online ? "● TRỰC TUYẾN" : "● NGOẠI TUYẾN (Đang lưu cục bộ)";
        _lblStatus.ForeColor = online ? Color.ForestGreen : Color.Firebrick;
    }

    private void UpdateOutboxLabel(int count)
    {
        _lblOutboxCount.Text = $"Hàng chờ trên đĩa (Outbox): {count} phiếu";
        _lblOutboxCount.ForeColor = count > 0 ? Color.DarkOrange : Color.Black;
    }

    private void AppendLog(string msg)
    {
        _lstLog.Items.Insert(0, msg);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _syncClient?.Stop();
        base.OnFormClosing(e);
    }
}