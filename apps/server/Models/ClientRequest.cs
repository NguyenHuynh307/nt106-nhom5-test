
using System.Text.Json;

namespace Server.Models;

/// <summary>
/// Đại diện cho một yêu cầu được Client gửi đến Server.
/// </summary>
public class ClientRequest
{
    // Loại yêu cầu mà Client muốn thực hiện.
    // Ví dụ: "Inventory" hoặc "ProductUpdate".
    public string Type { get; set; } = string.Empty;

    // Nội dung chi tiết của yêu cầu.
    // Server sẽ đọc Type để xác định cách xử lý Payload.
    public JsonElement Payload { get; set; }
}
