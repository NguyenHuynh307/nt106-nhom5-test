
namespace Server.Models;

/// <summary>
/// Đại diện cho một giao dịch thay đổi số lượng tồn kho
/// do Client gửi lên Server.
/// </summary>
public class InventoryOperation
{
    // Mã định danh duy nhất của giao dịch.
    // Server dùng OpId để phát hiện giao dịch bị gửi trùng.
    public Guid OpId { get; set; }

    // ID của máy Client gửi yêu cầu, ví dụ: ClientA.
    public string ClientId { get; set; } = string.Empty;

    // Mã sản phẩm cần thay đổi, ví dụ: SKU-100.
    public string SKU { get; set; } = string.Empty;

    // Số lượng thay đổi:
    // -5: Bán 5 sản phẩm.
    // +10: Nhập thêm 10 sản phẩm.
    public int Delta { get; set; }

    // Phiên bản dữ liệu mà Client đang dựa vào.
    // Server sử dụng để kiểm tra dữ liệu có bị cũ hay không.
    public int BaseVersion { get; set; }
}
