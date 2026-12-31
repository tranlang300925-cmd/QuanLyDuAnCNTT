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

public record YeuCauGuiTin(string? NoiDung);
public record TinNhanTraVe(int Id, string NguoiGui, string NoiDung, DateTime GuiLuc);

/// <summary>
/// Chat chữ trong phòng, chỉ hai người chơi được gửi và xem. Tin mới phát qua hub phòng với tên "TinNhan".
/// Nội dung là văn bản thuần: giao diện phải hiện bằng textContent, không dùng innerHTML.
/// </summary>
[Authorize]
[ApiController]
[Route("api/chat/{maPhong}")]
public class ChatController(
    CoTuongDb db, KhoVanCo kho, GioiHanGui gioiHan, TimeProvider dongHo, IHubContext<VanCoHub> hub) : ControllerBase
{
    private const int DoDaiToiDa = 500;
    private const int SoTinLichSu = 100;

    private int TaiKhoanId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> LichSu(string maPhong)
    {
        if (PhongCuaToi(maPhong) is not { } phong) return KhongDuoc();

        // Lọc theo cả thời điểm tạo phòng, phòng khác trùng mã trước đây không bị lộ
        var tin = await db.TinNhan.Where(t => t.MaPhong == phong.Ma && t.GuiLuc >= phong.TaoLuc)
            .OrderByDescending(t => t.Id).Take(SoTinLichSu).ToListAsync();
        tin.Reverse();
        return Ok(tin.Select(TraVe));
    }

    [HttpPost]
    public async Task<IActionResult> Gui(string maPhong, YeuCauGuiTin yeuCau)
    {
        if (PhongCuaToi(maPhong) is not { } phong) return KhongDuoc();

        // Bỏ ký tự điều khiển, chỉ giữ xuống dòng
        var noiDung = new string((yeuCau.NoiDung ?? "").Where(c => c == '\n' || !char.IsControl(c)).ToArray()).Trim();
        if (noiDung.Length == 0) return BadRequest(new { loi = "Tin nhắn trống" });
        if (noiDung.Length > DoDaiToiDa) return BadRequest(new { loi = $"Tin nhắn tối đa {DoDaiToiDa} ký tự" });
        if (!gioiHan.ChoPhep(TaiKhoanId))
            return StatusCode(StatusCodes.Status429TooManyRequests, new { loi = "Bạn gửi quá nhanh, chờ vài giây" });

        var tin = new TinNhan
        {
            MaPhong = phong.Ma, MaVan = phong.Van.MaVan, TaiKhoanId = TaiKhoanId,
            NguoiGui = User.Identity!.Name!, NoiDung = noiDung, GuiLuc = dongHo.GetUtcNow().UtcDateTime
        };
        db.TinNhan.Add(tin);
        await db.SaveChangesAsync();

        phong.HoatDongCuoi = tin.GuiLuc;
        await hub.Clients.Group(phong.Ma).SendAsync("TinNhan", TraVe(tin));
        return Ok(TraVe(tin));
    }

    private Phong? PhongCuaToi(string maPhong) =>
        kho.Tim(maPhong) is { } phong && phong.NguoiChoi.ContainsKey(TaiKhoanId) ? phong : null;

    private static TinNhanTraVe TraVe(TinNhan t) => new(t.Id, t.NguoiGui, t.NoiDung, t.GuiLuc);

    private ObjectResult KhongDuoc() =>
        StatusCode(StatusCodes.Status403Forbidden, new { loi = "Chỉ người chơi trong phòng được xem và gửi chat" });
}
