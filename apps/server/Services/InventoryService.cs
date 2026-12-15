// =========================================================================
// [SERVER 2/5] apps/server/Services/InventoryService.cs
// VAI TRO: Xu ly STOCK_DELTA trong 1 SqlTransaction (chong trung OpId -> Duplicate ACK - D5,
//          cong don Delta -> tra ACK kem Product hien tai - D3).
// =========================================================================
using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Warehouse.Server.DataAccess;
using Warehouse.Shared;

namespace Warehouse.Server.Services
{
    public sealed record ServerOpOutcome(WireMessage Reply, bool ShouldBroadcast);

    public sealed class InventoryService
    {
        private readonly DatabaseService _db;

        public InventoryService(DatabaseService db)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
        }

        // [HAM ApplyStockDeltaAsync: 1 transaction duy nhat ghi ProcessedOperations + cong Delta vao Products]
        public async Task<ServerOpOutcome> ApplyStockDeltaAsync(WireMessage msg)
        {
            if (!Guid.TryParse(msg.OpId, out Guid opGuid) || opGuid == Guid.Empty ||
                string.IsNullOrWhiteSpace(msg.ClientId) ||
                string.IsNullOrWhiteSpace(msg.Sku) ||
                !msg.Delta.HasValue || msg.Delta.Value == 0)
            {
                return ErrorAck(msg.OpId, "Du lieu phieu STOCK_DELTA khong hop le.");
            }

            string sku = msg.Sku.Trim();
            string clientId = msg.ClientId.Trim();
            int delta = msg.Delta.Value;

            await using var conn = new SqlConnection(_db.ConnectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                // 1. Chen OpId truoc: khoa chinh UNIQUEIDENTIFIER tu choi neu phieu da tung xu ly (D5).
                const string insertSql = @"
                    INSERT INTO dbo.ProcessedOperations
                        (OpId, ClientId, OpType, SKU, Delta, BaseVersion)
                    VALUES
                        (@OpId, @ClientId, N'STOCK_DELTA', @SKU, @Delta, 0);";

                await using (var insertCmd = new SqlCommand(insertSql, conn, tx))
                {
                    insertCmd.Parameters.AddWithValue("@OpId", opGuid);
                    insertCmd.Parameters.AddWithValue("@ClientId", clientId);
                    insertCmd.Parameters.AddWithValue("@SKU", sku);
                    insertCmd.Parameters.AddWithValue("@Delta", delta);
                    await insertCmd.ExecuteNonQueryAsync();
                }

                // 2. Cong/tru tuong doi truc tiep trong SQL Server (khong ghi de so ton tuyet doi - D3).
                const string updateSql = @"
                    UPDATE dbo.Products
                    SET StockQuantity = StockQuantity + @Delta
                    OUTPUT INSERTED.SKU, INSERTED.ProductName, INSERTED.StockQuantity, INSERTED.NameVersion
                    WHERE SKU = @SKU;";

                ProductItem? updated = null;
                await using (var updateCmd = new SqlCommand(updateSql, conn, tx))
                {
                    updateCmd.Parameters.AddWithValue("@Delta", delta);
                    updateCmd.Parameters.AddWithValue("@SKU", sku);

                    await using var reader = await updateCmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        updated = new ProductItem
                        {
                            Sku = reader.GetString(0),
                            Name = reader.GetString(1),
                            Stock = reader.GetInt32(2),
                            NameVersion = reader.GetInt32(3)
                        };
                    }
                }

                if (updated == null)
                {
                    await tx.RollbackAsync();
                    return ErrorAck(msg.OpId, $"Khong tim thay san pham {sku}.");
                }

                await tx.CommitAsync();

                return new ServerOpOutcome(
                    new WireMessage
                    {
                        Type = MessageTypes.Ack,
                        OpId = msg.OpId,
                        Duplicate = false,
                        Product = updated,
                        Timestamp = DateTime.UtcNow.ToString("O")
                    },
                    ShouldBroadcast: true);
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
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
            catch (SqlException ex) when (ex.Number == 547)
            {
                await tx.RollbackAsync();
                return ErrorAck(msg.OpId, $"Khong tim thay san pham {sku}.");
            }
            catch
            {
                try { await tx.RollbackAsync(); } catch { }
                throw;
            }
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
