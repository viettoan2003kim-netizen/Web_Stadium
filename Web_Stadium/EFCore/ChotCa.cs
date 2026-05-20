using System;
using System.ComponentModel.DataAnnotations;

namespace Web_Stadium.EFCore;

// Đối soát cuối ca — Staff chốt số tiền mặt thực thu vs hệ thống
// Quyết toán cho 1 ngày làm việc; Owner/Admin có thể audit về sau.
public partial class ChotCa
{
    public int Id { get; set; }

    public int StaffId { get; set; }

    // Ngày của ca trực (ngày làm việc, không có phần giờ)
    public DateTime NgayCa { get; set; }

    // Tổng số đơn DangSuDung -> HoanThanh do Staff này check-out trong ca
    public int SoDonHoanThanh { get; set; }

    // Đơn bị No-show trong ca
    public int SoDonNoShow { get; set; }

    // Đơn báo hỏng hóc trong ca
    public int SoDonSuCo { get; set; }

    // Tổng tiền các đơn HoanThanh (slot + dịch vụ) + cọc bị phạt no-show
    // = DoanhThuSan + DoanhThuPhatCoc
    [DataType(DataType.Currency)]
    public decimal DoanhThuCa { get; set; }

    // Doanh thu từ cọc bị phạt khi khách No-show — đã thu online nên không cộng vào tiền mặt
    [DataType(DataType.Currency)]
    public decimal DoanhThuPhatCoc { get; set; }

    // Tổng tiền cọc khách đã trả trước (online) — không đếm vào tiền mặt
    [DataType(DataType.Currency)]
    public decimal TongCocDaThu { get; set; }

    // Tiền mặt hệ thống kỳ vọng Staff thu được = DoanhThuCa − TongCocDaThu
    [DataType(DataType.Currency)]
    public decimal TienMatHeThong { get; set; }

    // Số tiền mặt Staff khai báo thực tế thu được
    [DataType(DataType.Currency)]
    public decimal TienMatThucThu { get; set; }

    // Chênh lệch = TienMatThucThu − TienMatHeThong (âm = thiếu, dương = thừa)
    [DataType(DataType.Currency)]
    public decimal ChenhLech { get; set; }

    [MaxLength(500)]
    public string? GhiChu { get; set; }

    public DateTime ThoiGianChot { get; set; }

    public virtual User Staff { get; set; } = null!;
}
