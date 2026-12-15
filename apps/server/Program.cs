// =========================================================================
// [SERVER 5/5] apps/server/Program.cs — DIEM KHOI CHAY MAY CHU TRUNG TAM
// LUONG CHINH: Ket noi SQL Server -> khoi tao bang/seed -> bat TcpServer cong 9000.
// =========================================================================
using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Warehouse.Server.DataAccess;
using Warehouse.Server.Services;

namespace Warehouse.Server
{
    internal static class Program
    {
        private const int DefaultPort = 9000;
        private const string DefaultConnectionString =
            "Server=localhost;" +
            "Database=OfflineWarehouseDB;" +
            "Integrated Security=True;" +
            "TrustServerCertificate=True;";

        private static async Task<int> Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            int port = DefaultPort;
            if (args.Length > 0 && int.TryParse(args[0], out int argPort) && argPort > 0 && argPort <= 65535)
            {
                port = argPort;
            }
            else if (int.TryParse(Environment.GetEnvironmentVariable("WAREHOUSE_PORT"), out int envPort)
                     && envPort > 0 && envPort <= 65535)
            {
                port = envPort;
            }

            string connectionString = Environment.GetEnvironmentVariable("WAREHOUSE_CONN_STR") is { Length: > 0 } customConn
                ? customConn
                : DefaultConnectionString;

            try
            {
                var db = new DatabaseService(connectionString);
                await db.EnsureSchemaAndSeedAsync();
                await db.TestConnectionAsync();

                var inventoryService = new InventoryService(db);
                var productService = new ProductService(db);
                var server = new TcpServer(port, db, inventoryService, productService);

                using var cts = new CancellationTokenSource();
                Console.CancelKeyPress += (_, e) =>
                {
                    e.Cancel = true;
                    cts.Cancel();
                };

                Console.WriteLine("==========================================");
                Console.WriteLine("WAREHOUSE SERVER - KHO HANG NGOAI TUYEN");
                Console.WriteLine("==========================================");
                Console.WriteLine($"TCP Port : {port}");
                Console.WriteLine("Database : SQL Server (OfflineWarehouseDB)");
                Console.WriteLine("Nhan Ctrl + C de dung Server.");

                await server.StartAsync(cts.Token);
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SERVER LOI] {ex.Message}");
                return 1;
            }
        }
    }
}
