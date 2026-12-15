
using Microsoft.Data.SqlClient;

namespace Server.DataAccess;

/// <summary>
/// Chịu trách nhiệm tạo và kiểm tra kết nối
/// giữa C# Server và SQL Server.
/// </summary>
public class DatabaseService
{
    // Chuỗi kết nối đến Database trung tâm.
    private readonly string _connectionString;

    // Nhận chuỗi kết nối khi khởi tạo DatabaseService.
    public DatabaseService(string connectionString)
    {
        _connectionString = connectionString;
    }

    /// <summary>
    /// Kiểm tra Server có kết nối được SQL Server không.
    /// </summary>
    public async Task TestConnectionAsync()
    {
        // Tạo kết nối đến SQL Server.
        await using SqlConnection connection =
            new SqlConnection(_connectionString);

        // Mở kết nối.
        await connection.OpenAsync();

        Console.WriteLine("Ket noi Database thanh cong!");
    }
}
