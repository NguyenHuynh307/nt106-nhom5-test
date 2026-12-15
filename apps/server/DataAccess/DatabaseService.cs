// =========================================================================
// [SERVER 1/5] apps/server/DataAccess/DatabaseService.cs
// VAI TRO: Quan ly ket noi SQL Server (OfflineWarehouseDB), tu khoi tao schema/seed
//          va truy van danh sach mat hang cho SNAPSHOT (D6) / ACK (D5).
// =========================================================================
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Warehouse.Shared;

namespace Warehouse.Server.DataAccess
{
    public sealed class DatabaseService
    {
        private readonly string _connectionString;

        public DatabaseService(string connectionString)
        {
            _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
        }

        public string ConnectionString => _connectionString;

        public async Task TestConnectionAsync()
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
        }

        // [HAM EnsureSchemaAndSeedAsync: dam bao CSDL OfflineWarehouseDB, 3 bang va du lieu mau ton tai]
        public async Task EnsureSchemaAndSeedAsync()
        {
            var targetBuilder = new SqlConnectionStringBuilder(_connectionString);
            string dbName = string.IsNullOrWhiteSpace(targetBuilder.InitialCatalog)
                ? "OfflineWarehouseDB"
                : targetBuilder.InitialCatalog;

            var masterBuilder = new SqlConnectionStringBuilder(_connectionString)
            {
                InitialCatalog = "master"
            };

            await using (var masterConn = new SqlConnection(masterBuilder.ConnectionString))
            {
                await masterConn.OpenAsync();
                const string createDbSql = @"
                    IF DB_ID(@DbName) IS NULL
                    BEGIN
                        DECLARE @sql NVARCHAR(512) = N'CREATE DATABASE ' + QUOTENAME(@DbName) + N';';
                        EXEC(@sql);
                    END";
                await using var cmd = new SqlCommand(createDbSql, masterConn);
                cmd.Parameters.AddWithValue("@DbName", dbName);
                await cmd.ExecuteNonQueryAsync();
            }

            await using var dbConn = new SqlConnection(_connectionString);
            await dbConn.OpenAsync();

            const string schemaSql = @"
                IF OBJECT_ID(N'dbo.Products', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.Products
                    (
                        ProductId INT IDENTITY(1,1) PRIMARY KEY,
                        SKU NVARCHAR(50) NOT NULL UNIQUE,
                        ProductName NVARCHAR(200) NOT NULL,
                        StockQuantity INT NOT NULL DEFAULT 0,
                        NameVersion INT NOT NULL DEFAULT 1,
                        CONSTRAINT CK_Products_NameVersion CHECK (NameVersion >= 1)
                    );
                END
                ELSE
                BEGIN
                    IF OBJECT_ID(N'dbo.CK_Products_Stock', N'C') IS NOT NULL
                    BEGIN
                        ALTER TABLE dbo.Products DROP CONSTRAINT CK_Products_Stock;
                    END
                END

                IF OBJECT_ID(N'dbo.ProcessedOperations', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.ProcessedOperations
                    (
                        OpId UNIQUEIDENTIFIER NOT NULL,
                        ClientId NVARCHAR(100) NOT NULL,
                        OpType NVARCHAR(30) NOT NULL CONSTRAINT DF_ProcessedOperations_OpType DEFAULT N'STOCK_DELTA',
                        SKU NVARCHAR(50) NOT NULL,
                        Delta INT NOT NULL,
                        BaseVersion INT NOT NULL,
                        ProcessedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
                        CONSTRAINT PK_ProcessedOperations PRIMARY KEY (OpId),
                        CONSTRAINT FK_ProcessedOperations_Products FOREIGN KEY (SKU) REFERENCES dbo.Products(SKU)
                    );
                END
                ELSE
                BEGIN
                    IF OBJECT_ID(N'dbo.CK_ProcessedOperations_Delta', N'C') IS NOT NULL
                    BEGIN
                        ALTER TABLE dbo.ProcessedOperations DROP CONSTRAINT CK_ProcessedOperations_Delta;
                    END
                    IF COL_LENGTH(N'dbo.ProcessedOperations', N'OpType') IS NULL
                    BEGIN
                        ALTER TABLE dbo.ProcessedOperations
                        ADD OpType NVARCHAR(30) NOT NULL CONSTRAINT DF_ProcessedOperations_OpType DEFAULT N'STOCK_DELTA';
                    END
                END

                IF OBJECT_ID(N'dbo.ConflictLogs', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.ConflictLogs
                    (
                        ConflictId INT IDENTITY(1,1) PRIMARY KEY,
                        OpId UNIQUEIDENTIFIER NOT NULL UNIQUE,
                        ClientId NVARCHAR(100) NOT NULL,
                        SKU NVARCHAR(50) NOT NULL,
                        BaseVersion INT NOT NULL,
                        CurrentVersion INT NOT NULL,
                        IncomingName NVARCHAR(200) NOT NULL,
                        CurrentName NVARCHAR(200) NOT NULL,
                        Resolution NVARCHAR(50) NOT NULL CONSTRAINT DF_ConflictLogs_Resolution DEFAULT N'CHO_NGUOI_DUNG_CHON',
                        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
                        ResolvedAt DATETIME2 NULL,
                        CONSTRAINT FK_ConflictLogs_Products FOREIGN KEY (SKU) REFERENCES dbo.Products(SKU)
                    );
                END
                ELSE
                BEGIN
                    IF COL_LENGTH(N'dbo.ConflictLogs', N'Resolution') IS NULL
                    BEGIN
                        ALTER TABLE dbo.ConflictLogs
                        ADD Resolution NVARCHAR(50) NOT NULL CONSTRAINT DF_ConflictLogs_Resolution DEFAULT N'CHO_NGUOI_DUNG_CHON';
                    END
                    IF COL_LENGTH(N'dbo.ConflictLogs', N'ResolvedAt') IS NULL
                    BEGIN
                        ALTER TABLE dbo.ConflictLogs
                        ADD ResolvedAt DATETIME2 NULL;
                    END
                END

                IF NOT EXISTS (SELECT 1 FROM dbo.Products)
                BEGIN
                    INSERT INTO dbo.Products (SKU, ProductName, StockQuantity, NameVersion)
                    VALUES
                        (N'SKU-100', N'Bút bi', 50, 1),
                        (N'SKU-200', N'Thước kẻ 20cm', 30, 1);
                END";

            await using var schemaCmd = new SqlCommand(schemaSql, dbConn);
            await schemaCmd.ExecuteNonQueryAsync();
        }

        public async Task<List<ProductItem>> GetAllProductsAsync()
        {
            var list = new List<ProductItem>();
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            const string sql = @"
                SELECT SKU, ProductName, StockQuantity, NameVersion
                FROM dbo.Products
                ORDER BY SKU;";

            await using var cmd = new SqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new ProductItem
                {
                    Sku = reader.GetString(0),
                    Name = reader.GetString(1),
                    Stock = reader.GetInt32(2),
                    NameVersion = reader.GetInt32(3)
                });
            }
            return list;
        }

        public async Task<ProductItem?> GetProductBySkuAsync(
            SqlConnection conn,
            SqlTransaction? transaction,
            string sku)
        {
            const string sql = @"
                SELECT SKU, ProductName, StockQuantity, NameVersion
                FROM dbo.Products
                WHERE SKU = @SKU;";

            await using var cmd = new SqlCommand(sql, conn, transaction);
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
    }
}
