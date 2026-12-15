// =========================================================================
// [SERVER 3/5] apps/server/Services/ProductService.cs
// VAI TRO: Xu ly RENAME trong 1 SqlTransaction (so BaseNameVersion -> CONFLICT,
//          giai quyet KEEP_SERVER / OVERWRITE va ghi vet dbo.ConflictLogs - D4).
// =========================================================================
using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Warehouse.Server.DataAccess;
using Warehouse.Shared;

namespace Warehouse.Server.Services
{
    public sealed class ProductService
    {
        private readonly DatabaseService _db;

        public ProductService(DatabaseService db)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
        }

        // [HAM ApplyRenameAsync: kiem tra OpId trung -> khoa dong SKU -> phat hien CONFLICT hoac xu ly Resolution]
        public async Task<ServerOpOutcome> ApplyRenameAsync(WireMessage msg)
        {
            if (!Guid.TryParse(msg.OpId, out Guid opGuid) || opGuid == Guid.Empty ||
                string.IsNullOrWhiteSpace(msg.ClientId) ||
                string.IsNullOrWhiteSpace(msg.Sku))
            {
                return ErrorAck(msg.OpId, "Du lieu phieu RENAME khong hop le.");
            }

            string sku = msg.Sku.Trim();
            string clientId = msg.ClientId.Trim();
            string resolution = msg.Resolution?.Trim() ?? string.Empty;

            if (resolution != ConflictResolutions.KeepServer && string.IsNullOrWhiteSpace(msg.NewName))
            {
                return ErrorAck(msg.OpId, "Ten mat hang moi khong duoc de trong.");
            }

            await using var conn = new SqlConnection(_db.ConnectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                // 1. Kiem tra phieu da xu ly truoc do chua (chong gui trung sau khi da chon Resolution).
                const string checkOpSql = @"
                    SELECT COUNT(1)
                    FROM dbo.ProcessedOperations WITH (UPDLOCK, HOLDLOCK)
                    WHERE OpId = @OpId;";

                await using (var checkCmd = new SqlCommand(checkOpSql, conn, tx))
                {
                    checkCmd.Parameters.AddWithValue("@OpId", opGuid);
                    int exists = Convert.ToInt32(await checkCmd.ExecuteScalarAsync());
                    if (exists > 0)
                    {
                        await tx.RollbackAsync();
                        ProductItem? current = await _db.GetProductBySkuAsync(conn, null, sku);
                        return new ServerOpOutcome(
                            new WireMessage
                            {
                                Type = MessageTypes.Ack,
                                OpId = msg.OpId,
                                Duplicate = true,
                                Product = current,
                                Timestamp = DateTime.UtcNow.ToString("O")
                            },
                            ShouldBroadcast: false);
                    }
                }

                // 2. Doc va khoa dong mat hang hien tai de so phien ban an toan.
                ProductItem? product = null;
                const string selectProdSql = @"
                    SELECT SKU, ProductName, StockQuantity, NameVersion
                    FROM dbo.Products WITH (UPDLOCK, ROWLOCK)
                    WHERE SKU = @SKU;";

                await using (var selCmd = new SqlCommand(selectProdSql, conn, tx))
                {
                    selCmd.Parameters.AddWithValue("@SKU", sku);
                    await using var reader = await selCmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        product = new ProductItem
                        {
                            Sku = reader.GetString(0),
                            Name = reader.GetString(1),
                            Stock = reader.GetInt32(2),
                            NameVersion = reader.GetInt32(3)
                        };
                    }
                }

                if (product == null)
                {
                    await tx.RollbackAsync();
                    return ErrorAck(msg.OpId, $"Khong tim thay san pham {sku}.");
                }

                // 3a. Phieu RENAME binh thuong (chua qua buoc chon Resolution).
                if (string.IsNullOrEmpty(resolution))
                {
                    int baseVer = msg.BaseNameVersion ?? 0;
                    if (baseVer != product.NameVersion)
                    {
                        // Ghi log xung dot, KHONG chen ProcessedOperations de cho phep gui lai kem Resolution.
                        await UpsertConflictLogAsync(
                            conn, tx, opGuid, clientId, sku,
                            baseVer, product.NameVersion,
                            msg.NewName!.Trim(), product.Name,
                            "CHO_NGUOI_DUNG_CHON", resolved: false);

                        await tx.CommitAsync();

                        return new ServerOpOutcome(
                            new WireMessage
                            {
                                Type = MessageTypes.Conflict,
                                OpId = msg.OpId,
                                Sku = sku,
                                LocalName = msg.NewName!.Trim(),
                                ServerName = product.Name,
                                ServerVersion = product.NameVersion,
                                Timestamp = DateTime.UtcNow.ToString("O")
                            },
                            ShouldBroadcast: false);
                    }

                    string newName = msg.NewName!.Trim();
                    await InsertProcessedRenameAsync(conn, tx, opGuid, clientId, sku, baseVer);
                    ProductItem? updated = await UpdateProductNameAsync(conn, tx, sku, newName);
                    await tx.CommitAsync();

                    return new ServerOpOutcome(
                        new WireMessage
                        {
                            Type = MessageTypes.Ack,
                            OpId = msg.OpId,
                            Duplicate = false,
                            Product = updated ?? product,
                            Timestamp = DateTime.UtcNow.ToString("O")
                        },
                        ShouldBroadcast: true);
                }

                // 3b. Nguoi dung chon giu ten may chu (KEEP_SERVER).
                if (resolution == ConflictResolutions.KeepServer)
                {
                    await InsertProcessedRenameAsync(conn, tx, opGuid, clientId, sku, product.NameVersion);
                    await UpsertConflictLogAsync(
                        conn, tx, opGuid, clientId, sku,
                        msg.BaseNameVersion ?? product.NameVersion, product.NameVersion,
                        msg.NewName?.Trim() ?? product.Name, product.Name,
                        ConflictResolutions.KeepServer, resolved: true);

                    await tx.CommitAsync();

                    return new ServerOpOutcome(
                        new WireMessage
                        {
                            Type = MessageTypes.Ack,
                            OpId = msg.OpId,
                            Duplicate = false,
                            Product = product,
                            Timestamp = DateTime.UtcNow.ToString("O")
                        },
                        ShouldBroadcast: false);
                }

                // 3c. Nguoi dung chon ghi de bang ten chi nhanh (OVERWRITE).
                if (resolution == ConflictResolutions.Overwrite)
                {
                    string finalName = msg.NewName!.Trim();
                    await InsertProcessedRenameAsync(conn, tx, opGuid, clientId, sku, msg.BaseNameVersion ?? product.NameVersion);
                    ProductItem? updated = await UpdateProductNameAsync(conn, tx, sku, finalName);
                    await UpsertConflictLogAsync(
                        conn, tx, opGuid, clientId, sku,
                        msg.BaseNameVersion ?? product.NameVersion, product.NameVersion,
                        finalName, product.Name,
                        ConflictResolutions.Overwrite, resolved: true);

                    await tx.CommitAsync();

                    return new ServerOpOutcome(
                        new WireMessage
                        {
                            Type = MessageTypes.Ack,
                            OpId = msg.OpId,
                            Duplicate = false,
                            Product = updated ?? product,
                            Timestamp = DateTime.UtcNow.ToString("O")
                        },
                        ShouldBroadcast: true);
                }

                await tx.RollbackAsync();
                return ErrorAck(msg.OpId, $"Resolution khong hop le: {resolution}");
            }
            catch
            {
                try { await tx.RollbackAsync(); } catch { }
                throw;
            }
        }

        private static async Task InsertProcessedRenameAsync(
            SqlConnection conn, SqlTransaction tx,
            Guid opGuid, string clientId, string sku, int baseVersion)
        {
            const string sql = @"
                INSERT INTO dbo.ProcessedOperations
                    (OpId, ClientId, OpType, SKU, Delta, BaseVersion)
                VALUES
                    (@OpId, @ClientId, N'RENAME', @SKU, 0, @BaseVersion);";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@OpId", opGuid);
            cmd.Parameters.AddWithValue("@ClientId", clientId);
            cmd.Parameters.AddWithValue("@SKU", sku);
            cmd.Parameters.AddWithValue("@BaseVersion", baseVersion);
            await cmd.ExecuteNonQueryAsync();
        }

        private static async Task<ProductItem?> UpdateProductNameAsync(
            SqlConnection conn, SqlTransaction tx, string sku, string newName)
        {
            const string sql = @"
                UPDATE dbo.Products
                SET ProductName = @NewName,
                    NameVersion = NameVersion + 1
                OUTPUT INSERTED.SKU, INSERTED.ProductName, INSERTED.StockQuantity, INSERTED.NameVersion
                WHERE SKU = @SKU;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@NewName", newName);
            cmd.Parameters.AddWithValue("@SKU", sku);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return null;

            return new ProductItem
            {
                Sku = reader.GetString(0),
                Name = reader.GetString(1),
                Stock = reader.GetInt32(2),
                NameVersion = reader.GetInt32(3)
            };
        }

        private static async Task UpsertConflictLogAsync(
            SqlConnection conn, SqlTransaction tx,
            Guid opGuid, string clientId, string sku,
            int baseVersion, int currentVersion,
            string incomingName, string currentName,
            string resolution, bool resolved)
        {
            const string sql = @"
                IF EXISTS (SELECT 1 FROM dbo.ConflictLogs WHERE OpId = @OpId)
                BEGIN
                    UPDATE dbo.ConflictLogs
                    SET Resolution = @Resolution,
                        ResolvedAt = CASE WHEN @IsResolved = 1 THEN SYSUTCDATETIME() ELSE ResolvedAt END
                    WHERE OpId = @OpId;
                END
                ELSE
                BEGIN
                    INSERT INTO dbo.ConflictLogs
                        (OpId, ClientId, SKU, BaseVersion, CurrentVersion, IncomingName, CurrentName, Resolution, ResolvedAt)
                    VALUES
                        (@OpId, @ClientId, @SKU, @BaseVersion, @CurrentVersion, @IncomingName, @CurrentName, @Resolution,
                         CASE WHEN @IsResolved = 1 THEN SYSUTCDATETIME() ELSE NULL END);
                END";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@OpId", opGuid);
            cmd.Parameters.AddWithValue("@ClientId", clientId);
            cmd.Parameters.AddWithValue("@SKU", sku);
            cmd.Parameters.AddWithValue("@BaseVersion", baseVersion);
            cmd.Parameters.AddWithValue("@CurrentVersion", currentVersion);
            cmd.Parameters.AddWithValue("@IncomingName", incomingName);
            cmd.Parameters.AddWithValue("@CurrentName", currentName);
            cmd.Parameters.AddWithValue("@Resolution", resolution);
            cmd.Parameters.AddWithValue("@IsResolved", resolved ? 1 : 0);
            await cmd.ExecuteNonQueryAsync();
        }

        private static ServerOpOutcome ErrorAck(string? opId, string error) =>
            new(
                new WireMessage
                {
                    Type = MessageTypes.Ack,
                    OpId = opId,
                    Duplicate = false,
                    Error = error,
                    Timestamp = DateTime.UtcNow.ToString("O")
                },
                ShouldBroadcast: false);
    }
}
