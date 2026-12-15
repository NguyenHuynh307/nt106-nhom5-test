// =========================================================================
// [FILE 2/2 - SHARED] apps/shared/Protocol.cs — KHUNG BAN TIN NDJSON 1 DONG
// LUONG CHINH: Serialize/Deserialize 1 dong JSON ket thuc bang '\n' qua TCP Stream.
// =========================================================================
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Warehouse.Shared
{
    public static class MessageTypes
    {
        public const string SYNC_REQ = "SYNC_REQ";
        public const string SYNC_RES = "SYNC_RES";
        public const string PING = "PING";
        public const string PONG = "PONG";
        public const string OP_SUBMIT = "OP_SUBMIT";
        public const string OP_ACK = "OP_ACK";
        public const string OP_CONFLICT = "OP_CONFLICT";
        public const string CONFLICT_RESOLVE = "CONFLICT_RESOLVE";
        public const string ITEM_BROADCAST = "ITEM_BROADCAST";
        public const string ERROR = "ERROR";
    }

    public record WireMessage(
        string Type,
        string BranchId,
        string PayloadJson,
        string Timestamp
    );

    public record SyncRequestPayload(string BranchId, string LastKnownTimestamp);

    public record SyncResponsePayload(List<InventoryItem> Items);

    public record OpAckPayload(string OpId, InventoryItem UpdatedItem, bool WasDuplicate);

    public record ItemBroadcastPayload(InventoryItem Item, string SourceBranchId);

    public record ErrorPayload(string Code, string Message);

    public static class JsonProtocol
    {
        // WriteIndented = false bat buoc de moi WireMessage nam gon tren 1 dong ('\n').
        public static readonly JsonSerializerOptions Options = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = false
        };

        public static string Serialize<T>(T obj) => JsonSerializer.Serialize(obj, Options);

        public static T? Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);

        public static WireMessage Wrap<T>(string type, string branchId, T payload)
        {
            return new WireMessage(
                Type: type,
                BranchId: branchId,
                PayloadJson: Serialize(payload),
                Timestamp: DateTime.UtcNow.ToString("O")
            );
        }

        public static T? Unwrap<T>(WireMessage msg)
        {
            if (string.IsNullOrWhiteSpace(msg.PayloadJson)) return default;
            return Deserialize<T>(msg.PayloadJson);
        }
    }
}
