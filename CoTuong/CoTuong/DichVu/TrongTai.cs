using CoTuong.Data;
using CoTuong.Game;
using CoTuong.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace CoTuong.DichVu;

/// <summary>
/// Theo dõi các ván: xử thua khi hết giờ hoặc mất kết nối quá 60 giây, lưu và báo kết quả.
/// </summary>
public class TrongTai(
    KhoVanCo kho, IHubContext<VanCoHub> hub, TimeProvider dongHo,
    IServiceScopeFactory phamVi, ILogger<TrongTai> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken dung)
    {
        using var hen = new PeriodicTimer(TimeSpan.FromMilliseconds(500), dongHo);
        try
        {
            while (await hen.WaitForNextTickAsync(dung))
                await Quet();
        }
        catch (OperationCanceledException) { } // server đang tắt
    }

    public async Task Quet()
    {
        foreach (var phong in kho.TatCa())
        {
            try
            {
                phong.Van.KiemTraXuThua();
                await XuLyKetThuc(phong);
            }
            catch (Exception loi)
            {
                log.LogError(loi, "Lỗi khi kiểm tra phòng {Ma}", phong.Ma);
            }
        }
    }

    /// <summary>Nếu ván vừa kết thúc thì lưu kết quả và báo cho cả phòng. Gọi nhiều lần cũng được.</summary>
    public async Task XuLyKetThuc(Phong phong)
    {
        if (phong.Van.LayKetQua() is not { } ketQua) return;

        await hub.Clients.Group(phong.Ma).SendAsync("VanKetThuc", phong.Van.TrangThai());
        await Luu(phong.Ma, ketQua);
    }

    public async Task Luu(string maPhong, KetQuaCuoiVan ketQua)
    {
        using var scope = phamVi.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CoTuongDb>();
        db.KetQuaVan.Add(new KetQuaVan
        {
            MaVan = ketQua.MaVan, MaPhong = maPhong, TenDo = ketQua.TenDo, TenDen = ketQua.TenDen,
            PheThang = ketQua.PheThang, LyDo = ketQua.LyDo, SoNuoc = ketQua.SoNuoc,
            CacNuocDi = ketQua.CacNuocDi, KetThucLuc = dongHo.GetUtcNow().UtcDateTime
        });
        await db.SaveChangesAsync();
    }
}
