
-- =====================================================
-- DATABASE: OfflineWarehouseDB
-- Mục đích: Lưu trữ dữ liệu quản lý kho trung tâm
-- =====================================================

-- Kiểm tra Database đã tồn tại chưa
-- Nếu chưa tồn tại thì mới tạo
IF DB_ID(N'OfflineWarehouseDB') IS NULL
BEGIN
    CREATE DATABASE OfflineWarehouseDB;
END
GO

-- Chọn Database để làm việc
USE OfflineWarehouseDB;
GO

-- Kiểm tra Database hiện tại
SELECT DB_NAME() AS CurrentDatabase;
GO
