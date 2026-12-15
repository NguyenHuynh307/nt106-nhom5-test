
using Microsoft.Data.SqlClient;
using Server.Models;

namespace Server.Services;

/// <summary>
/// Xử lý nghiệp vụ cộng/trừ tồn kho.
/// Phục vụ D3 và chống giao dịch trùng trong D5.
/// </summary>
public class InventoryService
{
    private readonly string _connectionString;

    public InventoryService(string connectionString)
    {
        _connectionString = connectionString;
    }

    /// <summary>
    /// Xử lý một giao dịch thay đổi tồn kho.
    /// </summary>
    public async Task<OperationResult> ApplyAsync(
        InventoryOperation operation)
    {
        // Kiểm tra dữ liệu đầu vào.
        if (operation.OpId == Guid.Empty ||
            string.IsNullOrWhiteSpace(operation.ClientId) ||
            string.IsNullOrWhiteSpace(operation.SKU) ||
            operation.Delta == 0)
        {
            return new OperationResult
            {
                Success = false,
                Message = "Du lieu giao dich khong hop le."
            };
        }

        await using var connection =
            new SqlConnection(_connectionString);

        await connection.OpenAsync();

        // Mọi thao tác ghi phải nằm trong cùng một transaction.
        using var transaction = connection.BeginTransaction();

        try
        {
            // 1. Ghi nhận OpId trước khi cập nhật tồn kho.
            // Nếu OpId đã tồn tại, SQL Server sẽ từ chối giao dịch.
            const string insertSql = @"
                INSERT INTO dbo.ProcessedOperations
                    (OpId, ClientId, SKU, Delta, BaseVersion)
                VALUES
                    (@OpId, @ClientId, @SKU, @Delta, @BaseVersion);
            ";

            await using (var insertCommand = new SqlCommand(
                insertSql, connection, transaction))
            {
                insertCommand.Parameters.AddWithValue(
                    "@OpId", operation.OpId);

                insertCommand.Parameters.AddWithValue(
                    "@ClientId", operation.ClientId);

                insertCommand.Parameters.AddWithValue(
                    "@SKU", operation.SKU);

                insertCommand.Parameters.AddWithValue(
                    "@Delta", operation.Delta);

                insertCommand.Parameters.AddWithValue(
                    "@BaseVersion", operation.BaseVersion);

                await insertCommand.ExecuteNonQueryAsync();
            }

            // 2. Cộng/trừ trực tiếp trên tồn kho hiện tại.
            // Không lấy số tồn từ Client để ghi đè Database.
            // Điều kiện đảm bảo tồn kho không bị âm.
            const string updateSql = @"
                UPDATE dbo.Products
                SET StockQuantity = StockQuantity + @Delta
                OUTPUT INSERTED.StockQuantity
                WHERE SKU = @SKU
                  AND StockQuantity + @Delta >= 0;
            ";

            int currentStock;

            await using (var updateCommand = new SqlCommand(
                updateSql, connection, transaction))
            {
                updateCommand.Parameters.AddWithValue(
                    "@Delta", operation.Delta);

                updateCommand.Parameters.AddWithValue(
                    "@SKU", operation.SKU);

                object? result =
                    await updateCommand.ExecuteScalarAsync();

                // Không tìm thấy sản phẩm hoặc tồn kho không đủ.
                if (result == null || result == DBNull.Value)
                {
                    await transaction.RollbackAsync();

                    return new OperationResult
                    {
                        Success = false,
                        SKU = operation.SKU,
                        Message =
                            "San pham khong ton tai hoac ton kho khong du."
                    };
                }

                currentStock = Convert.ToInt32(result);
            }

            // 3. Xác nhận toàn bộ thay đổi vào Database.
            await transaction.CommitAsync();

            return new OperationResult
            {
                Success = true,
                IsDuplicate = false,
                IsConflict = false,
                SKU = operation.SKU,
                CurrentStock = currentStock,
                Message = "Giao dich thanh cong."
            };
        }
        catch (SqlException ex) when (
            ex.Number == 2627 || ex.Number == 2601)
        {
            // OpId đã tồn tại.
            // Hủy toàn bộ thao tác để không trừ tồn kho lần nữa.
            await transaction.RollbackAsync();

            return new OperationResult
            {
                Success = true,
                IsDuplicate = true,
                SKU = operation.SKU,
                Message =
                    "Giao dich da duoc xu ly truoc do."
            };
        }
        catch
        {
            // Nếu có lỗi bất kỳ, hoàn tác giao dịch.
            await transaction.RollbackAsync();
            throw;
        }
    }
}
