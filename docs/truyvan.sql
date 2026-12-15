-- =========================================================================
-- CAU TRUY VAN SQL SERVER PHUC VU CHAM DEMO LAB 6 - DE A
-- Chay trong SSMS hoac sqlcmd tren database OfflineWarehouseDB
-- =========================================================================
USE OfflineWarehouseDB;
GO

-- 1. Dem tong so phieu da xu ly tren Server (ghi N0 truoc D5; sau D5 phai tang dung 20)
SELECT COUNT(*) AS TongPhieuDaNhan FROM dbo.ProcessedOperations;

-- 2. Dem rieng theo ma mat hang (vd SKU-200 trong D5 phai dung 20)
SELECT COUNT(*) AS SoPhieuSKU200 FROM dbo.ProcessedOperations WHERE SKU = N'SKU-200';

-- 3. Thong ke theo tung chi nhanh
SELECT ClientId, OpType, COUNT(*) AS SoPhieu
FROM dbo.ProcessedOperations
GROUP BY ClientId, OpType;

-- 4. Kiem tra ton kho & phien ban ten hien tai (D1, D3, D4)
SELECT SKU, ProductName, StockQuantity, NameVersion FROM dbo.Products ORDER BY SKU;

-- 5. Kiem khop ton goc 50 + tong Delta tren SKU-100 phai bang StockQuantity hien tai
SELECT
    p.SKU,
    p.StockQuantity AS TonHienTai,
    50 + COALESCE(SUM(o.Delta), 0) AS TonTinhLaiTuLog
FROM dbo.Products p
LEFT JOIN dbo.ProcessedOperations o
    ON o.SKU = p.SKU AND o.OpType = N'STOCK_DELTA'
WHERE p.SKU = N'SKU-100'
GROUP BY p.SKU, p.StockQuantity;

-- 6. Kiem tra nhat ky xung dot doi ten (D4)
SELECT ConflictId, OpId, ClientId, SKU, BaseVersion, CurrentVersion,
       IncomingName, CurrentName, Resolution, CreatedAt, ResolvedAt
FROM dbo.ConflictLogs
ORDER BY ConflictId;
GO
