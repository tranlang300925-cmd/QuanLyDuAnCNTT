using CoTuong.Game;
using CoTuong.Hubs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace CoTuong.Controllers;

public record YeuCauTaoPhong(string? TenPhong, bool RiengTu = false, int ThoiGianPhut = 10);
public record ThongTinPhong(string MaPhong, string TenPhong, string? TenDo, string? TenDen, string TrangThai);

/// <summary>Kết quả tạo hoặc tham gia phòng. MaNguoiChoi là bí mật, chỉ người đó được giữ.</summary>
public record VeVaoPhong(string MaPhong, string MaNguoiChoi, string Phe);

[Authorize]
[ApiController]
[Route("api/phong")]
public class PhongController(KhoVanCo kho, IHubContext<VanCoHub> hub, TimeProvider dongHo) : ControllerBase
{
    private const int DoDaiTenToiDa = 30;

    /// <summary>Danh sách phòng công khai, mới nhất trước.</summary>
    [HttpGet]
    public IEnumerable<ThongTinPhong> DanhSach() => kho.PhongCongKhai().Select(ThongTin);

    /// <summary>Xem một phòng, dùng khi mở link mời.</summary>
    [HttpGet("{maPhong}")]
    public IActionResult Xem(string maPhong) =>
        kho.Tim(maPhong) is { } phong ? Ok(ThongTin(phong)) : KhongThay();

    /// <summary>Tạo phòng, người tạo cầm Đỏ.</summary>
    [HttpPost]
    public IActionResult Tao(YeuCauTaoPhong yeuCau)
    {
        if (!TenHopLe(yeuCau.TenPhong, out var tenPhong)) return LoiTen("Tên phòng");
        if (yeuCau.ThoiGianPhut is not (5 or 10 or 15))
            return BadRequest(new { loi = "Thời gian mỗi bên là 5, 10 hoặc 15 phút" });

        var phong = kho.TaoPhong(tenPhong, yeuCau.RiengTu, yeuCau.ThoiGianPhut);
        var (ma, phe) = phong.Van.ThamGia(TenNguoiChoi)!.Value; // phòng mới nên luôn còn chỗ
        return Ok(new VeVaoPhong(phong.Ma, ma, phe.ToString()));
    }

    /// <summary>Tham gia phòng bằng mã, cầm Đen.</summary>
    [HttpPost("{maPhong}/tham-gia")]
    public async Task<IActionResult> ThamGia(string maPhong)
    {
        if (kho.Tim(maPhong) is not { } phong) return KhongThay();
        if (phong.Van.ThamGia(TenNguoiChoi) is not { } cho) return Conflict(new { loi = "Phòng đã đủ hai người chơi" });

        phong.HoatDongCuoi = dongHo.GetUtcNow().UtcDateTime;
        await hub.Clients.Group(phong.Ma).SendAsync("NguoiChoiVao", phong.Van.TrangThai());
        return Ok(new VeVaoPhong(phong.Ma, cho.Ma, cho.Phe.ToString()));
    }

    private string TenNguoiChoi => User.Identity!.Name!;

    private static ThongTinPhong ThongTin(Phong phong)
    {
        var tt = phong.Van.TrangThai();
        var trangThai = tt.KetThuc ? "DaKetThuc" : tt.TenDen is null ? "DangCho" : "DangChoi";
        return new(phong.Ma, phong.Ten, tt.TenDo, tt.TenDen, trangThai);
    }

    private static bool TenHopLe(string? ten, out string daCat)
    {
        daCat = ten?.Trim() ?? "";
        return daCat.Length is > 0 and <= DoDaiTenToiDa;
    }

    private NotFoundObjectResult KhongThay() => NotFound(new { loi = "Không tìm thấy phòng" });

    private BadRequestObjectResult LoiTen(string truong) =>
        BadRequest(new { loi = $"{truong} phải có từ 1 đến {DoDaiTenToiDa} ký tự" });
}
