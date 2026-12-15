# NT106.R14.1 — Bài Thực Hành Số 6: Kho Hàng Ngoại Tuyến (Nhóm 5)

## Thông tin chung
- **Môn học:** Thực hành Lập trình mạng căn bản (NT106.R14.1)
- **Đề bài:** Đề A — Kho hàng ngoại tuyến (C# .NET 10 WinForms + Server Socket TCP thuần + CSDL thật)
- **Giao thức:** Socket TCP tự viết, đóng khung NDJSON 1 dòng (`\n`), mã hóa UTF-8, `AutoFlush = true`. Không dùng SignalR/gRPC/WebSocket thư viện có sẵn.

## Phân công thành viên & Nhánh Git

| Thành viên | Nhánh | Phạm vi phụ trách |
|---|---|---|
| **Thanh Nguyên** | `main` | `apps/shared/` (Contracts & Protocol), `apps/ui/` (Giao diện WinForms + `FrmConflictDialog` + `UiTheme`), Solution, tài liệu & ráp nối luồng. |
| **Hoàng Anh** | `feat/server` | `apps/server/` (`TcpListener` đa Client, nối CSDL thật, kiểm tra trùng `OpId`, cộng/trừ `Delta`, so `BaseVersion`, ghi log xung đột, Broadcast). |
| **Nhật Minh** | `feat/client` | `apps/client/` (Cài đặt `IWarehouseClientService`: nối TCP, vòng đọc nền, Heartbeat `PING`/`PONG`, hàng chờ trên đĩa bền vững, đồng bộ lại khi có mạng). |

## Cấu trúc thư mục

```text
NT106-Nhom5-LAB6/
├── NT106_Lab06_KhoHangNgoaiTuyen.sln
├── apps/
│   ├── shared/         # Hợp đồng dữ liệu (Contracts.cs) & khung gói tin (Protocol.cs)
│   ├── ui/             # Giao diện WinForms (FrmMain, FrmConflictDialog, UiTheme)
│   ├── client/         # Tầng mạng & hàng chờ trên đĩa (do Nhật Minh cài đặt trên feat/client)
│   └── server/         # Máy chủ TCP & CSDL thật (do Hoàng Anh cài đặt trên feat/server)
└── docs/
    ├── LUONG_CHAY_VA_ON_VAN_DAP_LAB6.md
    └── report/
```

## Hướng dẫn biên dịch & chạy nhanh

```powershell
# Biên dịch toàn bộ Solution
dotnet build NT106_Lab06_KhoHangNgoaiTuyen.sln

# Chạy Server (chủ chuỗi)
dotnet run --project apps/server/Warehouse.Server.csproj

# Chạy giao diện Chi nhánh (hiện chạy ở chế độ UI Preview cho tới khi ráp feat/client)
dotnet run --project apps/ui/Warehouse.DesktopUI.csproj
```

## Quy tắc Git cho thành viên khi code song song
1. Luôn kéo mới nhất từ `main` trước khi rẽ nhánh: `git checkout main && git pull origin main`.
2. Hoàng Anh làm trên `feat/server` (chỉ sửa trong `apps/server/`); Nhật Minh làm trên `feat/client` (chỉ sửa trong `apps/client/`).
3. Không sửa `apps/shared/` hay `apps/ui/` khi chưa thống nhất; kiểm tra `git status` không dính `bin/`, `obj/` trước khi đẩy lên GitHub.
