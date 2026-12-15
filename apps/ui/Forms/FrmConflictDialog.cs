// =========================================================================
// [FILE 2/5 - UI] apps/ui/Forms/FrmConflictDialog.cs — HOP THOAI XUNG DOT (D4)
// LUONG CHINH: Hien ten Server vs Local kem Phien ban de nhan vien chon giu ten nao.
// =========================================================================
using System;
using System.Drawing;
using System.Windows.Forms;
using Warehouse.DesktopUI.UI;
using Warehouse.Shared;

namespace Warehouse.DesktopUI.Forms
{
    public sealed class FrmConflictDialog : Form
    {
        private readonly ConflictInfo _conflict;
        private readonly RadioButton _rbKeepServer = new();
        private readonly RadioButton _rbKeepLocal = new();
        private readonly RadioButton _rbCustom = new();
        private readonly TextBox _txtCustomName = new();
        private readonly Button _btnConfirm = new();
        private readonly Button _btnCancel = new();

        public ConflictResolutionChoice SelectedChoice { get; private set; } = ConflictResolutionChoice.KeepServer;
        public string FinalName { get; private set; }

        public FrmConflictDialog(ConflictInfo conflict)
        {
            _conflict = conflict ?? throw new ArgumentNullException(nameof(conflict));
            FinalName = conflict.ServerName;

            Text = $"Xử lý xung đột đổi tên — {conflict.Sku}";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            UiTheme.ApplyFormBase(this, new Size(580, 430));
            Size = new Size(580, 440);

            BuildLayout();
        }

        private void BuildLayout()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16),
                ColumnCount = 1,
                RowCount = 4
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var lblTitle = new Label
            {
                AutoSize = true,
                Font = UiTheme.FontHeading,
                ForeColor = UiTheme.Warning,
                Text = $"Phát hiện xung đột đổi tên cho mặt hàng {_conflict.Sku}"
            };

            var infoCard = new Panel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 8, 0, 12) };
            UiTheme.StyleCard(infoCard, 12);
            var infoLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 3
            };
            infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            AddInfoRow(infoLayout, 0, "Tên trên máy chủ:", $"{_conflict.ServerName}  (Phiên bản v{_conflict.ServerVersion})");
            AddInfoRow(infoLayout, 1, "Tên chi nhánh gửi lên:", $"{_conflict.LocalName}  (Dựa trên v{_conflict.LocalVersion})");
            AddInfoRow(infoLayout, 2, "Thời điểm phát hiện:", _conflict.DetectedAt);
            infoCard.Controls.Add(infoLayout);

            var choiceCard = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };
            UiTheme.StyleCard(choiceCard, 12);
            var choiceFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true
            };

            var lblPick = new Label
            {
                AutoSize = true,
                Font = UiTheme.FontButton,
                Text = "Chọn phương án giải quyết (không tự ý ghi đè im lặng):",
                Margin = new Padding(0, 0, 0, 8)
            };

            _rbKeepServer.AutoSize = true;
            _rbKeepServer.Checked = true;
            _rbKeepServer.Text = $"Giữ tên trên máy chủ: \"{_conflict.ServerName}\"";
            _rbKeepServer.Margin = new Padding(4, 4, 4, 6);

            _rbKeepLocal.AutoSize = true;
            _rbKeepLocal.Text = $"Ghi đè bằng tên của chi nhánh: \"{_conflict.LocalName}\"";
            _rbKeepLocal.Margin = new Padding(4, 4, 4, 6);

            _rbCustom.AutoSize = true;
            _rbCustom.Text = "Nhập tên hợp nhất khác:";
            _rbCustom.Margin = new Padding(4, 4, 4, 4);

            UiTheme.StyleInput(_txtCustomName);
            _txtCustomName.Width = 460;
            _txtCustomName.Enabled = false;
            _txtCustomName.PlaceholderText = "Nhập tên mặt hàng thống nhất...";
            _txtCustomName.Margin = new Padding(24, 0, 4, 4);

            _rbCustom.CheckedChanged += (_, _) =>
            {
                _txtCustomName.Enabled = _rbCustom.Checked;
                if (_rbCustom.Checked) _txtCustomName.Focus();
            };

            choiceFlow.Controls.Add(lblPick);
            choiceFlow.Controls.Add(_rbKeepServer);
            choiceFlow.Controls.Add(_rbKeepLocal);
            choiceFlow.Controls.Add(_rbCustom);
            choiceFlow.Controls.Add(_txtCustomName);
            choiceCard.Controls.Add(choiceFlow);

            var btnRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true
            };

            _btnConfirm.Text = "Xác nhận xử lý";
            UiTheme.StylePrimaryButton(_btnConfirm, 130, 36);
            _btnConfirm.Click += OnConfirmClick;

            _btnCancel.Text = "Để sau";
            UiTheme.StyleSecondaryButton(_btnCancel, 96, 36);
            _btnCancel.Margin = new Padding(0, 0, 8, 0);
            _btnCancel.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            btnRow.Controls.Add(_btnConfirm);
            btnRow.Controls.Add(_btnCancel);

            root.Controls.Add(lblTitle, 0, 0);
            root.Controls.Add(infoCard, 0, 1);
            root.Controls.Add(choiceCard, 0, 2);
            root.Controls.Add(btnRow, 0, 3);
            Controls.Add(root);
        }

        private static void AddInfoRow(TableLayoutPanel tbl, int row, string caption, string value)
        {
            tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var lblKey = new Label
            {
                AutoSize = true,
                Font = UiTheme.FontButton,
                ForeColor = UiTheme.TextSecondary,
                Text = caption,
                Margin = new Padding(0, 3, 12, 3)
            };
            var lblVal = new Label
            {
                AutoSize = true,
                Font = UiTheme.FontBody,
                ForeColor = UiTheme.TextPrimary,
                Text = value,
                Margin = new Padding(0, 3, 0, 3)
            };
            tbl.Controls.Add(lblKey, 0, row);
            tbl.Controls.Add(lblVal, 1, row);
        }

        private void OnConfirmClick(object? sender, EventArgs e)
        {
            if (_rbKeepServer.Checked)
            {
                SelectedChoice = ConflictResolutionChoice.KeepServer;
                FinalName = _conflict.ServerName;
            }
            else if (_rbKeepLocal.Checked)
            {
                SelectedChoice = ConflictResolutionChoice.KeepLocal;
                FinalName = _conflict.LocalName;
            }
            else
            {
                string custom = _txtCustomName.Text.Trim();
                if (string.IsNullOrWhiteSpace(custom))
                {
                    MessageBox.Show(this, "Vui lòng nhập tên hợp nhất khác.", "Thiếu thông tin",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _txtCustomName.Focus();
                    return;
                }
                SelectedChoice = ConflictResolutionChoice.CustomName;
                FinalName = custom;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
