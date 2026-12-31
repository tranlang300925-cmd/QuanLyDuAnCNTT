using System.Security.Claims;
using CoTuong.DichVu;
using CoTuong.Game;
using CoTuong.Hubs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace CoTuong.Controllers;

/// <summary>MauQuan là "do" hoặc "den", bỏ trống là Đỏ.</summary>
public record YeuCauTaoPhong(string? TenPhong, bool RiengTu = false, int ThoiGianGiay = 300, string? MauQuan = null);
public record ThongTinPhong(
    string MaPhong, string TenPhong, string ChuPhong, int ThoiGianGiay, string? TenDo, string? TenDen, string TrangThai,
    bool DangOnline);

[Authorize]
[ApiController]
[Route("api/phong")]
public class PhongController(KhoVanCo kho, QuanLyPhong quanLy, TrongTai trongTai, IHubContext<VanCoHub> hub)
    : ControllerBase
{
    private const int DoDaiTenToiDa = 30;

    private int TaiKhoanId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string TenNguoiChoi => User.Identity!.Name!;

    /// <summary>Danh sách phòng công khai, mới nhất trước.</summary>
    [HttpGet]
    public IEnumerable<ThongTinPhong> DanhSach() => kho.PhongCongKhai().Select(ThongTin);

    /// <summary>Phòng mình đang chờ hoặc đang chơi, để quay lại.</summary>
    [HttpGet("cua-toi")]
    public IActionResult CuaToi() =>
        quanLy.PhongDangO(TaiKhoanId) is { } phong ? Ok(ThongTin(phong)) : NoContent();

    /// <summary>Xem một phòng, dùng khi mở link mời.</summary>
    [HttpGet("{maPhong}")]
    public IActionResult Xem(string maPhong) =>
        kho.Tim(maPhong) is { } phong ? Ok(ThongTin(phong)) : KhongThay();

    [HttpPost]
    public IActionResult Tao(YeuCauTaoPhong yeuCau)
    {
        var tenPhong = yeuCau.TenPhong?.Trim() ?? "";
        if (tenPhong.Length is 0 or > DoDaiTenToiDa)
            return BadRequest(new { loi = $"Tên phòng phải có từ 1 đến {DoDaiTenToiDa} ký tự" });
        if (yeuCau.ThoiGianGiay is not (50 or 60 or 300))
            return BadRequest(new { loi = "Thời gian mỗi bên là 50 giây, 1 phút hoặc 5 phút" });
        Phe? cam = yeuCau.MauQuan?.ToLowerInvariant() switch
        {
            null or "" or "do" => Phe.Do,
            "den" => Phe.Den,
            _ => null
        };
        if (cam is not { } phe) return BadRequest(new { loi = "Màu quân là do hoặc den" });

        return TraVe(quanLy.Tao(TaiKhoanId, TenNguoiChoi, tenPhong, yeuCau.RiengTu, yeuCau.ThoiGianGiay, phe));
    }

    /// <summary>Tham gia bằng mã. Gọi lại khi đã ở trong phòng thì nhận lại vé cũ.</summary>
    [HttpPost("{maPhong}/tham-gia")]
    public async Task<IActionResult> ThamGia(string maPhong)
    {
        var kq = quanLy.ThamGia(TaiKhoanId, TenNguoiChoi, maPhong);
        if (kq is { NguoiMoi: true, Phong: { } phong })
            await hub.Clients.Group(phong.Ma).SendAsync("NguoiChoiVao", phong.Van.TrangThai());
        return TraVe(kq);
    }

    [HttpPost("{maPhong}/roi")]
    public async Task<IActionResult> Roi(string maPhong)
    {
        if (quanLy.Roi(TaiKhoanId, maPhong) is not { } phong)
            return NotFound(new { loi = "Bạn không ở trong phòng này" });

        await trongTai.XuLyKetThuc(phong); // rời giữa ván là đầu hàng
        await hub.Clients.Group(phong.Ma).SendAsync("NguoiChoiRoi", TenNguoiChoi);
        return NoContent();
    }

    private IActionResult TraVe(KetQuaVaoCho kq) =>
        kq.Ve is { } ve ? Ok(ve) : StatusCode(kq.MaHttp, new { loi = kq.Loi });

    private static ThongTinPhong ThongTin(Phong phong)
    {
        var tt = phong.Van.TrangThai();
        var trangThai = tt.KetThuc ? "DaKetThuc" : tt.TenDo is null || tt.TenDen is null ? "DangCho" : "DangChoi";
        return new(phong.Ma, phong.Ten, phong.ChuPhong, phong.ThoiGianGiay, tt.TenDo, tt.TenDen, trangThai,
            phong.Van.DangKetNoi(phong.ChuPhong));
    }

    private NotFoundObjectResult KhongThay() => NotFound(new { loi = "Không tìm thấy phòng" });
}
