
-- =============================================
-- TABLE: Products
-- Mục đích: Lưu thông tin sản phẩm và tồn kho
-- =============================================

USE OfflineWarehouseDB;
GO

-- Chỉ tạo bảng nếu bảng chưa tồn tại
IF OBJECT_ID(N'dbo.Products', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Products
    (
        -- ID nội bộ, tự động tăng và là khóa chính
        ProductId INT IDENTITY(1,1) PRIMARY KEY,

        -- Mã sản phẩm, không được trùng nhau
        SKU NVARCHAR(50) NOT NULL UNIQUE,

        -- Tên sản phẩm
        ProductName NVARCHAR(200) NOT NULL,

        -- Số lượng tồn kho hiện tại
        StockQuantity INT NOT NULL DEFAULT 0,

        -- Phiên bản tên, dùng phát hiện xung đột D4
        NameVersion INT NOT NULL DEFAULT 1,

        -- Không cho phép tồn kho âm
        CONSTRAINT CK_Products_Stock
            CHECK (StockQuantity >= 0),

        -- Phiên bản phải bắt đầu từ 1
        CONSTRAINT CK_Products_NameVersion
            CHECK (NameVersion >= 1)
    );
END
GO
