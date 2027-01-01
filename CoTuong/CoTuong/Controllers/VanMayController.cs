using System.Security.Claims;
using CoTuong.Data;
using CoTuong.DichVu;
using CoTuong.Game;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoTuong.Controllers;

public record YeuCauTaoVanMay(string? DoKho, string? Phe, int ThoiGianPhut = 10);
public record YeuCauDiVoiMay(int TuHang, int TuCot, int DenHang, int DenCot);
/// <summary>TruocKhiMayDi chỉ có lúc tạo ván mà máy đi trước, để giao diện diễn lại nước đó.</summary>
public record VanMayTraVe(
    string MaVan, string DoKho, string PheCuaBan, TrangThaiVan TrangThai, TrangThaiVan? TruocKhiMayDi = null);
public record KetQuaDiVoiMay(NuocDaDi NuocCuaBan, NuocDaDi? NuocCuaMay, TrangThaiVan TrangThai);

/// <summary>Người chơi với máy. Chỉ người tạo ván mới xem và đi được.</summary>
[Authorize]
[ApiController]
[Route("api/van-may")]
public class VanMayController(
    KhoVanMay kho, TrongTai trongTai, TimeProvider dongHo, IConfiguration cauHinh, CoTuongDb db)
    : ControllerBase
{
    private static readonly Dictionary<string, DoKho> CacDoKho = new(StringComparer.OrdinalIgnoreCase)
    {
        ["de"] = DoKho.De, ["trungbinh"] = DoKho.TrungBinh, ["kho"] = DoKho.Kho
    };

    private int TaiKhoanId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private DateTime BayGio => dongHo.GetUtcNow().UtcDateTime;

    /// <summary>ThoiGianPhut = 0 là không giới hạn. Chọn bên Đen thì máy đi trước luôn.</summary>
    [HttpPost]
    public async Task<IActionResult> Tao(YeuCauTaoVanMay yeuCau)
    {
        if (!CacDoKho.TryGetValue(yeuCau.DoKho ?? "", out var doKho))
            return Loi("Độ khó là de, trungbinh hoặc kho");
        Phe? chon = yeuCau.Phe?.ToLowerInvariant() switch
        {
            "do" => Phe.Do,
            "den" => Phe.Den,
            "ngaunhien" => Random.Shared.Next(2) == 0 ? Phe.Do : Phe.Den,
            _ => null
        };
        if (chon is not { } pheNguoi)
            return Loi("Bên cầm quân là do, den hoặc ngaunhien");
        if (yeuCau.ThoiGianPhut is not (0 or 2 or 5 or 10 or 15))
            return Loi("Thời gian mỗi bên là 2, 5, 10, 15 phút hoặc 0 (không giới hạn)");

        var van = new VanCo(dongHo, yeuCau.ThoiGianPhut == 0 ? null : TimeSpan.FromMinutes(yeuCau.ThoiGianPhut));
        var nguoi = van.ThamGia(User.Identity!.Name!, pheNguoi)!.Value;
        var may = van.ThamGia(TenMay(doKho))!.Value;

        var vanMay = new VanMay
        {
            Ma = Guid.NewGuid().ToString("N")[..12], TaiKhoanId = TaiKhoanId, DoKho = doKho, Van = van,
            MaNguoi = nguoi.Ma, MaMay = may.Ma, PheNguoi = pheNguoi, HoatDongCuoi = BayGio
        };
        kho.Them(vanMay);
        var truoc = van.TrangThai();
        return await MayDi(vanMay) is null ? Ok(TraVe(vanMay)) : Ok(TraVe(vanMay) with { TruocKhiMayDi = truoc });
    }

    /// <summary>Máy luôn đồng ý tạm dừng.</summary>
    [HttpPost("{ma}/tam-dung")]
    public async Task<IActionResult> TamDung(string ma)
    {
        if (CuaToi(ma) is not { } van) return KhongThay();
        if (van.Van.XinTamDung(van.MaNguoi) is { } loi) return Loi(loi);
        van.Van.TraLoiTamDung(van.MaMay, true);
        await trongTai.XuLyKetThuc(van);
        return Ok(TraVe(van));
    }

    /// <summary>Chơi tiếp ván với máy đã tạm dừng.</summary>
    [HttpPost("tiep-tuc/{maVan:guid}")]
    public async Task<IActionResult> TiepTuc(Guid maVan)
    {
        var ten = User.Identity!.Name!;
        var luu = await db.VanTamDung.AsNoTracking()
            .FirstOrDefaultAsync(v => v.MaVan == maVan && v.MaPhong == VanLuu.PhongMay);
        var pheNguoi = luu?.TenDo == ten ? Phe.Do : Phe.Den;
        var tenMay = pheNguoi == Phe.Do ? luu?.TenDen : luu?.TenDo;
        DoKho[] cacMuc = [DoKho.De, DoKho.TrungBinh, DoKho.Kho];
        if (luu is null || (luu.TenDo != ten && luu.TenDen != ten) || !cacMuc.Any(m => TenMay(m) == tenMay))
            return KhongThay();

        var dangMo = kho.TatCa().FirstOrDefault(v => v.Van.MaVan == maVan && !v.Van.DaXong);
        if (dangMo is not null) return dangMo.TaiKhoanId == TaiKhoanId ? Ok(TraVe(dangMo)) : KhongThay();

        var van = new VanCo(dongHo, TimeSpan.FromMinutes(2));
        van.KhoiPhuc(new(luu.MaVan, luu.TenDo, luu.TenDen, luu.CacNuocDi, 0, luu.GioDoMs, luu.GioDenMs));
        var nguoi = van.ThamGia(ten)!.Value;
        var may = van.ThamGia(tenMay!)!.Value;
        var vanMay = new VanMay
        {
            Ma = Guid.NewGuid().ToString("N")[..12], TaiKhoanId = TaiKhoanId,
            DoKho = cacMuc.First(m => TenMay(m) == tenMay), Van = van,
            MaNguoi = nguoi.Ma, MaMay = may.Ma, PheNguoi = pheNguoi, HoatDongCuoi = BayGio
        };
        kho.Them(vanMay);
        await MayDi(vanMay); // lỡ bị ngắt đúng lúc tới lượt máy
        return Ok(TraVe(vanMay));
    }

    private static string TenMay(DoKho doKho) =>
        doKho switch { DoKho.De => "Máy (Dễ)", DoKho.TrungBinh => "Máy (Trung bình)", _ => "Máy (Khó)" };

    [HttpGet("{ma}")]
    public IActionResult Xem(string ma) => CuaToi(ma) is { } van ? Ok(TraVe(van)) : KhongThay();

    /// <summary>Các ô mà quân ở (hang, cot) của bạn đi được.</summary>
    [HttpGet("{ma}/nuoc-hop-le")]
    public IActionResult NuocHopLe(string ma, int hang, int cot)
    {
        if (CuaToi(ma) is not { } van) return KhongThay();

        var (ban, luot, ketThuc) = van.Van.ChupBanCo();
        if (ketThuc || luot != van.PheNguoi) return Ok(Array.Empty<ViTri>());
        return Ok(MayTinh.CacNuoc(ban, van.PheNguoi).Where(n => n.Tu == new ViTri(hang, cot)).Select(n => n.Den));
    }

    /// <summary>Gửi nước của bạn, nhận lại nước của máy.</summary>
    [HttpPost("{ma}/nuoc-di")]
    public async Task<IActionResult> Di(string ma, YeuCauDiVoiMay yeuCau)
    {
        if (CuaToi(ma) is not { } van) return KhongThay();

        var (nuoc, loi) = van.Van.Di(van.MaNguoi, new NuocDi(
            new ViTri(yeuCau.TuHang, yeuCau.TuCot), new ViTri(yeuCau.DenHang, yeuCau.DenCot)));
        van.HoatDongCuoi = BayGio;
        if (nuoc is null)
        {
            await trongTai.XuLyKetThuc(van); // có thể vừa phát hiện hết giờ
            return Loi(loi!);
        }

        var nuocMay = await MayDi(van);
        return Ok(new KetQuaDiVoiMay(nuoc, nuocMay, van.Van.TrangThai()));
    }

    [HttpPost("{ma}/dau-hang")]
    public async Task<IActionResult> DauHang(string ma)
    {
        if (CuaToi(ma) is not { } van) return KhongThay();

        var loi = van.Van.DauHang(van.MaNguoi);
        await trongTai.XuLyKetThuc(van);
        return loi is null ? Ok(TraVe(van)) : Loi(loi);
    }

    /// <summary>Nếu đang tới lượt máy thì tính và đi. Tính ở luồng riêng để không chặn request khác.</summary>
    private async Task<NuocDaDi?> MayDi(VanMay van)
    {
        NuocDaDi? daDi = null;
        var (ban, luot, ketThuc) = van.Van.ChupBanCo();
        if (!ketThuc && luot != van.PheNguoi)
        {
            // Nghĩ quá nhanh thì người chơi không kịp thấy, nên đợi đủ một khoảng rồi mới đi
            var cho = Task.Delay(cauHinh.GetValue("MayChoMs", 1200));
            var nuoc = await Task.Run(() => MayTinh.ChonNuoc(ban, luot, van.DoKho, cam: van.Van.NuocCam(luot)));
            await cho;
            if (nuoc is { } n) daDi = van.Van.Di(van.MaMay, n).Nuoc;
        }
        await trongTai.XuLyKetThuc(van);
        return daDi;
    }

    /// <summary>Ván của người khác cũng báo không tìm thấy, để không lộ mã ván.</summary>
    private VanMay? CuaToi(string ma) => kho.Tim(ma) is { } van && van.TaiKhoanId == TaiKhoanId ? van : null;

    private static VanMayTraVe TraVe(VanMay van) =>
        new(van.Ma, van.DoKho.ToString(), van.PheNguoi.ToString(), van.Van.TrangThai());

    private NotFoundObjectResult KhongThay() => NotFound(new { loi = "Không tìm thấy ván" });
    private BadRequestObjectResult Loi(string loi) => BadRequest(new { loi });
}
