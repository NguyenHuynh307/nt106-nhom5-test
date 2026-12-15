-- =====================================================
-- TABLES: dbo.ProcessedOperations & dbo.ConflictLogs
-- Muc dich: Chong trung OpId (D5) va ghi vet xung dot doi ten (D4)
-- =====================================================

USE OfflineWarehouseDB;
GO

IF OBJECT_ID(N'dbo.ProcessedOperations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProcessedOperations
    (
        OpId UNIQUEIDENTIFIER NOT NULL,
        ClientId NVARCHAR(100) NOT NULL,
        OpType NVARCHAR(30) NOT NULL DEFAULT N'STOCK_DELTA',
        SKU NVARCHAR(50) NOT NULL,
        Delta INT NOT NULL,
        BaseVersion INT NOT NULL,
        ProcessedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_ProcessedOperations PRIMARY KEY (OpId),
        CONSTRAINT FK_ProcessedOperations_Products FOREIGN KEY (SKU) REFERENCES dbo.Products(SKU)
    );
END
GO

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
        Resolution NVARCHAR(50) NOT NULL DEFAULT N'CHO_NGUOI_DUNG_CHON',
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        ResolvedAt DATETIME2 NULL,
        CONSTRAINT FK_ConflictLogs_Products FOREIGN KEY (SKU) REFERENCES dbo.Products(SKU)
    );
END
GO
