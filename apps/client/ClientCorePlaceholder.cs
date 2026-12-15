// =========================================================================
// [FILE CHO CLIENT CORE] apps/client/ClientCorePlaceholder.cs
// NHANH LAM VIEC: feat/client — Phan phu trach cua Nhat Minh.
// Cai dat IWarehouseClientService (Warehouse.Shared) trong thu muc apps/client/:
//   - Ket noi TcpClient (UTF-8, AutoFlush = true, doc nen 1 dong NDJSON).
//   - Heartbeat PING/PONG phat hien dut mang <= 3.5-5s va tu ket noi lai.
//   - Hang cho phieu luu xuong o dia (JSON) de khong mat du lieu khi tat app.
//   - Khi nhan OP_ACK moi xoa phieu; nhan ITEM_BROADCAST cap nhat bang va ban event ra UI.
// =========================================================================
namespace Warehouse.ClientCore
{
    public static class ClientCoreModuleInfo
    {
        public const string AssignedOwner = "Nhat Minh (feat/client)";
    }
}
