# NT106.R14.1 — Bài Thực Hành Số 6: Kho Hàng Ngoại Tuyến (Nhóm 5)

## Thông tin chung
- **Môn học:** Thực hành Lập trình mạng căn bản (NT106.R14.1)
- **Đề bài:** Đề A — Kho hàng ngoại tuyến (WinForms C# .NET 10 + Server Socket TCP + CSDL SQL Server)
- **Giao thức:** TCP Socket tự viết, bản tin JSON phẳng 1 dòng kết thúc `\n`, UTF-8 không BOM, `AutoFlush = true`, cổng mặc định `9000` (không dùng SignalR, gRPC hay WebSocket thư viện).

## Phân công thành viên & Nhánh Git

| Thành viên | Nhánh | Phạm vi phụ trách |
|---|---|---|
| **Thanh Nguyên** | `main` | `apps/shared/` (Contracts & Protocol), giao diện WinForms (`FrmMain`, `FrmConflictDialog`, `UiTheme`), Solution, tài liệu & ghép nối luồng. |
| **Nhật Minh** | `feat/client` | Lõi Client trong `apps/client/` (`TcpSyncClient`, `LocalStorageService`, `TcpWarehouseClientService`): kết nối TCP, Heartbeat `PING`/`PONG` < 5s, hàng chờ trên đĩa bền vững, xả tuần tự sau `ACK`. |
| **Hoàng Anh** | `feat/server` | `apps/server/` & `database/`: `TcpListener` cổng `9000`, CSDL SQL Server `OfflineWarehouseDB`, kiểm tra trùng `OpId`, cộng dồn `Delta`, so `BaseNameVersion` & `Resolution`, ghi `ConflictLogs`, phát `STATE_UPDATE`. |

## Cấu trúc thư mục

```text
NT106-Nhom5-LAB6/
├── NT106_Lab06_KhoHangNgoaiTuyen.sln   # Thứ tự mở sẵn: Client -> Server -> Shared
├── apps/
│   ├── client/                         # Ứng dụng Desktop WinForms + Socket/Outbox/Data
│   │   ├── Program.cs                  # Điểm khởi chạy chính của Client
│   │   ├── Forms/                      # FrmMain.cs, FrmConflictDialog.cs
│   │   ├── UI/                         # UiTheme.cs
│   │   ├── Network/                    # TcpSyncClient.cs (Heartbeat & xả hàng chờ)
│   │   ├── Storage/                    # LocalStorageService.cs (Data\<BranchId>\)
│   │   └── Services/                   # TcpWarehouseClientService.cs
│   ├── server/                         # Máy chủ TCP & SQL Server
│   │   ├── Program.cs
│   │   ├── TcpServer.cs
│   │   ├── DataAccess/DatabaseService.cs
│   │   └── Services/                   # InventoryService.cs, ProductService.cs
│   └── shared/                         # Thư viện dùng chung (Contracts.cs, Protocol.cs)
├── database/                           # Script tạo DB OfflineWarehouseDB & seed dữ liệu mẫu
└── docs/
    ├── truyvan.sql                     # Câu truy vấn SQL Server phục vụ chấm demo (D3, D4, D5)
    └── report/
```

## Dữ liệu cục bộ & nhật ký (`Data\<BranchId>\`)
Khi chạy `Warehouse.Client`, dữ liệu của từng chi nhánh (mặc định `CN-A`) được lưu ngay cạnh thư mục chạy tại `Data\<BranchId>\`:
- `outbox.json`: hàng chờ các phiếu chưa nhận `ACK` (ghi qua file `.tmp` rồi `File.Move` nguyên tử).
- `products.json`: bản tồn kho gần nhất do Server trả về (`SNAPSHOT` / `ACK` / `STATE_UPDATE`).
- `client.log`: nhật ký lịch sử đồng bộ UTF-8 (có nút **Mở thư mục Data** ngay trên giao diện).

## Hướng dẫn biên dịch & chạy nhanh

```powershell
# Biên dịch toàn bộ Solution
dotnet build NT106_Lab06_KhoHangNgoaiTuyen.sln

# Chạy Server (mặc định cổng 9000, tự khởi tạo OfflineWarehouseDB trên localhost nếu chưa có)
dotnet run --project apps/server/Warehouse.Server.csproj

# Chạy ứng dụng Chi nhánh Client (chạy 2+ cửa sổ với Chi nhánh khác nhau để demo)
dotnet run --project apps/client/Warehouse.Client.csproj
```

## Quy tắc Git
1. Luôn kéo mới nhất từ `main`: `git checkout main && git pull origin main`.
2. Không commit `bin/`, `obj/`, `Data/` lên GitHub.
