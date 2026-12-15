-- =====================================================
-- TABLE: dbo.Products
-- Muc dich: Luu ton kho & phien ban ten (cho phep ton am khi ban offline - Luat 5)
-- =====================================================

USE OfflineWarehouseDB;
GO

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
GO
