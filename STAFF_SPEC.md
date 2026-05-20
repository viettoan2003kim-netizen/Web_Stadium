# 👷 ĐẶC TẢ PHÂN HỆ STAFF — PitchHub

> **Tác giả:** Đào Việt Toàn
> **Module:** Staff — Nhân viên trực sân
> **Phiên bản:** 2.0 (mở rộng từ spec PitchHubBCHC mục 3.3 & 5.7)
> **Stack:** ASP.NET Core 8 · Entity Framework Core 8 · SQL Server · Razor Views · Vanilla JS · Web Speech API · Google Gemini Free Tier

---

## 1. Tổng quan & mục đích

Phân hệ **Staff** phục vụ nhân viên trực sân tại quầy — lực lượng vận hành trực tiếp với khách hàng. Mục tiêu của phân hệ là **tự động hóa toàn bộ quy trình tiếp khách, thu tiền, đối soát tài chính** trong khi vẫn **giới hạn nghiêm ngặt quyền hạn của Staff** (không cho sửa giá, không xem báo cáo của Owner, không truy cập dữ liệu sân khác).

### Quy trình nghiệp vụ chuẩn của một ca trực

```
        ┌────────────────────────────────────────────┐
        │  KHÁCH ĐẶT SÂN ONLINE (đã thanh toán cọc) │
        └────────────────┬──────────────────────────┘
                         ↓
   ┌─────────────────────┴───────────────────────┐
   │  STAFF mở Dashboard ca trực                 │
   │  → thấy 4 nhóm đơn: Quá giờ / Đang sử dụng  │
   │    / Sắp đến / Hoàn thành                   │
   └────────┬──────────┬─────────┬───────────────┘
            ↓          ↓         ↓
       ┌────┴───┐  ┌───┴───┐  ┌──┴──────────┐
       │ Đón    │  │ POS   │  │ Báo sự cố   │
       │ khách  │  │ thêm  │  │ no-show /   │
       │(check  │  │ dịch  │  │ hỏng hóc    │
       │ -in)   │  │ vụ    │  │             │
       └───┬────┘  └───┬───┘  └─────────────┘
           │           ↓
           │      ┌────┴────────┐
           │      │ Check-out   │
           │      │ + Phiếu thu │
           │      └────┬────────┘
           │           ↓
           ↓           ↓
       (Đang đá)  (Hoàn thành)
                  │
                  └────────────┐
                               ↓
                    ┌──────────┴──────────┐
                    │ ĐỐI SOÁT CUỐI CA    │
                    │ (chốt tiền mặt)     │
                    └─────────────────────┘
```

---

## 2. Cấu trúc chức năng

### 2.1 Bản đồ chức năng

| # | Chức năng | URL | Mục đích |
|---|-----------|-----|---------|
| 1 | **Dashboard ca trực** | `GET /Staff` | Tổng quan đơn của sân được phân công |
| 2 | **Tra cứu & Check-in** | `GET /Staff/CheckIn` | Danh sách đơn chờ + form tra cứu mã/SĐT |
| 2b | Thực hiện check-in | `POST /Staff/ThucHienCheckIn` | Chuyển `DaXacNhan` → `DangSuDung` |
| 3 | **POS mini** | `GET /Staff/POS/{id}` | Bán dịch vụ tại quầy (nước, áo, bóng, …) |
| 3b | Thêm dịch vụ | `POST /Staff/ThemDichVuPOS` | Cộng vào đơn + trừ kho |
| 4 | **Check-out** | `GET /Staff/CheckOut/{id}` | Tổng kết tiền sân + dịch vụ |
| 4b | Thực hiện check-out | `POST /Staff/ThucHienCheckOut` | Chuyển `DangSuDung` → `HoanThanh` |
| 5 | **Phiếu thu** | `GET /Staff/PhieuThu/{id}` | In hoá đơn cho khách |
| 6 | **Báo sự cố** | `GET /Staff/SuCo` | No-show / Hỏng hóc |
| 6b | Ghi nhận sự cố | `POST /Staff/GhiNhanSuCo` | Gán LoaiSuCo cho đơn |
| 7 | **Đối soát cuối ca** | `GET /Staff/ChotCa` | Tổng kết doanh thu + tiền mặt |
| 7b | Xác nhận chốt ca | `POST /Staff/XacNhanChotCa` | Lưu ChotCa record |
| 8 | **Voice Parser** | `POST /Staff/VoiceParse` | AI hiểu lệnh giọng nói (Gemini) |
| 9 | AJAX slot status | `GET /Staff/GetTrangThaiSlots` | Realtime polling |

### 2.2 Giới hạn quyền hạn Staff (đối chiếu spec 3.3)

Staff **KHÔNG ĐƯỢC PHÉP**:
- ❌ Sửa đơn giá sân hoặc dịch vụ
- ❌ Thay đổi khung giờ hoạt động
- ❌ Xem báo cáo tài chính tổng hợp của Owner
- ❌ Truy cập dữ liệu sân khác (cách ly multi-tenant)

→ Kiểm soát bằng `[YeuCauDangNhap("Staff")]` ở mức class controller + filter `GetSanDuocGiaoAsync()` trong mọi action: chỉ trả về dữ liệu sân thuộc bảng `StaffSanPhanCong` của Staff đang đăng nhập.

---

## 3. Thiết kế dữ liệu

### 3.1 Entity mới: `ChotCa` (chốt ca / đối soát cuối ca)

```csharp
public partial class ChotCa
{
    public int Id { get; set; }
    public int StaffId { get; set; }              // FK Users
    public DateTime NgayCa { get; set; }          // ngày làm việc

    public int SoDonHoanThanh { get; set; }       // số đơn đã check-out trong ca
    public int SoDonNoShow { get; set; }
    public int SoDonSuCo { get; set; }

    public decimal DoanhThuCa { get; set; }       // sân + dịch vụ + phạt cọc
    public decimal DoanhThuPhatCoc { get; set; }  // riêng phạt no-show
    public decimal TongCocDaThu { get; set; }     // cọc thu online
    public decimal TienMatHeThong { get; set; }   // = DoanhThuCa − TongCocDaThu
    public decimal TienMatThucThu { get; set; }   // Staff khai báo
    public decimal ChenhLech { get; set; }        // ThucThu − HeThong

    public string? GhiChu { get; set; }
    public DateTime ThoiGianChot { get; set; }

    public virtual User Staff { get; set; }
}
```

**Cho phép NHIỀU đợt chốt/ngày** (ca sáng, ca chiều, ca tối). Mỗi đợt = delta so với đợt trước.

### 3.2 Tận dụng entity sẵn có

| Bảng | Vai trò với Staff |
|------|-----------------|
| `Users` | Tài khoản (`VaiTro='Staff'`, `OwnerIdCuaStaff`) |
| `StaffSanPhanCong` | N-N giữa Staff và Sân được phân công |
| `SanBongs` | Sân Staff quản lý |
| `KhungGios` | Slot thời gian |
| `DatSans` | Đơn đặt sân — Staff thao tác chuyển trạng thái |
| `DatSan_DichVus` | Liên kết đơn ↔ dịch vụ (POS) |
| `DichVus` | Dịch vụ bán tại sân (kèm `TonKho`) |
| `AuditLogs` | Nhật ký mọi action của Staff (spec 5.5) |

### 3.3 State Machine của `DatSan` qua góc nhìn Staff

```
        ChoDuyet ──(Payment Gateway)──> DaXacNhan
                                         │
                            ┌────────────┴────────────┐
                  (Staff: CheckIn)            (Staff: GhiNhanSuCo NoShow)
                            ↓                            ↓
                       DangSuDung                       DaHuy
                            │
                  (Staff: CheckOut)
                            ↓
                       HoanThanh
                            │
                  (Staff: ChotCa)
                            ↓
                  Quyết toán ca trực
```

---

## 4. Các tính năng nổi bật

### 4.1 Cảnh báo đơn quá giờ tự động (#3)

**Vấn đề:** Khách trễ check-in dễ bị Staff bỏ sót trong danh sách "Sắp đến".

**Giải pháp:** Trong `Index()`, tách `DaXacNhan` thành 2 nhóm:
- **Quá giờ:** giờ bắt đầu đã trôi qua > 15 phút → render trong section đỏ riêng, badge `⏰ Trễ X tiếng Y phút` nhấp nháy
- **Sắp đến:** còn trong tương lai → section xanh

3 hành động pill gradient (không còn nút Check-in trực tiếp):
- 📞 **Gọi** (tel: link) — primary
- 🔄 **Re-check** (khách đến muộn vẫn nhận) — secondary
- ❌ **No-show** — destructive

### 4.2 Audit Log mọi hành động (#2)

Mỗi action ghi DB nội bộ qua `GhiLog(hanhDong, doiTuong, doiTuongId, moTa)`:

| Hành động | Mô tả |
|-----------|-------|
| `CheckIn` | Đơn X đã check-in |
| `CheckOut` | Đơn X — tổng Yđ, thu thêm Zđ |
| `ThemDichVuPOS` | +N dịch vụ vào đơn X (Yđ) |
| `BaoSuCo` | Loại NoShow/HongHoc đơn X: ghi chú |
| `ChotCa` | Chốt ca lúc HH:mm — DT Xđ, thu Yđ, chênh Zđ |

→ Admin truy vết qua `/Admin/AuditLog`.

### 4.3 Đối soát cuối ca với nhiều đợt (#1)

**Logic tính delta:**

```csharp
TổngHoanThanh_All = SUM(TongTien của HoanThanh hôm nay do Staff này check-out)
TổngPhạtCọc_All  = SUM(TienCoc của No-show hôm nay)
TổngCọc_All      = SUM(TienCoc của HoanThanh) + TổngPhạtCọc_All

DoanhThuCa_All   = TổngHoanThanh_All + TổngPhạtCọc_All

Cho ca hiện tại:
  DoanhThu     = DoanhThuCa_All − SUM(các ChotCa trước.DoanhThuCa)
  TongCoc      = TổngCọc_All − SUM(các ChotCa trước.TongCocDaThu)
  TienMatKỳVọng = DoanhThu − TongCoc

  Chênh lệch = TienMatThucThu − TienMatKỳVọng
```

**Phương án xử lý cọc No-show** (mục 8.1 spec):
- Cọc đã thu online → cộng vào cả `DoanhThuCa` lẫn `TongCocDaThu`
- → `TienMatHeThong` **không đổi** (đúng vì cọc đã trả online, không cần thu thêm)
- → Hoa hồng Owner/Admin tính trên `DoanhThuCa` bao gồm cả phạt cọc

### 4.4 Voice Command — Điều khiển bằng giọng nói tiếng Việt

**Tầng 1 — Regex local (free, offline)**

- Web Speech API với `lang='vi-VN'`, `maxAlternatives=5`
- Parser tiếng Việt hiểu **số tới 99** ("hai mươi mốt", "ba mươi tư"…)
- Hỗ trợ **khẩu ngữ tự nhiên** đa dạng:

| Lệnh chuẩn | Câu khẩu ngữ chấp nhận |
|------------|-------------------------|
| Check-in | "đón đơn 1", "khách số 3 đến rồi", "cho vào sân đơn 4" |
| Check-out | "thu tiền đơn 2", "kết thúc đơn 3", "ra sân đơn 4" |
| No-show | "vắng đơn 1", "khách bùng đơn 2" |
| POS | "thêm dịch vụ đơn 3", "bán cho đơn 4" |
| Gọi | "alo đơn 1", "điện cho đơn 2" |

**Tầng 2 — AI Fallback (Google Gemini Free)**

Khi regex không khớp, JS gọi `POST /Staff/VoiceParse` → backend proxy đến Gemini API:
- Free tier 1500 request/ngày
- Hiểu câu tự nhiên: *"Khách bàn số 3 vừa tới đó làm thủ tục đi"* → `{ action: "checkin", stt: 3 }`
- Cấu hình qua `appsettings.json` → `Gemini:ApiKey`

**UX:**
- Mic FAB floating góc dưới phải mọi trang Staff
- Click → bật mic + hiện tooltip mẫu lệnh trong 7s
- Speech detected → modal confirm "Bạn vừa nói: X. Xác nhận?"
- Trả lời: "có"/"không" hoặc click button
- TTS đọc lại confirm để Staff nghe đúng

### 4.5 In phiếu thu sau check-out (#5)

- Sau khi `ThucHienCheckOut` → redirect tới `/Staff/PhieuThu/{id}`
- Layout giả lập hóa đơn giấy (font monospace, dashed lines)
- CSS `@media print` ẩn nav/footer khi in
- Hiển thị: brand, sân, mã đơn, chi tiết tiền, thu ngân, thời gian in

### 4.6 Demo Auto Rollover Service (background)

`DemoDataAutoRolloverService` chạy nền mỗi giờ:
- Nếu hôm nay **không có đơn nào** → tự copy đơn ngày gần nhất lên hôm nay
- Reset trạng thái về pattern dashboard (vài đơn DaXacNhan, vài HoanThanh, …)
- → Dashboard luôn có dữ liệu sống động khi demo cho thầy nhiều ngày

---

## 5. Thiết kế giao diện thống nhất

### 5.1 Stylesheet chung `wwwroot/css/staff.css`

Tất cả view Staff dùng chung:

**Pill button** (gradient + shadow + hover lift):
- `.pill-checkin` (xanh)
- `.pill-checkout` (tím)
- `.pill-pos` (cam)
- `.pill-call` (xanh sáng)
- `.pill-recheck` (vàng)
- `.pill-noshow` (xám)
- `.pill-warning` (đỏ)

**Staff card** (4 variants theo trạng thái):
- `.sc-quagio` (viền đỏ + nền gradient đỏ nhẹ)
- `.sc-dangdung` (viền tím)
- `.sc-sapden` (viền xanh)
- `.sc-hoanthanh` (mờ)

**KPI tile**, **Top nav**, **Animation pulseRed**, **POS grid**…

→ **Rule:** Mọi UI change phải áp đồng bộ cho tất cả 7 view Staff (đã lưu memory).

### 5.2 Layout dashboard

```
┌────────────────────────────────────────────────────────────┐
│  [Banner] CA HÔM NAY ĐÃ CHỐT (nếu chốt rồi)                │
├────────────────────────────────────────────────────────────┤
│  [📋 Ca trực]  [✅ Check-in]  [⚠️ Sự cố]  [💰 Chốt ca]   │
├────────────────────────────────────────────────────────────┤
│  [Quá giờ: 3] [Đang sử dụng: 1] [Sắp đến: 2] [Đã xong: 4] │
├────────────────────────────────────────────────────────────┤
│  🚨 KHÁCH TRỄ — CẦN XỬ LÝ NGAY (3)                         │
│   ┌──────────────────────────────────────┐                 │
│   │ Sân A · 06:00 ⏰ Trễ 8 tiếng 21 phút │                 │
│   │ Nguyễn V.A · 📞 0900... · BK-0001   │ [📞][🔄][❌]    │
│   └──────────────────────────────────────┘                 │
│                                                            │
│  🟣 ĐANG SỬ DỤNG (1)                                       │
│  🟢 SẮP ĐẾN (2)                                            │
│  ✓ ĐÃ XONG HÔM NAY (4)                                     │
└────────────────────────────────────────────────────────────┘
       [🎤 Mic FAB]  ←  Voice Assistant
```

---

## 6. An toàn & Resilience

### 6.1 Multi-tenant isolation

Mỗi action gọi `GetSanDuocGiaoAsync()` để lấy `sanIds` của Staff. Mọi query có `WHERE sanIds.Contains(...)`. Không thể truy cập dữ liệu sân khác qua URL manipulation.

### 6.2 State guard

Mỗi POST action kiểm tra trạng thái nguồn trước khi chuyển:
- `ThucHienCheckIn`: chỉ chấp nhận `DaXacNhan`
- `ThucHienCheckOut`: chỉ chấp nhận `DangSuDung`
- `XacNhanChotCa`: từ chối nếu không có nghiệp vụ mới

### 6.3 Audit ghi chép đầy đủ

Mọi action ghi vào `AuditLogs` (UserId, VaiTro, HanhDong, DoiTuongId, MoTa, IpAddress, ThoiGian) → Admin truy vết.

### 6.4 BackgroundService không kéo sập host

`HostOptions.BackgroundServiceExceptionBehavior = Ignore`. Nếu hosted service crash (SQL disconnect tạm), chỉ service đó dừng, web app vẫn phục vụ request.

---

## 7. Tổng kết deliverable

### 7.1 File mới được thêm cho Staff

| Loại | File |
|------|------|
| Controller | `Controllers/StaffController.cs` |
| Entity | `EFCore/ChotCa.cs` |
| Migration | `Migrations/20260518125548_AddChotCa.cs` |
| Views | `Views/Staff/Index.cshtml`, `CheckIn.cshtml`, `CheckOut.cshtml`, `POS.cshtml`, `SuCo.cshtml`, `ChotCa.cshtml`, `PhieuThu.cshtml` |
| Partial | `Views/Shared/_StaffVoice.cshtml` |
| CSS | `wwwroot/css/staff.css` |
| JS | `wwwroot/js/staff-voice.js` |
| Background Service | `End/DemoDataAutoRolloverService.cs` |
| Config | `appsettings.json` (thêm section `Gemini`) |

### 7.2 Đối chiếu spec PitchHubBCHC

| Yêu cầu spec | Trạng thái |
|--------------|-----------|
| 3.3 Dashboard ca trực | ✅ Index.cshtml |
| 3.3 Check-in tra cứu mã/SĐT | ✅ CheckIn.cshtml + grid đơn chờ |
| 3.3 POS mini | ✅ POS.cshtml grid 7 dịch vụ |
| 3.3 Check-out thu tiền | ✅ CheckOut.cshtml + PhieuThu.cshtml |
| 3.3 No-show / Sự cố | ✅ SuCo.cshtml |
| 3.3 Giới hạn quyền hạn | ✅ Filter [YeuCauDangNhap("Staff")] + multi-tenant filter |
| 3.3 *Đối soát cuối ca (đánh dấu chưa làm)* | ✅ **ĐÃ HOÀN THIỆN** — ChotCa.cshtml + entity ChotCa |
| 5.5 Audit Log | ✅ GhiLog() vào AuditLogs |
| 5.7 Quản lý "Đang sử dụng" | ✅ Section tím trên dashboard |
| 5.7 POS thêm sản phẩm | ✅ ThemDichVuPOS |
| 5.7 Báo cáo sự cố & No-show | ✅ GhiNhanSuCo |

### 7.3 Mở rộng vượt spec

- ✨ **Voice Command tiếng Việt + AI Gemini** — chưa có trong spec
- ✨ **Phiếu thu in được** — gợi ý nâng cao
- ✨ **Nhiều đợt chốt ca/ngày** + tính delta tự động
- ✨ **Phạt cọc No-show** vào doanh thu (đúng công thức mục 8.1)
- ✨ **Demo Auto Rollover** — dashboard luôn có data khi demo nhiều ngày
- ✨ **Click-to-call** số điện thoại khách
- ✨ **Cảnh báo đơn quá giờ** chủ động (proactive) thay vì phải vào trang sự cố

---

## 8. Hướng dẫn demo cho giảng viên

1. **Login Admin** (`admin@gmail.com` / `123456`) → vào `/Admin/AuditLog` để Admin sẽ kiểm tra log Staff sau demo
2. **Login Staff** (`staff@gmail.com` / `123456`) → mở `/Staff`
3. Tuần tự thao tác trên dashboard:
   - **Quá giờ:** chọn 1 đơn, click 📞 Gọi → hiện dialog gọi điện
   - Click 🔄 Re-check → đơn chuyển "Đang sử dụng"
   - Click 🛒 POS → thêm 2 chai nước, 1 áo → quay lại dashboard
   - Click ✓ Check-out → chuyển sang **trang Phiếu thu** → in
4. **Voice demo:**
   - Click mic FAB → thấy popup mẫu lệnh
   - Nói: *"Check-out đơn 5"* → modal xác nhận → "Có" → done
   - Nói câu tự nhiên: *"Khách số 3 muộn rồi, gọi giúp"* → AI Gemini hiểu
5. **Đối soát cuối ca:**
   - Vào `/Staff/ChotCa` → xem chi tiết tài chính (có dòng phạt cọc no-show)
   - Nhập tiền mặt bằng nút mệnh giá +100K +500K +1tr
   - Submit → đợt mới xuất hiện trong "Các đợt đã chốt hôm nay"
6. **Logout Staff → Login Admin** → vào `/Admin/AuditLog` → thấy mọi action của Staff được ghi đầy đủ

---

> 📌 *Tài liệu này mô tả phân hệ Staff đã hoàn thiện trong dự án đồ án môn học PitchHub. Liên hệ tác giả Đào Việt Toàn để biết thêm chi tiết kỹ thuật.*
