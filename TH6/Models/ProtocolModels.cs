using System.Text.Json.Serialization;

namespace TH6.Models;

// [FILE 1/5] Models/ProtocolModels.cs - Đặc tả bản tin TCP, phiếu hàng chờ và dữ liệu sản phẩm
// LUỒNG: UI / SyncClient <-> JSON 1 dòng kết thúc '\n' <-> Server

public static class MessageTypes
{
    public const string SyncFull = "SYNC_FULL";
    public const string Ping = "PING";
    public const string Pong = "PONG";
    public const string OpSubmit = "OP_SUBMIT";
    public const string Snapshot = "SNAPSHOT";
    public const string Ack = "ACK";
    public const string Conflict = "CONFLICT";
    public const string StateUpdate = "STATE_UPDATE";
}

public static class OperationTypes
{
    public const string StockDelta = "STOCK_DELTA";
    public const string Rename = "RENAME";
}

public static class OutboxStates
{
    public const string Pending = "Pending";
    public const string WaitingUser = "WaitingUser";
}

public static class ConflictResolutions
{
    public const string KeepServer = "KEEP_SERVER";
    public const string Overwrite = "OVERWRITE";
}

public class ProductItem
{
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Stock { get; set; }
    public int NameVersion { get; set; }
}

public class OutboxOperation
{
    // GUID sinh lúc tạo phiếu để chống nhân đôi khi ngắt-nối nhiều lần
    public string OpId { get; set; } = Guid.NewGuid().ToString("N");
    public string ClientId { get; set; } = string.Empty;
    public string OpType { get; set; } = string.Empty; // STOCK_DELTA | RENAME
    public string Sku { get; set; } = string.Empty;
    public int Delta { get; set; }
    public string? NewName { get; set; }

    // Chụp ngay lúc tạo phiếu RENAME để phát hiện xung đột phiên bản tên
    public int BaseNameVersion { get; set; }
    public bool Force { get; set; }
    public string? Resolution { get; set; } // KEEP_SERVER | OVERWRITE
    public string State { get; set; } = OutboxStates.Pending; // Pending | WaitingUser
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class WireMessage
{
    public string Type { get; set; } = string.Empty;

    // Chung / SYNC_FULL / OP_SUBMIT
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ClientId { get; set; }

    // PING / PONG
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? Timestamp { get; set; }

    // OP_SUBMIT / ACK / CONFLICT
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OpId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OpType { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Sku { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Delta { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NewName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? BaseNameVersion { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Force { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Resolution { get; set; }

    // SNAPSHOT
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ProductItem>? Products { get; set; }

    // ACK
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Duplicate { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Error { get; set; }

    // ACK / STATE_UPDATE
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ProductItem? Product { get; set; }

    // CONFLICT
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LocalName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ServerName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ServerVersion { get; set; }
}