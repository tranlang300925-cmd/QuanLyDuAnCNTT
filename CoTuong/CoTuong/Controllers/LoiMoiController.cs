using System.Security.Claims;
using CoTuong.Data;
using CoTuong.DichVu;
using CoTuong.Game;
using CoTuong.Hubs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CoTuong.Controllers;

public record YeuCauMoi(string? MaPhong, string? TenBan);
public record YeuCauTraLoiMoi(bool DongY);

/// <summary>Mời bạn vào phòng theo tên hiển thị.</summary>
[Authorize]
[ApiController]
[Route("api/loi-moi")]
public class LoiMoiController(
    CoTuongDb db, KhoVanCo kho, KhoLoiMoi loiMoi, QuanLyPhong quanLy,
    IHubContext<SanhHub> sanh, IHubContext<VanCoHub> hub) : ControllerBase
{
    private int TaiKhoanId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Ten => User.Identity!.Name!;

    [HttpGet]
    public IEnumerable<LoiMoi> CuaToi() => loiMoi.CuaToi(TaiKhoanId);

    [HttpPost]
    public async Task<IActionResult> Moi(YeuCauMoi yeuCau)
    {
        if (kho.Tim(yeuCau.MaPhong ?? "") is not { } phong || !phong.NguoiChoi.ContainsKey(TaiKhoanId))
            return NotFound(new { loi = "Bạn không ở trong phòng này" });
        if (phong.NguoiChoi.Count >= 2 || phong.CoNguoiRoi)
            return Conflict(new { loi = "Phòng không còn chỗ" });

        var tenChuan = (yeuCau.TenBan ?? "").Trim().ToUpperInvariant();
        var ban = await db.TaiKhoan.FirstOrDefaultAsync(t => t.TenChuanHoa == tenChuan && t.DaXacThuc);
        if (ban is null) return NotFound(new { loi = "Không có người chơi tên này" });
        if (ban.Id == TaiKhoanId) return BadRequest(new { loi = "Không thể tự mời mình" });
        if (quanLy.PhongDangO(ban.Id) is not null) return Conflict(new { loi = $"{ban.TenHienThi} đang ở phòng khác" });

        var moi = loiMoi.Them(phong.Ma, phong.Ten, TaiKhoanId, Ten, ban.Id);
        await sanh.Clients.User(ban.Id.ToString()).SendAsync("LoiMoi", moi);
        return Ok(new { thongBao = $"Đã mời {ban.TenHienThi}" });
    }

    [HttpPost("{id:guid}/tra-loi")]
    public async Task<IActionResult> TraLoi(Guid id, YeuCauTraLoiMoi yeuCau)
    {
        if (loiMoi.Lay(id, TaiKhoanId) is not { } moi)
            return NotFound(new { loi = "Lời mời đã hết hạn hoặc đã trả lời" });

        KetQuaVaoCho? kq = null;
        if (yeuCau.DongY)
        {
            kq = quanLy.ThamGia(TaiKhoanId, Ten, moi.MaPhong);
            if (kq.Ve is null) return StatusCode(kq.MaHttp, new { loi = kq.Loi });
            if (kq is { NguoiMoi: true, Phong: { } phong })
                await hub.Clients.Group(phong.Ma).SendAsync("NguoiChoiVao", phong.Van.TrangThai());
        }
        await sanh.Clients.User(moi.TuTaiKhoan.ToString()).SendAsync("TraLoiMoi", Ten, yeuCau.DongY);
        return Ok(kq?.Ve);
    }
}
