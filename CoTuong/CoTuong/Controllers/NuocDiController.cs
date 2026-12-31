using Microsoft.AspNetCore.Authorization;
using CoTuong.DichVu;
using CoTuong.Game;
using CoTuong.Hubs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace CoTuong.Controllers;

public record YeuCauDi(string MaNguoiChoi, int TuHang, int TuCot, int DenHang, int DenCot);

[Authorize]
[ApiController]
[Route("api/van-co/{maPhong}/nuoc-di")]
public class NuocDiController(KhoVanCo kho, IHubContext<VanCoHub> hub, TimeProvider dongHo, TrongTai trongTai) : ControllerBase
{
    /// <summary>Các ô đi được của quân đang chọn, để giao diện đánh dấu.</summary>
    [HttpGet("~/api/van-co/{maPhong}/nuoc-hop-le")]
    public IActionResult NuocHopLe(string maPhong, string? maNguoiChoi, int hang, int cot) =>
        kho.Tim(maPhong) is { } phong
            ? Ok(phong.Van.NuocHopLe(maNguoiChoi, new ViTri(hang, cot)))
            : NotFound(new { loi = "Không tìm thấy phòng" });

    /// <summary>Đi một nước, hợp lệ thì lan truyền cho cả phòng.</summary>
    [HttpPost]
    public async Task<IActionResult> Di(string maPhong, YeuCauDi yeuCau)
    {
        if (kho.Tim(maPhong) is not { } phong)
            return NotFound(new { loi = "Không tìm thấy phòng" });

        var (nuoc, loi) = phong.Van.Di(yeuCau.MaNguoiChoi, new NuocDi(
            new ViTri(yeuCau.TuHang, yeuCau.TuCot), new ViTri(yeuCau.DenHang, yeuCau.DenCot)));
        if (nuoc is null)
        {
            await trongTai.XuLyKetThuc(phong); // có thể vừa phát hiện hết giờ
            return BadRequest(new { loi });
        }

        phong.HoatDongCuoi = dongHo.GetUtcNow().UtcDateTime;
        await hub.Clients.Group(phong.Ma).SendAsync("NuocDiMoi", nuoc);
        await trongTai.XuLyKetThuc(phong);
        return Ok(nuoc);
    }
}
