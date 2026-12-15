-- Thêm dữ liệu sản phẩm mẫu để kiểm thử
USE OfflineWarehouseDB;
GO

-- Chỉ thêm nếu SKU chưa tồn tại
IF NOT EXISTS (
    SELECT 1 FROM dbo.Products
    WHERE SKU = N'SKU-100'
)
BEGIN
    INSERT INTO dbo.Products
        (SKU, ProductName, StockQuantity, NameVersion)
    VALUES
        (N'SKU-100', N'But bi xanh', 50, 1);
END
GO