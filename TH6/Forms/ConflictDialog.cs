using TH6.Models;

namespace TH6;

public enum ConflictResolutionChoice
{
    KeepLocal,
    AcceptServer,
    UseCustomName
}

public class ConflictDialog : Form
{
    public ConflictResolutionChoice Choice { get; private set; } = ConflictResolutionChoice.AcceptServer;
    public string CustomName { get; private set; } = string.Empty;

    private readonly TextBox _txtCustomName;

    public ConflictDialog(WireMessage conflict)
    {
        Text = $"Xung đột đổi tên mặt hàng - {conflict.Sku}";
        Width = 480;
        Height = 300;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;

        var lblInfo = new Label
        {
            Left = 16,
            Top = 16,
            Width = 430,
            Height = 75,
            Text = $"Mặt hàng [{conflict.Sku}] đã bị thay đổi tên đồng thời:\n" +
                   $"• Tên trên máy này (Local): {conflict.LocalName}\n" +
                   $"• Tên trên Server (Version {conflict.ServerVersion}): {conflict.ServerName}"
        };

        var btnKeepLocal = new Button
        {
            Left = 16,
            Top = 100,
            Width = 430,
            Height = 32,
            Text = $"1. Giữ tên máy này (\"{conflict.LocalName}\") và ghi đè lên Server"
        };
        btnKeepLocal.Click += (_, _) =>
        {
            Choice = ConflictResolutionChoice.KeepLocal;
            DialogResult = DialogResult.OK;
            Close();
        };

        var btnAcceptServer = new Button
        {
            Left = 16,
            Top = 140,
            Width = 430,
            Height = 32,
            Text = $"2. Lấy tên từ Server (\"{conflict.ServerName}\")"
        };
        btnAcceptServer.Click += (_, _) =>
        {
            Choice = ConflictResolutionChoice.AcceptServer;
            DialogResult = DialogResult.OK;
            Close();
        };

        _txtCustomName = new TextBox
        {
            Left = 16,
            Top = 186,
            Width = 280,
            PlaceholderText = "Hoặc nhập tên mới thống nhất..."
        };

        var btnCustom = new Button
        {
            Left = 306,
            Top = 184,
            Width = 140,
            Height = 28,
            Text = "3. Dùng tên mới"
        };
        btnCustom.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_txtCustomName.Text))
            {
                MessageBox.Show("Vui lòng nhập tên mới.", "Thông báo");
                return;
            }
            Choice = ConflictResolutionChoice.UseCustomName;
            CustomName = _txtCustomName.Text.Trim();
            DialogResult = DialogResult.OK;
            Close();
        };

        Controls.AddRange([lblInfo, btnKeepLocal, btnAcceptServer, _txtCustomName, btnCustom]);
    }
}