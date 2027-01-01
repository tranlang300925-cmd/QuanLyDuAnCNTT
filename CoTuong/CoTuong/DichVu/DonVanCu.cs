using CoTuong.Data;
using Microsoft.EntityFrameworkCore;

namespace CoTuong.DichVu;

/// <summary>
/// Job xóa ván đã kết thúc quá 90 ngày cùng chat của ván đó. Chạy lúc server bật, sau đó mỗi ngày một lần
/// vào giờ DonVanCu:GioChay (mặc định 3 giờ sáng). Ván đang chơi và ván tạm dừng nằm ở bảng khác nên không bị đụng.
/// </summary>
public class DonVanCu(
    IServiceScopeFactory phamVi, TimeProvider dongHo, IConfiguration cauHinh, ILogger<DonVanCu> log)
    : BackgroundService
{
    public static readonly TimeSpan ThoiHan = TimeSpan.FromDays(90);
    private const int SoVanMoiNhom = 100; // xóa từng nhóm nhỏ để không khóa database lâu

    protected override async Task ExecuteAsync(CancellationToken dung)
    {
        try
        {
            while (true)
            {
                try
                {
                    await Quet(dung);
                }
                catch (Exception loi) when (loi is not OperationCanceledException)
                {
                    log.LogError(loi, "Dọn ván cũ bị lỗi, lần chạy sau sẽ làm tiếp");
                }
                await Task.Delay(ChoToiLanSau(), dongHo, dung);
            }
        }
        catch (OperationCanceledException) { } // server đang tắt
    }

    private TimeSpan ChoToiLanSau()
    {
        var bayGio = dongHo.GetLocalNow().DateTime;
        var lan = bayGio.Date.AddHours(Math.Clamp(cauHinh.GetValue("DonVanCu:GioChay", 3), 0, 23));
        return (lan > bayGio ? lan : lan.AddDays(1)) - bayGio;
    }

    /// <summary>Một lần quét. Trả về số ván đã xóa.</summary>
    public async Task<int> Quet(CancellationToken dung = default)
    {
        var bayGio = dongHo.GetUtcNow().UtcDateTime;
        var hanCuoi = bayGio - ThoiHan;
        var daXoa = 0;

        using var scope = phamVi.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CoTuongDb>();
        while (true)
        {
            var nhom = await db.KetQuaVan.Where(v => v.KetThucLuc < hanCuoi).OrderBy(v => v.Id)
                .Take(SoVanMoiNhom).Select(v => new { v.Id, v.MaVan }).ToListAsync(dung);
            if (nhom.Count == 0) break;

            var ids = nhom.Select(v => v.Id).ToList();
            var maVan = nhom.Select(v => v.MaVan).ToList();
            // Mỗi nhóm một giao dịch: chat và ván cùng mất, lỗi giữa chừng thì nhóm đó còn nguyên
            await using var giaoDich = await db.Database.BeginTransactionAsync(dung);
            await db.TinNhan.Where(t => maVan.Contains(t.MaVan)).ExecuteDeleteAsync(dung);
            daXoa += await db.KetQuaVan.Where(v => ids.Contains(v.Id)).ExecuteDeleteAsync(dung);
            await giaoDich.CommitAsync(dung);
        }

        log.LogInformation("Dọn ván cũ lúc {Luc:u}: đã xóa {So} ván kết thúc quá 90 ngày", bayGio, daXoa);
        return daXoa;
    }
}
