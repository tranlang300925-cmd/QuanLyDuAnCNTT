using CoTuong.DichVu;
using CoTuong.Game;
using CoTuong.Hubs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace CoTuong.Controllers;

public record YeuCauNguoiChoi(string MaNguoiChoi);
public record YeuCauTraLoiHoa(string MaNguoiChoi, bool DongY);

/// <summary>Đầu hàng, xin hòa và chơi ván mới.</summary>
[Authorize]
[ApiController]
[Route("api/van-co/{maPhong}")]
public class KetThucController(KhoVanCo kho, IHubContext<VanCoHub> hub, TrongTai trongTai, TimeProvider dongHo, QuanLyPhong quanLy)
    : ControllerBase
{
    [HttpPost("dau-hang")]
    public Task<IActionResult> DauHang(string maPhong, YeuCauNguoiChoi yeuCau) =>
        ThucHien(maPhong, phong => phong.Van.DauHang(yeuCau.MaNguoiChoi), _ => Task.CompletedTask);

    [HttpPost("xin-hoa")]
    public Task<IActionResult> XinHoa(string maPhong, YeuCauNguoiChoi yeuCau) =>
        ThucHien(maPhong, phong => phong.Van.XinHoa(yeuCau.MaNguoiChoi),
            phong => hub.Clients.Group(phong.Ma).SendAsync("XinHoa", phong.Van.TrangThai()));

    [HttpPost("tra-loi-hoa")]
    public Task<IActionResult> TraLoiHoa(string maPhong, YeuCauTraLoiHoa yeuCau) =>
        ThucHien(maPhong, phong => phong.Van.TraLoiHoa(yeuCau.MaNguoiChoi, yeuCau.DongY),
            phong => yeuCau.DongY
                ? Task.CompletedTask // ván hòa, TrongTai đã báo "VanKetThuc"
                : hub.Clients.Group(phong.Ma).SendAsync("TuChoiHoa", phong.Van.TrangThai()));

    [HttpPost("xin-tam-dung")]
    public Task<IActionResult> XinTamDung(string maPhong, YeuCauNguoiChoi yeuCau) =>
        ThucHien(maPhong, phong => phong.Van.XinTamDung(yeuCau.MaNguoiChoi),
            phong => hub.Clients.Group(phong.Ma).SendAsync("XinTamDung", phong.Van.TrangThai()));

    [HttpPost("tra-loi-tam-dung")]
    public Task<IActionResult> TraLoiTamDung(string maPhong, YeuCauTraLoiHoa yeuCau) =>
        ThucHien(maPhong, phong => phong.Van.TraLoiTamDung(yeuCau.MaNguoiChoi, yeuCau.DongY),
            phong => yeuCau.DongY
                ? Task.CompletedTask // đã tạm dừng, TrongTai đã báo "VanKetThuc"
                : hub.Clients.Group(phong.Ma).SendAsync("TuChoiTamDung", phong.Van.TrangThai()));

    /// <summary>Người thứ hai bấm thì ván mới bắt đầu.</summary>
    [HttpPost("van-moi")]
    public async Task<IActionResult> VanMoi(string maPhong, YeuCauNguoiChoi yeuCau)
    {
        if (kho.Tim(maPhong) is not { } phong) return NotFound(new { loi = "Không tìm thấy phòng" });

        await trongTai.XuLyKetThuc(phong); // lưu ván cũ trước khi đặt lại bàn
        if (phong.CoNguoiRoi) return BadRequest(new { loi = "Đối thủ đã rời phòng" });
        if (phong.NguoiChoi.Keys.Any(id => quanLy.PhongDangO(id) is { } khac && khac != phong))
            return BadRequest(new { loi = "Có người đang ở phòng khác" });
        var (batDau, loi) = phong.Van.XinVanMoi(yeuCau.MaNguoiChoi);
        if (loi is not null) return BadRequest(new { loi });

        phong.HoatDongCuoi = dongHo.GetUtcNow().UtcDateTime;
        await hub.Clients.Group(phong.Ma).SendAsync(batDau ? "VanMoi" : "XinVanMoi", phong.Van.TrangThai());
        return Ok(new { batDau });
    }

    private async Task<IActionResult> ThucHien(string maPhong, Func<Phong, string?> lam, Func<Phong, Task> bao)
    {
        if (kho.Tim(maPhong) is not { } phong) return NotFound(new { loi = "Không tìm thấy phòng" });

        var loi = lam(phong);
        await trongTai.XuLyKetThuc(phong);
        if (loi is not null) return BadRequest(new { loi });

        await bao(phong);
        return Ok(phong.Van.TrangThai());
    }
}
