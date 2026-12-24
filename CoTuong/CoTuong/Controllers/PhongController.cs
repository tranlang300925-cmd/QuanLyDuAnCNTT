using CoTuong.Game;
using CoTuong.Hubs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace CoTuong.Controllers;

public record YeuCauTaoPhong(string? TenPhong, string? TenNguoiChoi, bool RiengTu = false);
public record YeuCauThamGia(string? TenNguoiChoi);
public record ThongTinPhong(string MaPhong, string TenPhong, string? TenDo, string? TenDen, string TrangThai);

/// <summary>Kết quả tạo hoặc tham gia phòng. MaNguoiChoi là bí mật, chỉ người đó được giữ.</summary>
public record VeVaoPhong(string MaPhong, string MaNguoiChoi, string Phe);

[ApiController]
[Route("api/phong")]
public class PhongController(KhoVanCo kho, IHubContext<VanCoHub> hub) : ControllerBase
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
        if (!TenHopLe(yeuCau.TenNguoiChoi, out var tenNguoiChoi)) return LoiTen("Tên người chơi");

        var phong = kho.TaoPhong(tenPhong, yeuCau.RiengTu);
        var (ma, phe) = phong.Van.ThamGia(tenNguoiChoi)!.Value; // phòng mới nên luôn còn chỗ
        return Ok(new VeVaoPhong(phong.Ma, ma, phe.ToString()));
    }

    /// <summary>Tham gia phòng bằng mã, cầm Đen.</summary>
    [HttpPost("{maPhong}/tham-gia")]
    public async Task<IActionResult> ThamGia(string maPhong, YeuCauThamGia yeuCau)
    {
        if (!TenHopLe(yeuCau.TenNguoiChoi, out var ten)) return LoiTen("Tên người chơi");
        if (kho.Tim(maPhong) is not { } phong) return KhongThay();
        if (phong.Van.ThamGia(ten) is not { } cho) return Conflict(new { loi = "Phòng đã đủ hai người chơi" });

        await hub.Clients.Group(phong.Ma).SendAsync("NguoiChoiVao", phong.Van.TrangThai());
        return Ok(new VeVaoPhong(phong.Ma, cho.Ma, cho.Phe.ToString()));
    }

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
