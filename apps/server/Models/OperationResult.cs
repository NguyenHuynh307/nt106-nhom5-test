
namespace Server.Models;

/// <summary>
/// Kết quả Server trả về sau khi xử lý một yêu cầu.
/// </summary>
public class OperationResult
{
    // Yêu cầu có được xử lý thành công không.
    public bool Success { get; set; }

    // Giao dịch đã được xử lý trước đó.
    public bool IsDuplicate { get; set; }

    // Yêu cầu có xảy ra xung đột dữ liệu không.
    public bool IsConflict { get; set; }

    // Thông báo kết quả xử lý.
    public string Message { get; set; } = string.Empty;

    // Mã sản phẩm liên quan.
    public string SKU { get; set; } = string.Empty;

    // Tên sản phẩm hiện tại trên Server.
    public string? CurrentProductName { get; set; }

    // Số lượng tồn kho hiện tại.
    public int? CurrentStock { get; set; }

    // Phiên bản dữ liệu hiện tại trên Server.
    public int? CurrentVersion { get; set; }
}
