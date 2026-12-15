// =========================================================================
// [FILE 2/2 - SHARED] apps/shared/Protocol.cs — KHUNG BAN TIN NDJSON 1 DONG
// LUONG CHINH: Serialize/Deserialize 1 dong JSON phang ket thuc '\n' qua TCP.
// =========================================================================
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Warehouse.Shared
{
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
        // GUID sinh ngay luc tao phieu de server chong nhan trung theo OpId (D5).
        public string OpId { get; set; } = Guid.NewGuid().ToString("N");
        public string ClientId { get; set; } = string.Empty;
        public string OpType { get; set; } = string.Empty; // STOCK_DELTA | RENAME
        public string Sku { get; set; } = string.Empty;
        public int Delta { get; set; }
        public string? NewName { get; set; }

        // Chup phien ban luc tao phieu RENAME de khong mat xung dot khi offline (D4).
        public int BaseNameVersion { get; set; }
        public string? Resolution { get; set; } // null | KEEP_SERVER | OVERWRITE
        public string State { get; set; } = OutboxStates.Pending; // Pending | WaitingUser
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }

    public class WireMessage
    {
        public string Type { get; set; } = string.Empty;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ClientId { get; set; }

        // Chuan thoi gian UTC ISO 8601 theo dac ta giao thuc.
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Timestamp { get; set; }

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
        public string? Resolution { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<ProductItem>? Products { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Duplicate { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Error { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ProductItem? Product { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? LocalName { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ServerName { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? ServerVersion { get; set; }
    }

    public static class JsonProtocol
    {
        // WriteIndented = false bat buoc de moi ban tin nam gon tren 1 dong '\n'.
        public static readonly JsonSerializerOptions Options = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = false
        };

        public static string Serialize<T>(T obj) => JsonSerializer.Serialize(obj, Options);

        public static T? Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);
    }
}
