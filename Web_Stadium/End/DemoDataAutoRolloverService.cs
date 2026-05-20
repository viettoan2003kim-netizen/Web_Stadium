using Microsoft.EntityFrameworkCore;
using Web_Stadium.EFCore;

namespace Web_Stadium.End;

// Demo-only: mỗi ngày kiểm tra, nếu không có đơn nào trong ngày hôm nay
// thì shift các đơn ngày gần nhất lên hôm nay + reset trạng thái theo pattern Staff dashboard.
// Mục đích: dashboard luôn có dữ liệu sống động khi demo, không cần seed lại thủ công.
public class DemoDataAutoRolloverService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DemoDataAutoRolloverService> _logger;
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);

    public DemoDataAutoRolloverService(
        IServiceScopeFactory scopeFactory,
        ILogger<DemoDataAutoRolloverService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("[DemoRollover] Auto-rollover service da khoi dong");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RolloverIfNeededAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[DemoRollover] Loi khi rollover");
            }

            await Task.Delay(CheckInterval, stoppingToken);
        }
    }

    private async Task RolloverIfNeededAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SanBongContext>();

        var today = DateTime.Today;
        bool hasToday = await db.DatSans.AnyAsync(d => d.NgayThiDau.Date == today, ct);
        if (hasToday)
        {
            _logger.LogDebug("[DemoRollover] Da co data hom nay, bo qua");
            return;
        }

        var maxDate = await db.DatSans
            .Select(d => (DateTime?)d.NgayThiDau)
            .MaxAsync(ct);

        if (maxDate == null)
        {
            _logger.LogDebug("[DemoRollover] DB chua co don nao, bo qua");
            return;
        }

        var sourceDate = maxDate.Value.Date;
        var donsCanRoll = await db.DatSans
            .Where(d => d.NgayThiDau.Date == sourceDate)
            .ToListAsync(ct);

        if (donsCanRoll.Count == 0) return;

        var staff = await db.Users.FirstOrDefaultAsync(u => u.VaiTro == "Staff", ct);
        int? staffId = staff?.Id;

        foreach (var d in donsCanRoll)
        {
            d.NgayThiDau = today;
            // Reset state demo: đa số DaXacNhan; vài đơn HoanThanh & DangSuDung
            // để dashboard có dữ liệu đa dạng
            switch (d.MaXacNhan)
            {
                case "BK-DEMO-001":
                case "BK-0001":
                    d.TrangThai = "DaXacNhan";
                    d.StaffCheckInId = null;
                    d.StaffCheckOutId = null;
                    d.LoaiSuCo = null;
                    d.GhiChuSuCo = null;
                    break;
                case "BK-0002":
                case "BK-0006":
                case "BK-0010":
                case "BK-0011":
                case "BK-0012":
                    d.TrangThai = "HoanThanh";
                    d.StaffCheckInId = staffId;
                    d.StaffCheckOutId = staffId;
                    break;
                case "BK-0003":
                    d.TrangThai = "DangSuDung";
                    d.StaffCheckInId = staffId;
                    d.StaffCheckOutId = null;
                    break;
                case "BK-0004":
                case "BK-0005":
                    d.TrangThai = "DaXacNhan";
                    d.StaffCheckInId = null;
                    d.StaffCheckOutId = null;
                    break;
            }
        }

        await db.SaveChangesAsync(ct);
        _logger.LogInformation("[DemoRollover] Da rollover {Count} don tu {From:dd/MM} sang {To:dd/MM}",
            donsCanRoll.Count, sourceDate, today);
    }
}
