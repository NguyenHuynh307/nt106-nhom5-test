
using Microsoft.Data.SqlClient;
using Server.Models;

namespace Server.Services;

/// <summary>
/// Xử lý cập nhật tên sản phẩm và phát hiện xung đột D4.
/// </summary>
public class ProductService
{
    private readonly string _connectionString;

    public ProductService(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<OperationResult> UpdateNameAsync(
        ProductUpdate update)
    {
        if (update.OpId == Guid.Empty ||
            string.IsNullOrWhiteSpace(update.ClientId) ||
            string.IsNullOrWhiteSpace(update.SKU) ||
            string.IsNullOrWhiteSpace(update.NewProductName) ||
            update.BaseVersion < 1)
        {
            return new OperationResult
            {
                Success = false,
                Message = "Du lieu cap nhat khong hop le."
            };
        }

        await using var connection =
            new SqlConnection(_connectionString);

        await connection.OpenAsync();

        using SqlTransaction transaction =
            (SqlTransaction)await connection.BeginTransactionAsync();

        try
        {
            // Đọc và khóa dòng sản phẩm trong lúc xử lý.
            const string selectSql = @"
                SELECT ProductName, NameVersion
                FROM dbo.Products WITH (UPDLOCK, ROWLOCK)
                WHERE SKU = @SKU;
            ";

            string currentName;
            int currentVersion;

            await using (var command = new SqlCommand(
                selectSql, connection, transaction))
            {
                command.Parameters.AddWithValue(
                    "@SKU", update.SKU);

                await using var reader =
                    await command.ExecuteReaderAsync();

                if (!await reader.ReadAsync())
                {
                    await reader.CloseAsync();
                    await transaction.RollbackAsync();

                    return new OperationResult
                    {
                        Success = false,
                        SKU = update.SKU,
                        Message = "Khong tim thay san pham."
                    };
                }

                currentName = reader.GetString(0);
                currentVersion = reader.GetInt32(1);
            }

            // So sánh phiên bản Client gửi với phiên bản Server.
            if (update.BaseVersion != currentVersion)
            {
                const string conflictSql = @"
                    IF NOT EXISTS (
                        SELECT 1
                        FROM dbo.ConflictLogs
                        WHERE OpId = @OpId
                    )
                    BEGIN
                        INSERT INTO dbo.ConflictLogs
                        (
                            OpId, ClientId, SKU,
                            BaseVersion, CurrentVersion,
                            IncomingName, CurrentName
                        )
                        VALUES
                        (
                            @OpId, @ClientId, @SKU,
                            @BaseVersion, @CurrentVersion,
                            @IncomingName, @CurrentName
                        );
                    END
                ";

                await using var conflictCommand =
                    new SqlCommand(
                        conflictSql, connection, transaction);

                conflictCommand.Parameters.AddWithValue(
                    "@OpId", update.OpId);

                conflictCommand.Parameters.AddWithValue(
                    "@ClientId", update.ClientId);

                conflictCommand.Parameters.AddWithValue(
                    "@SKU", update.SKU);

                conflictCommand.Parameters.AddWithValue(
                    "@BaseVersion", update.BaseVersion);

                conflictCommand.Parameters.AddWithValue(
                    "@CurrentVersion", currentVersion);

                conflictCommand.Parameters.AddWithValue(
                    "@IncomingName", update.NewProductName);

                conflictCommand.Parameters.AddWithValue(
                    "@CurrentName", currentName);

                await conflictCommand.ExecuteNonQueryAsync();
                await transaction.CommitAsync();

                return new OperationResult
                {
                    Success = false,
                    IsConflict = true,
                    SKU = update.SKU,
                    CurrentVersion = currentVersion,
                    Message = "Phat hien xung dot du lieu."
                };
            }

            // Phiên bản khớp: cập nhật tên và tăng phiên bản.
            const string updateSql = @"
                UPDATE dbo.Products
                SET ProductName = @NewName,
                    NameVersion = NameVersion + 1
                WHERE SKU = @SKU
                  AND NameVersion = @BaseVersion;
            ";

            await using (var updateCommand =
                new SqlCommand(
                    updateSql, connection, transaction))
            {
                updateCommand.Parameters.AddWithValue(
                    "@NewName", update.NewProductName);

                updateCommand.Parameters.AddWithValue(
                    "@SKU", update.SKU);

                updateCommand.Parameters.AddWithValue(
                    "@BaseVersion", update.BaseVersion);

                int affected =
                    await updateCommand.ExecuteNonQueryAsync();

                if (affected == 0)
                {
                    await transaction.RollbackAsync();

                    return new OperationResult
                    {
                        Success = false,
                        IsConflict = true,
                        SKU = update.SKU,
                        Message = "Du lieu da thay doi."
                    };
                }
            }

            await transaction.CommitAsync();

            return new OperationResult
            {
                Success = true,
                IsConflict = false,
                SKU = update.SKU,
                CurrentVersion = currentVersion + 1,
                Message = "Cap nhat ten san pham thanh cong."
            };
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}
