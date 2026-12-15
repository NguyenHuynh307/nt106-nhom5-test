
namespace Server.Models;

/// <summary>
/// Đại diện cho yêu cầu cập nhật tên sản phẩm từ Client.
/// </summary>
public class ProductUpdate
{
    // Mã định danh duy nhất của yêu cầu cập nhật.
    public Guid OpId { get; set; }

    // Client gửi yêu cầu.
    public string ClientId { get; set; } = string.Empty;

    // Mã sản phẩm cần đổi tên.
    public string SKU { get; set; } = string.Empty;

    // Tên mới mà Client muốn cập nhật.
    public string NewProductName { get; set; } = string.Empty;

    // Phiên bản tên mà Client đang dựa vào.
    public int BaseVersion { get; set; }
}
