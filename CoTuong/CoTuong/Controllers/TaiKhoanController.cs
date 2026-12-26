using System.ComponentModel.DataAnnotations;
using CoTuong.Data;
using CoTuong.DichVu;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoTuong.Controllers;

public record YeuCauDangKy(string? Email, string? MatKhau, string? TenHienThi);

[ApiController]
[Route("api/tai-khoan")]
public class TaiKhoanController(
    CoTuongDb db, IPasswordHasher<TaiKhoan> bamMatKhau, IGuiEmail email,
    TimeProvider dongHo, IConfiguration cauHinh, ILogger<TaiKhoanController> log) : ControllerBase
{
    private static readonly TimeSpan HanLinkXacThuc = TimeSpan.FromHours(24);

    private DateTime BayGio => dongHo.GetUtcNow().UtcDateTime;

    /// <summary>Đăng ký tài khoản, gửi link xác thực qua email.</summary>
    [HttpPost("dang-ky")]
    public async Task<IActionResult> DangKy(YeuCauDangKy yeuCau)
    {
        var diaChi = yeuCau.Email?.Trim().ToLowerInvariant() ?? "";
        var ten = yeuCau.TenHienThi?.Trim() ?? "";
        var matKhau = yeuCau.MatKhau ?? "";

        if (diaChi.Length > 254 || !new EmailAddressAttribute().IsValid(diaChi))
            return Loi("Email không đúng định dạng");
        if (ten.Length is < 3 or > 20)
            return Loi("Tên hiển thị phải dài từ 3 đến 20 ký tự");
        if (!MatKhauHopLe(matKhau))
            return Loi("Mật khẩu phải có ít nhất 8 ký tự, gồm cả chữ và số");

        var tenChuanHoa = ten.ToUpperInvariant();

        // Tài khoản chưa xác thực mà link đã hết hạn thì cho đăng ký lại
        var hetHan = await db.TaiKhoan
            .Where(t => (t.Email == diaChi || t.TenChuanHoa == tenChuanHoa) && !t.DaXacThuc && t.HanXacThuc < BayGio)
            .ToListAsync();
        db.TaiKhoan.RemoveRange(hetHan);
        await db.SaveChangesAsync();

        if (await db.TaiKhoan.AnyAsync(t => t.Email == diaChi))
            return Trung("Email đã được đăng ký");
        if (await db.TaiKhoan.AnyAsync(t => t.TenChuanHoa == tenChuanHoa))
            return Trung("Tên hiển thị đã có người dùng");

        var ma = MaBiMat.TaoMoi();
        var taiKhoan = new TaiKhoan
        {
            Email = diaChi, TenHienThi = ten, TenChuanHoa = tenChuanHoa, TaoLuc = BayGio,
            MaXacThucHash = MaBiMat.Bam(ma), HanXacThuc = BayGio + HanLinkXacThuc
        };
        taiKhoan.MatKhauHash = bamMatKhau.HashPassword(taiKhoan, matKhau);
        db.TaiKhoan.Add(taiKhoan);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException) // hai người đăng ký trùng cùng lúc, chỉ số unique chặn lại
        {
            return Trung("Email hoặc tên hiển thị đã được dùng");
        }

        try
        {
            await email.Gui(diaChi, "Xác thực tài khoản Cờ tướng",
                $"Bấm vào link để xác thực (hết hạn sau 24 giờ): {DiaChiWeb}/api/tai-khoan/xac-thuc?ma={ma}");
        }
        catch (Exception loi)
        {
            // Không để lại tài khoản treo, người dùng đăng ký lại được
            log.LogError(loi, "Gửi email xác thực thất bại cho tài khoản {Id}", taiKhoan.Id);
            db.TaiKhoan.Remove(taiKhoan);
            await db.SaveChangesAsync();
            return StatusCode(StatusCodes.Status502BadGateway, new { loi = "Không gửi được email, hãy đăng ký lại" });
        }

        log.LogInformation("Đăng ký tài khoản {Id}", taiKhoan.Id);
        return StatusCode(StatusCodes.Status201Created,
            new { thongBao = "Đăng ký thành công, hãy mở email để xác thực" });
    }

    /// <summary>Link trong email. Dùng một lần, hết hạn sau 24 giờ.</summary>
    [HttpGet("xac-thuc")]
    public async Task<IActionResult> XacThuc(string? ma)
    {
        var hash = MaBiMat.Bam(ma ?? "");
        var taiKhoan = await db.TaiKhoan.FirstOrDefaultAsync(t => t.MaXacThucHash == hash);
        if (taiKhoan is null || taiKhoan.HanXacThuc < BayGio)
            return Loi("Link xác thực không đúng, đã dùng hoặc đã hết hạn");

        taiKhoan.DaXacThuc = true;
        taiKhoan.MaXacThucHash = null;
        taiKhoan.HanXacThuc = null;
        await db.SaveChangesAsync();

        log.LogInformation("Đã xác thực tài khoản {Id}", taiKhoan.Id);
        return Ok(new { thongBao = "Xác thực thành công, bạn có thể đăng nhập" });
    }

    /// <summary>Địa chỉ lấy từ cấu hình, không lấy từ request để tránh bị giả mạo link.</summary>
    private string DiaChiWeb => cauHinh["DiaChiWeb"] ?? "http://localhost:5100";

    private static bool MatKhauHopLe(string matKhau) =>
        matKhau.Length is >= 8 and <= 100 && matKhau.Any(char.IsLetter) && matKhau.Any(char.IsDigit);

    private BadRequestObjectResult Loi(string loi) => BadRequest(new { loi });
    private ConflictObjectResult Trung(string loi) => Conflict(new { loi });
}
