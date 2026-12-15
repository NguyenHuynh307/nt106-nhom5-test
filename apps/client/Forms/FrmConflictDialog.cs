// =========================================================================
// [HOP THOAI D4] apps/client/Forms/FrmConflictDialog.cs — XU LY XUNG DOT DOI TEN
// LUONG CHINH: Hien ten Server vs chi nhanh (kem phien ban), cho chon KeepServer hoac Overwrite.
// =========================================================================
using System;
using System.Drawing;
using System.Windows.Forms;
using Warehouse.Client.UI;
using Warehouse.Shared;

namespace Warehouse.Client.Forms
{
    public sealed class FrmConflictDialog : Form
    {
        private readonly ConflictInfo _conflict;
        private readonly RadioButton _rbKeepServer = new();
        private readonly RadioButton _rbKeepLocal = new();
        private readonly Button _btnConfirm = new();
        private readonly Button _btnCancel = new();

        public ConflictResolutionChoice SelectedChoice { get; private set; } = ConflictResolutionChoice.KeepServer;

        public FrmConflictDialog(ConflictInfo conflict)
        {
            _conflict = conflict ?? throw new ArgumentNullException(nameof(conflict));

            Text = $"Xử lý xung đột đổi tên — {conflict.Sku}";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            UiTheme.ApplyFormBase(this, new Size(660, 390));
            ClientSize = new Size(660, 390);

            BuildLayout();
        }

        private void BuildLayout()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(18),
                ColumnCount = 1,
                RowCount = 4
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var lblTitle = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                UseMnemonic = false,
                Font = UiTheme.FontHeading,
                ForeColor = UiTheme.Warning,
                Margin = new Padding(0, 0, 0, 10),
                Text = $"Phát hiện xung đột đổi tên cho mặt hàng {_conflict.Sku}"
            };

            var infoCard = new Panel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12)
            };
            UiTheme.StyleCard(infoCard, 14);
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

            var choiceCard = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 14)
            };
            UiTheme.StyleCard(choiceCard, 14);
            var choiceLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            choiceLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            choiceLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            choiceLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            choiceLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var lblPick = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                UseMnemonic = false,
                Font = UiTheme.FontButton,
                Text = "Chọn phương án giải quyết (không tự ý ghi đè im lặng):",
                Margin = new Padding(0, 0, 0, 10)
            };

            _rbKeepServer.Dock = DockStyle.Fill;
            _rbKeepServer.AutoSize = true;
            _rbKeepServer.UseMnemonic = false;
            _rbKeepServer.Checked = true;
            _rbKeepServer.Text = $"Giữ tên trên máy chủ: \"{_conflict.ServerName}\"";
            _rbKeepServer.Margin = new Padding(4, 2, 4, 8);

            _rbKeepLocal.Dock = DockStyle.Fill;
            _rbKeepLocal.AutoSize = true;
            _rbKeepLocal.UseMnemonic = false;
            _rbKeepLocal.Text = $"Ghi đè bằng tên của chi nhánh: \"{_conflict.LocalName}\"";
            _rbKeepLocal.Margin = new Padding(4, 2, 4, 4);

            choiceLayout.Controls.Add(lblPick, 0, 0);
            choiceLayout.Controls.Add(_rbKeepServer, 0, 1);
            choiceLayout.Controls.Add(_rbKeepLocal, 0, 2);
            choiceCard.Controls.Add(choiceLayout);

            var btnRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 3,
                RowCount = 1,
                Margin = new Padding(0)
            };
            btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            btnRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _btnCancel.Text = "Để sau";
            UiTheme.StyleSecondaryButton(_btnCancel, 110, 38);
            _btnCancel.Margin = new Padding(0, 0, 10, 0);
            _btnCancel.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            _btnConfirm.Text = "Xác nhận";
            UiTheme.StylePrimaryButton(_btnConfirm, 135, 38);
            _btnConfirm.Margin = new Padding(0);
            _btnConfirm.Click += OnConfirmClick;

            btnRow.Controls.Add(new Panel { Dock = DockStyle.Fill, Height = 1 }, 0, 0);
            btnRow.Controls.Add(_btnCancel, 1, 0);
            btnRow.Controls.Add(_btnConfirm, 2, 0);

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
                UseMnemonic = false,
                Font = UiTheme.FontButton,
                ForeColor = UiTheme.TextSecondary,
                Text = caption,
                Margin = new Padding(0, 3, 12, 3)
            };
            var lblVal = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                UseMnemonic = false,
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
            SelectedChoice = _rbKeepLocal.Checked
                ? ConflictResolutionChoice.KeepLocal
                : ConflictResolutionChoice.KeepServer;

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
