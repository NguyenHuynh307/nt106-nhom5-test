
using Server.DataAccess;
using Server.Services;

// ============================================
// CẤU HÌNH SERVER
// ============================================

// Port TCP mà Client sẽ kết nối đến.
const int PORT = 5000;

// Chuỗi kết nối đến SQL Server.
string connectionString =
    "Server=localhost;" +
    "Database=OfflineWarehouseDB;" +
    "Integrated Security=True;" +
    "TrustServerCertificate=True;";

try
{
    // 1. Khởi tạo và kiểm tra kết nối Database.
    var databaseService = new DatabaseService(connectionString);

    await databaseService.TestConnectionAsync();

    // 2. Khởi tạo các Service xử lý nghiệp vụ.
    var inventoryService =
        new InventoryService(connectionString);

    var productService =
        new ProductService(connectionString);

    // 3. Khởi tạo TCP Server.
    var server = new global::Server.TcpServer(
        PORT,
        inventoryService,
        productService
    );

    // 4. Cho phép dừng Server bằng Ctrl + C.
    using var cancellationTokenSource =
        new CancellationTokenSource();

    Console.CancelKeyPress += (sender, eventArgs) =>
    {
        eventArgs.Cancel = true;
        cancellationTokenSource.Cancel();
    };

    Console.WriteLine("================================");
    Console.WriteLine("WAREHOUSE SERVER");
    Console.WriteLine("================================");
    Console.WriteLine($"TCP Port: {PORT}");
    Console.WriteLine("Server dang khoi dong...");

    // 5. Bắt đầu tiếp nhận Client.
    await server.StartAsync(cancellationTokenSource.Token);
}
catch (Exception ex)
{
    Console.WriteLine("SERVER ERROR!");
    Console.WriteLine(ex.Message);
}
