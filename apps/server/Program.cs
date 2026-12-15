// =========================================================================
// [FILE CHO SERVER] apps/server/Program.cs — KHUNG KHOI TAO CHO HOANG ANH
// NHANH LAM VIEC: feat/server (Khong sua apps/ui/ va *.csproj khac)
// =========================================================================
using System;
using System.Text;

namespace Warehouse.Server
{
    internal static class Program
    {
        private static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("Kho hang ngoai tuyen - Server khung ban dau (chua cai dat luong mang/CSDL).");
            Console.WriteLine("Pham vi cai dat cua Hoang Anh (nhanh feat/server):");
            Console.WriteLine("  1. Mo TcpListener tren IPAddress.Any cong 5000, nhan ket noi da Client (async/await).");
            Console.WriteLine("  2. Noi CSDL that (SQLite/SQL Server) gom bang ton kho, log phieu da nhan (OpId) va bang xung dot.");
            Console.WriteLine("  3. Xu ly SYNC_REQ, PING/PONG, OP_SUBMIT (chong trung OpId, cong don Delta, so Version doi ten), CONFLICT_RESOLVE.");
            Console.WriteLine("  4. Broadcast ITEM_BROADCAST toi cac Client dang ket noi qua SemaphoreSlim rieng tung phien.");
        }
    }
}
