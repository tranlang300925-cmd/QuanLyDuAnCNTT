using CoTuong.Game;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CoTuong.Controllers;

public record BanCoTheoPhong(string MaPhong, string PheCuaBan, TrangThaiVan TrangThai, List<NuocTrongVan> CacNuocDi);

/// <summary>Bàn cờ hiện tại của phòng, dùng khi bắt đầu ván hoặc khi vào lại sau khi mất kết nối.</summary>
[Authorize]
[ApiController]
[Route("api/van-co/{maPhong}")]
public class BanCoController(KhoVanCo kho) : ControllerBase
{
    [HttpGet]
    public IActionResult Xem(string maPhong)
    {
        if (kho.Tim(maPhong) is not { } phong)
            return NotFound(new { loi = "Không tìm thấy phòng" });

        var (trangThai, cacNuoc) = phong.Van.ChupVan();
        var ten = User.Identity!.Name; // tên hiển thị không trùng nhau nên đủ để nhận ra người chơi
        Phe? phe = trangThai.TenDo == ten ? Phe.Do : trangThai.TenDen == ten ? Phe.Den : null;
        if (phe is null)
            return StatusCode(StatusCodes.Status403Forbidden, new { loi = "Bạn không phải người chơi của phòng này" });
        if (trangThai.TenDo is null || trangThai.TenDen is null)
            return Conflict(new { loi = "Phòng chưa bắt đầu ván, đang chờ đối thủ" });

        return Ok(new BanCoTheoPhong(phong.Ma, phe.Value.ToString(), trangThai, ChuoiNuocDi.DanhSo(cacNuoc)));
    }
}
