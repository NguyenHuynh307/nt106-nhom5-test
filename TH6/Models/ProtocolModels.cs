using System.Text.Json.Serialization;

namespace TH6.Models;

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

public class ProductItem
{
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Stock { get; set; }
    public int NameVersion { get; set; }
}

public class OutboxOperation
{
    public string OpId { get; set; } = Guid.NewGuid().ToString("N");
    public string ClientId { get; set; } = string.Empty;
    public string OpType { get; set; } = string.Empty; // STOCK_DELTA | RENAME
    public string Sku { get; set; } = string.Empty;
    public int Delta { get; set; }
    public string? NewName { get; set; }
    public int BaseNameVersion { get; set; }
    public bool Force { get; set; }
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

    // SNAPSHOT
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ProductItem>? Products { get; set; }

    // ACK
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Duplicate { get; set; }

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