-- =====================================================
-- SEED: Du lieu mau ban dau cho kich ban D1-D7
-- =====================================================

USE OfflineWarehouseDB;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Products WHERE SKU = N'SKU-100')
BEGIN
    INSERT INTO dbo.Products (SKU, ProductName, StockQuantity, NameVersion)
    VALUES (N'SKU-100', N'Bút bi', 50, 1);
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Products WHERE SKU = N'SKU-200')
BEGIN
    INSERT INTO dbo.Products (SKU, ProductName, StockQuantity, NameVersion)
    VALUES (N'SKU-200', N'Thước kẻ 20cm', 30, 1);
END
GO
