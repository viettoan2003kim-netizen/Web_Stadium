# ⚽ PitchHub — Web đặt sân bóng

> Đồ án môn học · ASP.NET Core 8 · SQL Server · Razor + Vanilla JS

## 📦 Yêu cầu hệ thống

- **.NET 8 SDK** ([download](https://dotnet.microsoft.com/download/dotnet/8.0))
- **SQL Server 2019+** (Developer / Express)
- **sqlcmd** (đi kèm SQL Server tools)
- *(tuỳ chọn)* Trình duyệt **Chrome / Edge / Cốc Cốc** để dùng Voice Command

## 🚀 Cài đặt lần đầu

```bash
# 1. Clone về máy
git clone https://github.com/<your-user>/Web_Stadium.git
cd Web_Stadium

# 2. Sao chép file cấu hình mẫu và điền secret riêng
cp Web_Stadium/appsettings.json.example Web_Stadium/appsettings.json
# Mở Web_Stadium/appsettings.json → đổi JWT:Secret, có thể dán Gemini:ApiKey
# Nếu DB không phải localhost mặc định → đổi ConnectionStrings:ConnectedDb

# 3. Tạo database từ EF Migrations (đảm bảo SQL Server đang chạy)
dotnet ef database update --project Web_Stadium

# 4. Seed dữ liệu demo (tài khoản, sân, đơn mẫu)
sqlcmd -S localhost -E -d SanBongBTL -i db/seed-data.sql

# 5. Chạy app
dotnet run --project Web_Stadium
```

Truy cập **http://localhost:5290** sau khi thấy log `Now listening on:`.

## 🔑 Tài khoản demo (mật khẩu chung `123456`)

| Vai trò | Email | Truy cập |
|---------|-------|---------|
| Admin | `admin@gmail.com` | `/Admin` |
| Owner | `owner@gmail.com` | `/Owner` |
| **Staff** | `staff@gmail.com` | `/Staff` |
| Staff ca sáng | `staff2@gmail.com` | `/Staff` |
| Staff ca tối | `staff3@gmail.com` | `/Staff` |
| User | `user@gmail.com` | `/Home` |

## 🛠️ Tài liệu kỹ thuật

- [`STAFF_SPEC.md`](STAFF_SPEC.md) — đặc tả chi tiết phân hệ Staff
- `Web_Stadium/Migrations/` — EF Core migrations
- `db/seed-data.sql` — script seed dữ liệu demo

## 📁 Cấu trúc thư mục chính

```
Web_Stadium/
├── Controllers/         # AdminController, OwnerController, StaffController, …
├── EFCore/              # DbContext + Entity models
├── End/                 # Background services
├── Filters/             # AuthFilter
├── Migrations/          # EF Core migrations
├── Views/               # Razor views chia theo controller
│   ├── Staff/           # Index, CheckIn, POS, CheckOut, SuCo, ChotCa, PhieuThu
│   └── Shared/          # _Layout, _StaffVoice
├── wwwroot/             # CSS, JS, images, libs
│   ├── css/staff.css    # Stylesheet dùng chung cho Staff
│   └── js/staff-voice.js  # Voice Command client
├── appsettings.json     # ⚠️ Cấu hình thật (gitignored)
├── appsettings.json.example  # Template
└── Program.cs
```

## 🎤 Tính năng nổi bật (Phân hệ Staff)

- ✅ **Dashboard ca trực** thông minh — phát hiện đơn quá giờ tự động
- ✅ **POS mini** dạng grid với 7 dịch vụ, trừ kho realtime
- ✅ **Phiếu thu in được** sau check-out
- ✅ **Đối soát cuối ca** — nhiều đợt/ngày, tính cọc no-show
- ✅ **Audit Log** mọi hành động Staff
- ✅ **Voice Command tiếng Việt** với AI Gemini fallback (1500 req/ngày free)
- ✅ **Demo Auto Rollover** — data tự update mỗi ngày khi demo

## 🔐 Lưu ý bảo mật

- **`appsettings.json` KHÔNG được commit** (đã có trong `.gitignore`).
  Mỗi máy phải copy `appsettings.json.example` rồi điền JWT secret riêng.
- **Gemini API Key** lấy free tại https://aistudio.google.com/apikey
- Mật khẩu trong DB đều **BCrypt hash** (không lưu plaintext).

## 🐛 Báo lỗi thường gặp

| Lỗi | Cách khắc phục |
|-----|---------------|
| `No connection could be made to SQL Server` | Khởi động SQL Server service, bật TCP/IP trong SQL Server Configuration Manager |
| `dotnet ef: command not found` | `dotnet tool install --global dotnet-ef` |
| Voice không nhận | Kiểm tra trình duyệt là Chrome/Edge/Cốc Cốc, allow mic permission |
| `Cannot insert duplicate key` khi chốt ca | DB còn unique constraint cũ — xóa: `DROP INDEX UQ_ChotCas_Staff_Ngay ON ChotCas` |

## 👥 Nhóm thực hiện

- **Vũ Nguyễn Tuấn Kiệt** — Admin / User
- **Nguyễn Công Nam** — Owner
- **Đào Việt Toàn** — **Staff** (xem `STAFF_SPEC.md`)

---

> Học viện Kỹ thuật Quân sự · Năm học 2025–2026
