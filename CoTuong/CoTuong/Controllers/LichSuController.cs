using System.Linq.Expressions;
using CoTuong.Data;
using CoTuong.DichVu;
using CoTuong.Game;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoTuong.Controllers;

public record VanDaChoi(
    Guid MaVan, string LoaiVan, string DoiThu, string PheCuaBan, string KetQua, string LyDo, int SoNuoc, DateTime KetThucLuc);
public record TrangLichSu(int Trang, int TongSoTrang, int TongSoVan, List<VanDaChoi> CacVan);
public record ChiTietVan(VanDaChoi Van, List<QuanTrenBan> CacQuanBanDau, List<NuocTrongVan> CacNuocDi);

public record VanDangTamDung(
    Guid MaVan, string LoaiVan, string DoiThu, string PheCuaBan, int SoNuoc, DateTime TamDungLuc);
public record TheCoTamDung(
    VanDangTamDung Van, string Luot, long? GioDoMs, long? GioDenMs,
    List<QuanTrenBan> CacQuan, List<NuocTrongVan> CacNuocDi);

/// <summary>Các ván đã xong và đang tạm dừng của người đang đăng nhập, gồm cả ván với người và với máy.</summary>
[Authorize]
[ApiController]
public class LichSuController(CoTuongDb db, TimeProvider dongHo) : ControllerBase
{
    private const int SoVanMoiTrang = 20;

    private string Ten => User.Identity!.Name!;

    /// <summary>Lịch sử ván, mới nhất trước. ketQua: thang, thua, hoa. loaiVan: nguoi, may. Bỏ trống là lấy hết.</summary>
    [HttpGet("api/lich-su")]
    public async Task<IActionResult> DanhSach(int trang = 1, string? ketQua = null, string? loaiVan = null)
    {
        if (trang < 1) return Loi("Số trang bắt đầu từ 1");
        var ten = Ten;
        var hanCuoi = dongHo.GetUtcNow().UtcDateTime - DonVanCu.ThoiHan; // job dọn mỗi ngày một lần nên lọc thêm ở đây
        var cacVan = db.KetQuaVan.AsNoTracking().Where(LaCuaToi<KetQuaVan>(ten)).Where(v => v.KetThucLuc >= hanCuoi);

        switch (loaiVan)
        {
            case null or "": break;
            case "may": cacVan = cacVan.Where(v => v.MaPhong == VanLuu.PhongMay); break;
            case "nguoi": cacVan = cacVan.Where(v => v.MaPhong != VanLuu.PhongMay); break;
            default: return Loi("Loại ván là nguoi hoặc may");
        }

        // Đỏ thắng thì PheThang là "Do", Đen thắng là "Den", hòa thì trống
        switch (ketQua)
        {
            case null or "": break;
            case "hoa": cacVan = cacVan.Where(v => v.PheThang == null); break;
            case "thang": cacVan = cacVan.Where(v => v.PheThang == (v.TenDo == ten ? "Do" : "Den")); break;
            case "thua": cacVan = cacVan.Where(v => v.PheThang == (v.TenDo == ten ? "Den" : "Do")); break;
            default: return Loi("Kết quả là thang, thua hoặc hoa");
        }

        var tong = await cacVan.CountAsync();
        var tongSoTrang = (tong + SoVanMoiTrang - 1) / SoVanMoiTrang;
        var trongTrang = trang > tongSoTrang
            ? []
            : await cacVan.OrderByDescending(v => v.KetThucLuc).ThenByDescending(v => v.Id)
                .Skip((trang - 1) * SoVanMoiTrang).Take(SoVanMoiTrang).ToListAsync();
        return Ok(new TrangLichSu(trang, tongSoTrang, tong, trongTrang.Select(TomTat).ToList()));
    }

    /// <summary>Chi tiết một ván đã xong, có đủ nước đi để xem lại từ thế cờ ban đầu.</summary>
    [HttpGet("api/lich-su/{maVan:guid}")]
    public async Task<IActionResult> ChiTiet(Guid maVan)
    {
        var van = await db.KetQuaVan.AsNoTracking().FirstOrDefaultAsync(v => v.MaVan == maVan);
        if (van is null) return KhongThay();
        if (!CuaToi(van)) return KhongPhaiCuaBan();
        return Ok(new ChiTietVan(
            TomTat(van), BanCo.KhoiTao().CacQuanDeGui(), ChuoiNuocDi.DanhSo(ChuoiNuocDi.Doc(van.CacNuocDi))));
    }

    [HttpGet("api/van-tam-dung")]
    public async Task<IActionResult> DanhSachTamDung()
    {
        var cacVan = await db.VanTamDung.AsNoTracking().Where(LaCuaToi<VanTamDung>(Ten))
            .OrderByDescending(v => v.TamDungLuc).ToListAsync();
        return Ok(cacVan.Select(TomTat));
    }

    /// <summary>Tải một ván tạm dừng: thế cờ, lượt đi và thời gian còn lại.</summary>
    [HttpGet("api/van-tam-dung/{maVan:guid}")]
    public async Task<IActionResult> TaiVanTamDung(Guid maVan)
    {
        var van = await db.VanTamDung.AsNoTracking().FirstOrDefaultAsync(v => v.MaVan == maVan);
        if (van is null) return KhongThay();
        if (!CuaToi(van)) return KhongPhaiCuaBan();

        var cacNuoc = ChuoiNuocDi.Doc(van.CacNuocDi);
        var ban = BanCo.KhoiTao();
        cacNuoc.ForEach(ban.DiChuyen);
        var luot = cacNuoc.Count % 2 == 0 ? Phe.Do : Phe.Den;
        return Ok(new TheCoTamDung(
            TomTat(van), luot.ToString(), van.GioDoMs, van.GioDenMs, ban.CacQuanDeGui(), ChuoiNuocDi.DanhSo(cacNuoc)));
    }

    /// <summary>
    /// Ván có tên người này. Người đặt tên giống tên máy ("Máy (Dễ)") thì không được thấy ván với máy của người khác.
    /// </summary>
    private static Expression<Func<T, bool>> LaCuaToi<T>(string ten) where T : VanLuu
    {
        var giongTenMay = ten.StartsWith("Máy (", StringComparison.Ordinal);
        return v => (v.TenDo == ten || v.TenDen == ten) && !(giongTenMay && v.MaPhong == VanLuu.PhongMay);
    }

    private bool CuaToi<T>(T van) where T : VanLuu => LaCuaToi<T>(Ten).Compile()(van);

    private Phe PheCuaToi(VanLuu van) => van.TenDo == Ten ? Phe.Do : Phe.Den;
    private string DoiThu(VanLuu van) => van.TenDo == Ten ? van.TenDen : van.TenDo;
    private static string Loai(VanLuu van) => van.MaPhong == VanLuu.PhongMay ? "May" : "Nguoi";

    private VanDaChoi TomTat(KetQuaVan van)
    {
        var phe = PheCuaToi(van).ToString();
        var ketQua = van.PheThang is null ? "Hoa" : van.PheThang == phe ? "Thang" : "Thua";
        return new(van.MaVan, Loai(van), DoiThu(van), phe, ketQua, van.LyDo, van.SoNuoc, GioUtc(van.KetThucLuc));
    }

    private VanDangTamDung TomTat(VanTamDung van) => new(
        van.MaVan, Loai(van), DoiThu(van), PheCuaToi(van).ToString(),
        ChuoiNuocDi.Doc(van.CacNuocDi).Count, GioUtc(van.TamDungLuc));

    /// <summary>SQLite không nhớ múi giờ. Ghi rõ là UTC để trình duyệt đổi đúng sang giờ Việt Nam.</summary>
    private static DateTime GioUtc(DateTime luc) => DateTime.SpecifyKind(luc, DateTimeKind.Utc);

    private BadRequestObjectResult Loi(string loi) => BadRequest(new { loi });
    private NotFoundObjectResult KhongThay() => NotFound(new { loi = "Không tìm thấy ván" });
    private ObjectResult KhongPhaiCuaBan() =>
        StatusCode(StatusCodes.Status403Forbidden, new { loi = "Bạn không phải người chơi của ván này" });
}
