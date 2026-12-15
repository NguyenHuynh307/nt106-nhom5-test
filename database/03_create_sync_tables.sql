
-- =====================================================
-- DATABASE: OfflineWarehouseDB
-- Mục đích: Hỗ trợ đồng bộ dữ liệu Offline
-- =====================================================

USE OfflineWarehouseDB;
GO

-- =====================================================
-- TABLE 1: ProcessedOperations
-- Lưu những giao dịch Server đã xử lý thành công.
-- Dùng OpId để chống xử lý giao dịch trùng (D5).
-- =====================================================

IF OBJECT_ID(N'dbo.ProcessedOperations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProcessedOperations
    (
        -- Mã giao dịch duy nhất do Client tạo
        OpId UNIQUEIDENTIFIER NOT NULL,

        -- Client nào gửi giao dịch
        ClientId NVARCHAR(100) NOT NULL,

        -- Sản phẩm được thay đổi
        SKU NVARCHAR(50) NOT NULL,

        -- Số lượng thay đổi: -5 là bán 5, +10 là nhập 10
        Delta INT NOT NULL,

        -- Phiên bản dữ liệu Client ghi nhận khi tạo giao dịch
        BaseVersion INT NOT NULL,

        -- Thời điểm Server xử lý thành công
        ProcessedAt DATETIME2 NOT NULL
            DEFAULT SYSUTCDATETIME(),

        -- OpId là khóa chính, không thể lưu trùng
        CONSTRAINT PK_ProcessedOperations
            PRIMARY KEY (OpId),

        -- Sản phẩm phải tồn tại trong Products
        CONSTRAINT FK_ProcessedOperations_Products
            FOREIGN KEY (SKU) REFERENCES dbo.Products(SKU),

        -- Không chấp nhận giao dịch không làm thay đổi số lượng
        CONSTRAINT CK_ProcessedOperations_Delta
            CHECK (Delta <> 0)
    );
END
GO

-- =====================================================
-- TABLE 2: ConflictLogs
-- Lưu lịch sử xung đột khi nhiều Client cùng sửa dữ liệu.
-- Phục vụ kịch bản D4.
-- =====================================================

IF OBJECT_ID(N'dbo.ConflictLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ConflictLogs
    (
        -- ID tự động tăng của bản ghi xung đột
        ConflictId INT IDENTITY(1,1) PRIMARY KEY,

        -- Mã yêu cầu gây ra xung đột
        OpId UNIQUEIDENTIFIER NOT NULL UNIQUE,

        -- Client gửi yêu cầu chỉnh sửa
        ClientId NVARCHAR(100) NOT NULL,

        -- Sản phẩm xảy ra xung đột
        SKU NVARCHAR(50) NOT NULL,

        -- Phiên bản mà Client đang dựa vào
        BaseVersion INT NOT NULL,

        -- Phiên bản hiện tại trên Server
        CurrentVersion INT NOT NULL,

        -- Tên mà Client muốn cập nhật
        IncomingName NVARCHAR(200) NOT NULL,

        -- Tên hiện tại trong Database
        CurrentName NVARCHAR(200) NOT NULL,

        -- Thời điểm ghi nhận xung đột
        CreatedAt DATETIME2 NOT NULL
            DEFAULT SYSUTCDATETIME(),

        -- Sản phẩm phải tồn tại
        CONSTRAINT FK_ConflictLogs_Products
            FOREIGN KEY (SKU) REFERENCES dbo.Products(SKU)
    );
END
GO
