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

/// <summary>Chơi tiếp một ván hai người đang tạm dừng: mở lại phòng và mời đối thủ.</summary>
[Authorize]
[ApiController]
[Route("api/van-tam-dung")]
public class ChoiTiepController(
    CoTuongDb db, KhoLoiMoi loiMoi, QuanLyPhong quanLy,
    IHubContext<SanhHub> sanh, IHubContext<VanCoHub> hub) : ControllerBase
{
    private int TaiKhoanId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Ten => User.Identity!.Name!;

    [HttpPost("{maVan:guid}/choi-tiep")]
    public async Task<IActionResult> ChoiTiep(Guid maVan)
    {
        var van = await db.VanTamDung.AsNoTracking().FirstOrDefaultAsync(v => v.MaVan == maVan);
        if (van is null) return NotFound(new { loi = "Không tìm thấy ván" });
        if (van.MaPhong == VanLuu.PhongMay || (van.TenDo != Ten && van.TenDen != Ten))
            return StatusCode(StatusCodes.Status403Forbidden, new { loi = "Bạn không phải người chơi của ván này" });

        var tenDoiThu = (van.TenDo == Ten ? van.TenDen : van.TenDo).ToUpperInvariant();
        var doiThu = await db.TaiKhoan.FirstOrDefaultAsync(t => t.TenChuanHoa == tenDoiThu);
        if (doiThu is null) return NotFound(new { loi = "Tài khoản đối thủ không còn" });

        var kq = quanLy.ChoiTiep(TaiKhoanId, Ten, van);
        if (kq.Ve is not { } ve || kq.Phong is not { } phong) return StatusCode(kq.MaHttp, new { loi = kq.Loi });

        // Người mở phòng thì mời người kia, người vào sau thì báo cho người đang chờ
        if (kq.NguoiMoi && phong.NguoiChoi.Count == 2)
            await hub.Clients.Group(phong.Ma).SendAsync("NguoiChoiVao", phong.Van.TrangThai());
        if (phong.NguoiChoi.Count < 2)
        {
            var moi = loiMoi.Them(phong.Ma, phong.Ten, TaiKhoanId, Ten, doiThu.Id);
            await sanh.Clients.User(doiThu.Id.ToString()).SendAsync("LoiMoi", moi);
        }
        return Ok(ve);
    }
}
