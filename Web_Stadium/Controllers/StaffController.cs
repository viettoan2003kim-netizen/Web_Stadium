
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text;
using System.Text.Json;
using Web_Stadium.EFCore;
using Web_Stadium.Filters;

namespace Web_Stadium.Controllers
{
    [YeuCauDangNhap("Staff")]
    public class StaffController : Controller
    {
        private readonly SanBongContext _context;
        private readonly IConfiguration _config;
        private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };

        public StaffController(SanBongContext context, IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        private int GetStaffId() => TokenHelper.LayUserId(Request, _config)!.Value;

        // Lấy danh sách SanBongId mà Staff này được phân công
        private async Task<List<int>> GetSanDuocGiaoAsync()
        {
            var staffId = GetStaffId();
            return await _context.StaffSanPhanCongs
                .Where(p => p.StaffId == staffId)
                .Select(p => p.SanBongId)
                .ToListAsync();
        }

        // Ghi nhật ký hành động Staff để Admin truy vết (spec 5.5)
        private async Task GhiLog(string hanhDong, string doiTuong, int doiTuongId, string moTa)
        {
            _context.AuditLogs.Add(new AuditLog
            {
                UserId = GetStaffId(),
                VaiTro = "Staff",
                HanhDong = hanhDong,
                DoiTuong = doiTuong,
                DoiTuongId = doiTuongId,
                MoTa = moTa,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            });
            await _context.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════
        // 1. DASHBOARD CA TRỰC — Lịch đặt sân hôm nay
        // ══════════════════════════════════════════════════════════
        public async Task<IActionResult> Index()
        {
            var sanIds = await GetSanDuocGiaoAsync();
            var now = DateTime.Now;

            // Đơn hôm nay của sân được phân công — sắp xếp theo giờ
            var donHomNay = await _context.DatSans
                .Include(d => d.User)
                .Include(d => d.KhungGio).ThenInclude(k => k.SanBong)
                .Include(d => d.DatSanDichVus).ThenInclude(dv => dv.DichVu)
                .Where(d => sanIds.Contains(d.KhungGio.SanBongId)
                         && d.NgayThiDau.Date == now.Date
                         && d.TrangThai != "DaHuy")
                .OrderBy(d => d.KhungGio.GioBatDau)
                .ToListAsync();

            // Đơn DangSuDung — đang diễn ra
            ViewBag.DangDien = donHomNay.Where(d => d.TrangThai == "DangSuDung").ToList();

            // Tách đơn DaXacNhan thành 2 nhóm: Quá giờ (đã trễ > 15p) và Sắp đến
            var nguong = now.AddMinutes(-15);
            DateTime GioBatDauDayDu(DatSan d) => d.NgayThiDau.Date.Add(d.KhungGio.GioBatDau.ToTimeSpan());
            var donDaXacNhan = donHomNay.Where(d => d.TrangThai == "DaXacNhan").ToList();
            ViewBag.QuaGio = donDaXacNhan
                .Where(d => GioBatDauDayDu(d) < nguong)
                .OrderBy(d => d.KhungGio.GioBatDau)
                .ToList();
            ViewBag.SapDen = donDaXacNhan
                .Where(d => GioBatDauDayDu(d) >= nguong)
                .OrderBy(d => d.KhungGio.GioBatDau)
                .ToList();

            // Đơn HoanThanh — đã xong hôm nay
            ViewBag.HoanThanh = donHomNay.Where(d => d.TrangThai == "HoanThanh").ToList();

            // Sân được phân công
            ViewBag.DanhSachSan = await _context.SanBongs
                .Where(s => sanIds.Contains(s.Id))
                .ToListAsync();

            // Lần chốt ca gần nhất hôm nay — để hiển thị banner thông báo
            var staffId = GetStaffId();
            ViewBag.ChotCaHomNay = await _context.ChotCas
                .Where(c => c.StaffId == staffId && c.NgayCa == now.Date)
                .OrderByDescending(c => c.ThoiGianChot)
                .FirstOrDefaultAsync();

            ViewBag.SanIds = sanIds;
            ViewBag.Now = now;

            return View(donHomNay);
        }

        // ══════════════════════════════════════════════════════════
        // 2. CHECK-IN — Tra cứu + chuyển DaXacNhan → DangSuDung
        // ══════════════════════════════════════════════════════════
        public async Task<IActionResult> CheckIn(string? tuKhoa)
        {
            var sanIds = await GetSanDuocGiaoAsync();
            var homNay = DateTime.Now.Date;
            ViewBag.TuKhoa = tuKhoa;
            ViewBag.KetQua = null;

            // Danh sách đơn DaXacNhan hôm nay — Staff bấm 1 phát check-in
            ViewBag.DonChoCheckIn = await _context.DatSans
                .Include(d => d.User)
                .Include(d => d.KhungGio).ThenInclude(k => k.SanBong)
                .Where(d => sanIds.Contains(d.KhungGio.SanBongId)
                         && d.NgayThiDau.Date == homNay
                         && d.TrangThai == "DaXacNhan")
                .OrderBy(d => d.KhungGio.GioBatDau)
                .ToListAsync();

            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                // Tìm theo MaXacNhan hoặc SoDienThoai của User
                var don = await _context.DatSans
                    .Include(d => d.User)
                    .Include(d => d.KhungGio).ThenInclude(k => k.SanBong)
                    .Include(d => d.DatSanDichVus).ThenInclude(dv => dv.DichVu)
                    .Where(d => sanIds.Contains(d.KhungGio.SanBongId)
                             && (d.MaXacNhan == tuKhoa.Trim()
                              || d.User.SoDienThoai == tuKhoa.Trim()))
                    .OrderByDescending(d => d.NgayThiDau)
                    .FirstOrDefaultAsync();

                ViewBag.KetQua = don;
                if (don == null)
                    ViewBag.ThongBao = "Không tìm thấy đơn với mã/SĐT này tại sân của bạn.";
            }

            return View();
        }

        // POST: Thực hiện check-in
        [HttpPost]
        public async Task<IActionResult> ThucHienCheckIn(int datSanId)
        {
            var sanIds = await GetSanDuocGiaoAsync();
            var don = await _context.DatSans
                .Include(d => d.KhungGio)
                .FirstOrDefaultAsync(d => d.Id == datSanId
                                       && sanIds.Contains(d.KhungGio.SanBongId));

            if (don == null) return NotFound();

            if (don.TrangThai != "DaXacNhan")
            {
                TempData["Error"] = $"Đơn #{datSanId} đang ở trạng thái \"{don.TrangThai}\", không thể check-in.";
                return RedirectToAction("CheckIn");
            }

            don.TrangThai = "DangSuDung";
            don.StaffCheckInId = GetStaffId();
            await _context.SaveChangesAsync();

            await GhiLog("CheckIn", "DatSan", don.Id,
                $"Check-in đơn {don.MaXacNhan} (sân {don.KhungGio?.SanBongId})");

            TempData["Success"] = $"Check-in thành công! Đơn #{don.MaXacNhan}";
            return RedirectToAction("Index");
        }

        // ══════════════════════════════════════════════════════════
        // 3. POS MINI — Thêm dịch vụ vào đơn đang DangSuDung
        // ══════════════════════════════════════════════════════════
        public async Task<IActionResult> POS(int id)
        {
            var sanIds = await GetSanDuocGiaoAsync();
            var don = await _context.DatSans
                .Include(d => d.User)
                .Include(d => d.KhungGio).ThenInclude(k => k.SanBong)
                .Include(d => d.DatSanDichVus).ThenInclude(dv => dv.DichVu)
                .FirstOrDefaultAsync(d => d.Id == id
                                       && sanIds.Contains(d.KhungGio.SanBongId));

            if (don == null) return NotFound();

            // Danh sách dịch vụ của sân đó còn tồn kho
            ViewBag.DanhSachDichVu = await _context.DichVus
                .Where(dv => dv.SanBongId == don.KhungGio.SanBongId
                          && dv.IsActive && dv.TonKho > 0)
                .ToListAsync();

            return View(don);
        }

        // POST: Thêm dịch vụ vào đơn + trừ tồn kho
        [HttpPost]
        public async Task<IActionResult> ThemDichVuPOS(int datSanId, int dichVuId, int soLuong)
        {
            var sanIds = await GetSanDuocGiaoAsync();
            var don = await _context.DatSans
                .Include(d => d.KhungGio)
                .FirstOrDefaultAsync(d => d.Id == datSanId
                                       && sanIds.Contains(d.KhungGio.SanBongId));
            var dv = await _context.DichVus.FindAsync(dichVuId);

            if (don == null || dv == null) return NotFound();

            if (don.TrangThai != "DangSuDung")
            {
                TempData["Error"] = "Chỉ thêm dịch vụ khi đơn đang ở trạng thái Đang sử dụng!";
                return RedirectToAction("POS", new { id = datSanId });
            }
            if (dv.TonKho < soLuong)
            {
                TempData["Error"] = $"Tồn kho \"{dv.TenDichVu}\" không đủ! Còn {dv.TonKho} đơn vị.";
                return RedirectToAction("POS", new { id = datSanId });
            }

            // Kiểm tra dịch vụ đã có trong đơn chưa — nếu có thì cộng thêm
            var daCoTrongDon = await _context.DatSanDichVus
                .FirstOrDefaultAsync(x => x.DatSanId == datSanId && x.DichVuId == dichVuId);

            if (daCoTrongDon != null)
                daCoTrongDon.SoLuong += soLuong;
            else
                _context.DatSanDichVus.Add(new DatSanDichVu
                {
                    DatSanId = datSanId,
                    DichVuId = dichVuId,
                    SoLuong = soLuong
                });

            // Trừ tồn kho
            dv.TonKho -= soLuong;

            // Cộng vào TongTien của đơn
            don.TongTien += dv.Gia * soLuong;

            await _context.SaveChangesAsync();

            await GhiLog("ThemDichVuPOS", "DatSan", datSanId,
                $"+{soLuong} {dv.TenDichVu} ({dv.Gia * soLuong:N0}đ)");

            TempData["Success"] = $"Đã thêm {soLuong}x \"{dv.TenDichVu}\" vào đơn!";
            return RedirectToAction("POS", new { id = datSanId });
        }

        // ══════════════════════════════════════════════════════════
        // 4. CHECK-OUT — Thu tiền + chuyển DangSuDung → HoanThanh
        // ══════════════════════════════════════════════════════════
        public async Task<IActionResult> CheckOut(int id)
        {
            var sanIds = await GetSanDuocGiaoAsync();
            var don = await _context.DatSans
                .Include(d => d.User)
                .Include(d => d.KhungGio).ThenInclude(k => k.SanBong)
                .Include(d => d.DatSanDichVus).ThenInclude(dv => dv.DichVu)
                .FirstOrDefaultAsync(d => d.Id == id
                                       && sanIds.Contains(d.KhungGio.SanBongId));

            if (don == null) return NotFound();

            // Tính tiền còn lại cần thu
            var tongTienDichVu = don.DatSanDichVus.Sum(x => x.DichVu.Gia * x.SoLuong);
            var tongTatCa = don.KhungGio.Gia + tongTienDichVu;
            ViewBag.TongTienDichVu = tongTienDichVu;
            ViewBag.TongTatCa = tongTatCa;
            ViewBag.ConLai = tongTatCa - don.TienCoc;

            return View(don);
        }

        // POST: Thực hiện check-out
        [HttpPost]
        public async Task<IActionResult> ThucHienCheckOut(int datSanId)
        {
            var sanIds = await GetSanDuocGiaoAsync();
            var don = await _context.DatSans
                .Include(d => d.KhungGio).ThenInclude(k => k.SanBong)
                .Include(d => d.DatSanDichVus).ThenInclude(dv => dv.DichVu)
                .FirstOrDefaultAsync(d => d.Id == datSanId
                                       && sanIds.Contains(d.KhungGio.SanBongId));

            if (don == null) return NotFound();

            if (don.TrangThai != "DangSuDung")
            {
                TempData["Error"] = $"Đơn #{datSanId} không ở trạng thái Đang sử dụng!";
                return RedirectToAction("Index");
            }

            var tongTienDichVu = don.DatSanDichVus.Sum(x => x.DichVu.Gia * x.SoLuong);
            var tongTatCa = don.KhungGio.Gia + tongTienDichVu;

            don.TrangThai = "HoanThanh";
            don.TongTien = tongTatCa;
            don.StaffCheckOutId = GetStaffId();

            // Giải phóng slot
            var kg = don.KhungGio;
            kg.TrangThai = "Trong";

            await _context.SaveChangesAsync();

            await GhiLog("CheckOut", "DatSan", don.Id,
                $"Check-out đơn {don.MaXacNhan} — tổng {tongTatCa:N0}đ, thu thêm {(tongTatCa - don.TienCoc):N0}đ");

            TempData["Success"] = $"Check-out thành công! Thu {(tongTatCa - don.TienCoc):N0}đ. Tổng đơn: {tongTatCa:N0}đ.";
            return RedirectToAction("PhieuThu", new { id = don.Id });
        }

        // GET /Staff/PhieuThu/{id} — phiếu thu in được
        public async Task<IActionResult> PhieuThu(int id)
        {
            var sanIds = await GetSanDuocGiaoAsync();
            var don = await _context.DatSans
                .Include(d => d.User)
                .Include(d => d.KhungGio).ThenInclude(k => k.SanBong)
                .Include(d => d.DatSanDichVus).ThenInclude(dv => dv.DichVu)
                .Include(d => d.StaffCheckOut)
                .FirstOrDefaultAsync(d => d.Id == id
                                       && sanIds.Contains(d.KhungGio.SanBongId));

            if (don == null) return NotFound();
            return View(don);
        }

        // ══════════════════════════════════════════════════════════
        // 5. BÁO CÁO SỰ CỐ — No-show / Hỏng hóc
        // ══════════════════════════════════════════════════════════
        public async Task<IActionResult> SuCo()
        {
            var sanIds = await GetSanDuocGiaoAsync();
            // Danh sách đơn có thể báo sự cố (DaXacNhan hoặc DangSuDung)
            ViewBag.DonCoThe = await _context.DatSans
                .Include(d => d.User)
                .Include(d => d.KhungGio).ThenInclude(k => k.SanBong)
                .Where(d => sanIds.Contains(d.KhungGio.SanBongId)
                         && (d.TrangThai == "DaXacNhan" || d.TrangThai == "DangSuDung")
                         && d.LoaiSuCo == null)
                .OrderByDescending(d => d.NgayThiDau)
                .Take(20).ToListAsync();

            // Lịch sử sự cố gần đây của sân mình
            ViewBag.LichSuSuCo = await _context.DatSans
                .Include(d => d.User)
                .Include(d => d.KhungGio).ThenInclude(k => k.SanBong)
                .Where(d => sanIds.Contains(d.KhungGio.SanBongId)
                         && d.LoaiSuCo != null)
                .OrderByDescending(d => d.ThoiGianTao)
                .Take(10).ToListAsync();

            return View();
        }

        // POST: Ghi nhận sự cố
        [HttpPost]
        public async Task<IActionResult> GhiNhanSuCo(int datSanId, string loaiSuCo, string ghiChu)
        {
            var sanIds = await GetSanDuocGiaoAsync();
            var don = await _context.DatSans
                .Include(d => d.KhungGio)
                .FirstOrDefaultAsync(d => d.Id == datSanId
                                       && sanIds.Contains(d.KhungGio.SanBongId));

            if (don == null) return NotFound();

            don.LoaiSuCo = loaiSuCo;  // "NoShow" | "HongHoc"
            don.GhiChuSuCo = ghiChu;

            // No-show: khách không đến → chuyển về DaHuy để Owner xem xét
            if (loaiSuCo == "NoShow" && don.TrangThai == "DaXacNhan")
                don.TrangThai = "DaHuy";

            await _context.SaveChangesAsync();

            await GhiLog("BaoSuCo", "DatSan", don.Id,
                $"Loại {loaiSuCo} cho đơn {don.MaXacNhan}: {ghiChu}");

            TempData["Success"] = $"Đã ghi nhận sự cố \"{loaiSuCo}\" cho đơn #{don.MaXacNhan}. Owner sẽ được thông báo.";
            return RedirectToAction("SuCo");
        }

        // ══════════════════════════════════════════════════════════
        // 6. ĐỐI SOÁT CUỐI CA — End-of-shift Reconciliation (spec 5.7)
        // ══════════════════════════════════════════════════════════
        // Tính tổng kết ca PENDING (ca đang dở, chưa chốt):
        //   = Tổng đơn HoanThanh hôm nay - Đã trừ những gì đã chốt ở các đợt trước trong ngày.
        // Cho phép Staff chốt nhiều ca trong cùng 1 ngày (ca sáng / ca chiều / ca tối).
        private async Task<ChotCa> TinhTongKetCaAsync(int staffId, DateTime ngayCa)
        {
            var sanIds = await _context.StaffSanPhanCongs
                .Where(p => p.StaffId == staffId)
                .Select(p => p.SanBongId)
                .ToListAsync();

            // 1) Đơn HoanThanh — sinh doanh thu sân + dịch vụ
            var donHoanThanh = await _context.DatSans
                .Include(d => d.KhungGio)
                .Where(d => sanIds.Contains(d.KhungGio.SanBongId)
                         && d.NgayThiDau.Date == ngayCa.Date
                         && d.TrangThai == "HoanThanh"
                         && d.StaffCheckOutId == staffId)
                .ToListAsync();

            // 2) Đơn No-show — cọc đã thu online bị giữ làm phạt → cộng vào doanh thu ca
            var donNoShow = await _context.DatSans
                .Include(d => d.KhungGio)
                .Where(d => sanIds.Contains(d.KhungGio.SanBongId)
                         && d.NgayThiDau.Date == ngayCa.Date
                         && d.LoaiSuCo == "NoShow")
                .ToListAsync();

            // 3) Đơn hỏng hóc — chỉ đếm, không sinh doanh thu
            var donHongHoc = await _context.DatSans
                .Include(d => d.KhungGio)
                .Where(d => sanIds.Contains(d.KhungGio.SanBongId)
                         && d.NgayThiDau.Date == ngayCa.Date
                         && d.LoaiSuCo == "HongHoc")
                .ToListAsync();

            // Các đợt đã chốt trước trong ngày — trừ để lấy DELTA cho ca hiện tại
            var daChotTruoc = await _context.ChotCas
                .Where(c => c.StaffId == staffId && c.NgayCa == ngayCa.Date)
                .ToListAsync();

            // Doanh thu từ HoanThanh
            var doanhThuSan = donHoanThanh.Sum(d => d.TongTien);
            var tongCocSan  = donHoanThanh.Sum(d => d.TienCoc);
            // Doanh thu từ cọc phạt No-show (cọc đã thu online → cộng cả 2 vế để tiền mặt không thay đổi)
            var doanhThuPhatCocAll = donNoShow.Sum(d => d.TienCoc);

            var doanhThuAll = doanhThuSan + doanhThuPhatCocAll;
            var tongCocAll  = tongCocSan  + doanhThuPhatCocAll;

            // DELTA so với các đợt đã chốt trước
            var doanhThu      = doanhThuAll      - daChotTruoc.Sum(c => c.DoanhThuCa);
            var doanhThuPC    = doanhThuPhatCocAll - daChotTruoc.Sum(c => c.DoanhThuPhatCoc);
            var tongCoc       = tongCocAll       - daChotTruoc.Sum(c => c.TongCocDaThu);
            var soHoanThanh   = donHoanThanh.Count - daChotTruoc.Sum(c => c.SoDonHoanThanh);
            var soNoShow      = donNoShow.Count    - daChotTruoc.Sum(c => c.SoDonNoShow);
            var soSuCo        = donHongHoc.Count   - daChotTruoc.Sum(c => c.SoDonSuCo);

            return new ChotCa
            {
                StaffId = staffId,
                NgayCa = ngayCa.Date,
                SoDonHoanThanh = Math.Max(0, soHoanThanh),
                SoDonNoShow = Math.Max(0, soNoShow),
                SoDonSuCo = Math.Max(0, soSuCo),
                DoanhThuCa = Math.Max(0m, doanhThu),
                DoanhThuPhatCoc = Math.Max(0m, doanhThuPC),
                TongCocDaThu = Math.Max(0m, tongCoc),
                // Tiền mặt = doanh thu − cọc online. Cọc no-show cộng cả 2 vế → không ảnh hưởng.
                TienMatHeThong = Math.Max(0m, doanhThu - tongCoc)
            };
        }

        // GET /Staff/ChotCa — hiển thị tổng kết ca đang chờ + danh sách ca đã chốt hôm nay
        public async Task<IActionResult> ChotCa()
        {
            var staffId = GetStaffId();
            var homNay = DateTime.Now.Date;

            // Các đợt đã chốt hôm nay (sắp xếp theo thời gian chốt)
            ViewBag.DaChotHomNay = await _context.ChotCas
                .Where(c => c.StaffId == staffId && c.NgayCa == homNay)
                .OrderBy(c => c.ThoiGianChot)
                .ToListAsync();

            // Tổng kết của ca đang chờ chốt (delta sau các đợt trước)
            ViewBag.TongKet = await TinhTongKetCaAsync(staffId, homNay);

            // Lịch sử 10 ca gần nhất (mọi ngày)
            ViewBag.LichSu = await _context.ChotCas
                .Where(c => c.StaffId == staffId)
                .OrderByDescending(c => c.ThoiGianChot)
                .Take(10)
                .ToListAsync();

            return View();
        }

        // POST /Staff/XacNhanChotCa — Staff submit số tiền mặt thực thu
        // Cho phép chốt nhiều đợt trong ngày. Mỗi đợt là delta từ lần chốt trước.
        [HttpPost]
        public async Task<IActionResult> XacNhanChotCa(decimal tienMatThucThu, string? ghiChu)
        {
            var staffId = GetStaffId();
            var homNay = DateTime.Now.Date;

            if (tienMatThucThu < 0)
            {
                TempData["Error"] = "Số tiền mặt không thể âm.";
                return RedirectToAction("ChotCa");
            }

            var tongKet = await TinhTongKetCaAsync(staffId, homNay);

            if (tongKet.SoDonHoanThanh == 0 && tongKet.DoanhThuCa == 0
                && tongKet.SoDonNoShow == 0 && tongKet.SoDonSuCo == 0)
            {
                TempData["Error"] = "Không có nghiệp vụ mới kể từ lần chốt gần nhất — chưa thể chốt ca tiếp theo.";
                return RedirectToAction("ChotCa");
            }

            tongKet.TienMatThucThu = tienMatThucThu;
            tongKet.ChenhLech = tienMatThucThu - tongKet.TienMatHeThong;
            tongKet.GhiChu = ghiChu;
            tongKet.ThoiGianChot = DateTime.Now;

            _context.ChotCas.Add(tongKet);
            await _context.SaveChangesAsync();

            await GhiLog("ChotCa", "ChotCa", tongKet.Id,
                $"Chốt ca {homNay:dd/MM/yyyy} {tongKet.ThoiGianChot:HH:mm} — DT {tongKet.DoanhThuCa:N0}đ, " +
                $"TM thu {tienMatThucThu:N0}đ, Chênh {tongKet.ChenhLech:N0}đ");

            TempData["Success"] = $"Đã chốt ca thành công lúc {tongKet.ThoiGianChot:HH:mm}! Chênh lệch: {tongKet.ChenhLech:N0}đ.";
            return RedirectToAction("ChotCa");
        }

        // ══════════════════════════════════════════════════════════
        // 7. VOICE PARSE — AI fallback (Google Gemini)
        // ══════════════════════════════════════════════════════════
        // Khi parser regex client không hiểu lệnh tiếng Việt tự nhiên,
        // JS gọi endpoint này → proxy đến Gemini Free API → trả JSON intent.
        public class VoiceParseRequest { public string? Text { get; set; } }

        [HttpPost]
        [Consumes("application/json")]
        public async Task<IActionResult> VoiceParse([FromBody] VoiceParseRequest req)
        {
            if (string.IsNullOrWhiteSpace(req?.Text))
                return Json(new { action = (string?)null });

            var apiKey = _config["Gemini:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return Json(new { action = (string?)null, error = "Chưa cấu hình Gemini:ApiKey" });

            // Prompt yêu cầu Gemini parse intent
            var prompt = "Bạn là parser câu lệnh tiếng Việt cho nhân viên sân bóng. " +
                "Phân tích câu sau, trả về duy nhất 1 JSON object (không markdown, không giải thích) gồm fields:\n" +
                "- action: \"checkin\" | \"checkout\" | \"noshow\" | \"recheck\" | \"pos\" | \"call\" | \"navigate\" | \"confirm\" | \"cancel\" | \"stop\" | \"help\" | null\n" +
                "- stt: số nguyên (1-99) hoặc null — số thứ tự đơn trên dashboard\n" +
                "- target: \"/Staff\" | \"/Staff/CheckIn\" | \"/Staff/SuCo\" | \"/Staff/ChotCa\" | null — chỉ dùng khi action=\"navigate\"\n\n" +
                "Định nghĩa:\n" +
                "- checkin: đón khách, nhận khách, xác nhận khách đến\n" +
                "- checkout: thu tiền, kết thúc, ra sân, tính tiền\n" +
                "- noshow: khách vắng, không đến, bùng\n" +
                "- recheck: khách đến muộn vẫn nhận\n" +
                "- pos: thêm dịch vụ, bán hàng tại quầy\n" +
                "- call: gọi điện cho khách\n" +
                "- navigate: chuyển trang\n" +
                "- confirm/cancel: trả lời modal\n" +
                "- stop: tắt mic\n" +
                "- help: xem hướng dẫn\n\n" +
                $"Câu lệnh: \"{req.Text}\"\n" +
                "JSON:";

            // Gọi Gemini REST API
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-1.5-flash:generateContent?key={apiKey}";
            var body = new
            {
                contents = new[] { new { parts = new[] { new { text = prompt } } } },
                generationConfig = new { temperature = 0.1, responseMimeType = "application/json" }
            };

            try
            {
                var resp = await _http.PostAsync(url, new StringContent(
                    JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"));
                if (!resp.IsSuccessStatusCode)
                    return Json(new { action = (string?)null, error = "Gemini lỗi " + (int)resp.StatusCode });

                var raw = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(raw);
                // Đường dẫn: candidates[0].content.parts[0].text
                var text = doc.RootElement
                    .GetProperty("candidates")[0]
                    .GetProperty("content")
                    .GetProperty("parts")[0]
                    .GetProperty("text").GetString() ?? "";

                // Gỡ markdown nếu có
                text = text.Trim().TrimStart('`').TrimEnd('`');
                if (text.StartsWith("json")) text = text[4..].Trim();

                using var inner = JsonDocument.Parse(text);
                var root = inner.RootElement;
                string? action = root.TryGetProperty("action", out var a) && a.ValueKind == JsonValueKind.String ? a.GetString() : null;
                int? stt = root.TryGetProperty("stt", out var s) && s.ValueKind == JsonValueKind.Number ? s.GetInt32() : null;
                string? target = root.TryGetProperty("target", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;

                return Json(new { action, stt, target });
            }
            catch (Exception ex)
            {
                return Json(new { action = (string?)null, error = ex.Message });
            }
        }

        // ══════════════════════════════════════════════════════════
        // AJAX: Lấy trạng thái slot realtime (dùng cho dashboard)
        // ══════════════════════════════════════════════════════════
        [HttpGet]
        public async Task<IActionResult> GetTrangThaiSlots()
        {
            var sanIds = await GetSanDuocGiaoAsync();
            var slots = await _context.KhungGios
                .Include(k => k.SanBong)
                .Where(k => sanIds.Contains(k.SanBongId))
                .Select(k => new
                {
                    id = k.Id,
                    sanTen = k.SanBong.TenSan,
                    bat = k.GioBatDau.ToString(@"HH\:mm"),
                    ket = k.GioKetThuc.ToString(@"HH\:mm"),
                    trangThai = k.TrangThai
                }).ToListAsync();
            return Json(slots);
        }
    }
}