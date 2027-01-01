using System.Collections.Concurrent;
using CoTuong.Data;
using CoTuong.Game;
using CoTuong.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CoTuong.DichVu;

/// <summary>
/// Theo dõi các ván: xử thua khi hết giờ hoặc mất kết nối quá 60 giây, lưu và báo kết quả.
/// </summary>
public class TrongTai(
    KhoVanCo kho, KhoVanMay khoMay, IHubContext<VanCoHub> hub, TimeProvider dongHo,
    IServiceScopeFactory phamVi, ILogger<TrongTai> log) : BackgroundService
{
    private readonly SemaphoreSlim _ghi = new(1, 1);      // không để bản tự lưu ghi đè sau khi ván đã xong
    private readonly ConcurrentDictionary<Guid, int> _daLuu = new(); // mã ván -> số nước đã tự lưu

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
                await TuLuu(phong.Ma, phong.Van);
            }
            catch (Exception loi)
            {
                log.LogError(loi, "Lỗi khi kiểm tra phòng {Ma}", phong.Ma);
            }
        }
        foreach (var van in khoMay.TatCa())
        {
            try
            {
                van.Van.KiemTraXuThua();
                await XuLyKetThuc(van);
                await TuLuu(VanLuu.PhongMay, van.Van);
            }
            catch (Exception loi)
            {
                log.LogError(loi, "Lỗi khi kiểm tra ván với máy {Ma}", van.Ma);
            }
        }
    }

    /// <summary>Ván với máy không có realtime, chỉ cần lưu kết quả.</summary>
    public async Task XuLyKetThuc(VanMay van)
    {
        if (van.Van.LayTamDung() is { } tamDung) await LuuTamDung(VanLuu.PhongMay, tamDung);
        if (van.Van.LayKetQua() is { } ketQua) await Luu(VanLuu.PhongMay, ketQua);
    }

    /// <summary>Nếu ván vừa kết thúc thì lưu kết quả và báo cho cả phòng. Gọi nhiều lần cũng được.</summary>
    public async Task XuLyKetThuc(Phong phong)
    {
        if (phong.Van.LayTamDung() is { } tamDung)
        {
            await LuuTamDung(phong.Ma, tamDung);
            await hub.Clients.Group(phong.Ma).SendAsync("VanKetThuc", phong.Van.TrangThai());
        }
        if (phong.Van.LayKetQua() is not { } ketQua) return;

        await hub.Clients.Group(phong.Ma).SendAsync("VanKetThuc", phong.Van.TrangThai());
        await Luu(phong.Ma, ketQua);
    }

    public async Task Luu(string maPhong, KetQuaCuoiVan ketQua)
    {
        await Ghi(async db =>
        {
            await XoaBanDo(db, ketQua.MaVan);
            db.KetQuaVan.Add(new KetQuaVan
            {
                MaVan = ketQua.MaVan, MaPhong = maPhong, TenDo = ketQua.TenDo, TenDen = ketQua.TenDen,
                PheThang = ketQua.PheThang, LyDo = ketQua.LyDo, SoNuoc = ketQua.SoNuoc,
                CacNuocDi = ketQua.CacNuocDi, KetThucLuc = dongHo.GetUtcNow().UtcDateTime
            });
        });
    }

    private Task LuuTamDung(string maPhong, VanDo van) => Ghi(async db =>
    {
        await XoaBanDo(db, van.MaVan);
        db.VanTamDung.Add(new VanTamDung
        {
            MaVan = van.MaVan, MaPhong = maPhong, TenDo = van.TenDo, TenDen = van.TenDen, CacNuocDi = van.CacNuocDi,
            GioDoMs = van.GioDoMs, GioDenMs = van.GioDenMs, TamDungLuc = dongHo.GetUtcNow().UtcDateTime
        });
    });

    /// <summary>Tự lưu ván đang chơi khi có nước mới. Ván chơi tiếp được lưu ngay để bỏ dòng tạm dừng cũ.</summary>
    private async Task TuLuu(string maPhong, VanCo vanCo)
    {
        if (vanCo.ChupDeLuu() is not { SoNuoc: > 0 } moi) return;
        if (_daLuu.TryGetValue(moi.MaVan, out var cu) && cu == moi.SoNuoc) return;

        await Ghi(async db =>
        {
            if (vanCo.ChupDeLuu() is not { } van) return; // vừa kết thúc trong lúc chờ ghi
            await XoaBanDo(db, van.MaVan);
            db.VanDangChoi.Add(new VanDangChoi
            {
                MaVan = van.MaVan, MaPhong = maPhong, TenDo = van.TenDo, TenDen = van.TenDen,
                CacNuocDi = van.CacNuocDi, GioDoMs = van.GioDoMs, GioDenMs = van.GioDenMs
            });
            _daLuu[van.MaVan] = van.SoNuoc;
        });
    }

    /// <summary>Gọi lúc server bật: ván bị ngắt giữa chừng chuyển thành ván tạm dừng để chơi tiếp được.</summary>
    public Task KhoiPhucVanBiNgat() => Ghi(async db =>
    {
        foreach (var van in await db.VanDangChoi.ToListAsync())
        {
            await db.VanTamDung.Where(v => v.MaVan == van.MaVan).ExecuteDeleteAsync();
            db.VanTamDung.Add(new VanTamDung
            {
                MaVan = van.MaVan, MaPhong = van.MaPhong, TenDo = van.TenDo, TenDen = van.TenDen,
                CacNuocDi = van.CacNuocDi, GioDoMs = van.GioDoMs, GioDenMs = van.GioDenMs,
                TamDungLuc = dongHo.GetUtcNow().UtcDateTime
            });
            db.VanDangChoi.Remove(van);
        }
    });

    private async Task XoaBanDo(CoTuongDb db, Guid maVan)
    {
        _daLuu.TryRemove(maVan, out _);
        await db.VanDangChoi.Where(v => v.MaVan == maVan).ExecuteDeleteAsync();
        await db.VanTamDung.Where(v => v.MaVan == maVan).ExecuteDeleteAsync();
    }

    private async Task Ghi(Func<CoTuongDb, Task> lam)
    {
        await _ghi.WaitAsync();
        try
        {
            using var scope = phamVi.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CoTuongDb>();
            await lam(db);
            await db.SaveChangesAsync();
        }
        finally { _ghi.Release(); }
    }
}
