using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CoTuong.Data;
using CoTuong.DichVu;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoTuong.Controllers;

public record YeuCauDangKy(string? Email, string? MatKhau, string? TenHienThi);
public record YeuCauDangNhap(string? Email, string? MatKhau);
public record YeuCauQuenMatKhau(string? Email);
public record YeuCauDatLai(string? Ma, string? MatKhauMoi);

[ApiController]
[Route("api/tai-khoan")]
public class TaiKhoanController(
    CoTuongDb db, IPasswordHasher<TaiKhoan> bamMatKhau, IGuiEmail email,
    TimeProvider dongHo, IConfiguration cauHinh, ILogger<TaiKhoanController> log) : ControllerBase
{
    private static readonly TimeSpan HanLinkXacThuc = TimeSpan.FromHours(24);
    private static readonly TimeSpan HanPhien = TimeSpan.FromDays(7);
    private static readonly TimeSpan ThoiGianKhoa = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan HanDatLai = TimeSpan.FromHours(1);
    private const int SoLanSaiToiDa = 5;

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

    /// <summary>Đăng nhập, trả về token dùng trong header "Authorization: Bearer ...".</summary>
    [HttpPost("dang-nhap")]
    public async Task<IActionResult> DangNhap(YeuCauDangNhap yeuCau)
    {
        var diaChi = yeuCau.Email?.Trim().ToLowerInvariant() ?? "";
        var taiKhoan = await db.TaiKhoan.FirstOrDefaultAsync(t => t.Email == diaChi);
        if (taiKhoan is null) return SaiThongTin();

        if (taiKhoan.KhoaDen > BayGio)
            return StatusCode(StatusCodes.Status429TooManyRequests,
                new { loi = "Sai quá nhiều lần, tài khoản tạm khóa 15 phút" });

        var ketQua = bamMatKhau.VerifyHashedPassword(taiKhoan, taiKhoan.MatKhauHash, yeuCau.MatKhau ?? "");
        if (ketQua == PasswordVerificationResult.Failed)
        {
            if (++taiKhoan.SoLanSai >= SoLanSaiToiDa)
            {
                taiKhoan.KhoaDen = BayGio + ThoiGianKhoa;
                taiKhoan.SoLanSai = 0;
                log.LogWarning("Khóa tài khoản {Id} vì sai mật khẩu nhiều lần", taiKhoan.Id);
            }
            await db.SaveChangesAsync();
            return SaiThongTin();
        }

        taiKhoan.SoLanSai = 0;
        taiKhoan.KhoaDen = null;
        if (!taiKhoan.DaXacThuc)
        {
            await db.SaveChangesAsync();
            return StatusCode(StatusCodes.Status403Forbidden, new { loi = "Tài khoản chưa xác thực email" });
        }

        var token = MaBiMat.TaoMoi();
        db.Phien.Add(new PhienDangNhap
        {
            TokenHash = MaBiMat.Bam(token), TaiKhoanId = taiKhoan.Id, HetHan = BayGio + HanPhien
        });
        await db.SaveChangesAsync();
        return Ok(new { token, tenHienThi = taiKhoan.TenHienThi });
    }

    [Authorize]
    [HttpGet("toi")]
    public IActionResult Toi() => Ok(new { tenHienThi = User.Identity!.Name });

    /// <summary>Hủy phiên đang dùng, các máy khác vẫn đăng nhập.</summary>
    [Authorize]
    [HttpPost("dang-xuat")]
    public async Task<IActionResult> DangXuat()
    {
        var hash = User.FindFirstValue(XacThucPhien.ClaimPhien);
        await db.Phien.Where(p => p.TokenHash == hash).ExecuteDeleteAsync();
        return NoContent();
    }

    /// <summary>Luôn trả lời giống nhau để không lộ email nào đã đăng ký.</summary>
    [HttpPost("quen-mat-khau")]
    public async Task<IActionResult> QuenMatKhau(YeuCauQuenMatKhau yeuCau)
    {
        var diaChi = yeuCau.Email?.Trim().ToLowerInvariant() ?? "";
        var taiKhoan = await db.TaiKhoan.FirstOrDefaultAsync(t => t.Email == diaChi && t.DaXacThuc);
        if (taiKhoan is not null)
        {
            var ma = MaBiMat.TaoMoi();
            taiKhoan.MaDatLaiHash = MaBiMat.Bam(ma);
            taiKhoan.HanDatLai = BayGio + HanDatLai;
            await db.SaveChangesAsync();
            await email.Gui(diaChi, "Đặt lại mật khẩu Cờ tướng",
                $"Mở link để đặt mật khẩu mới (hết hạn sau 1 giờ): {DiaChiWeb}/thu-tai-khoan.html?ma={ma}");
        }
        return Ok(new { thongBao = "Nếu email đã đăng ký, bạn sẽ nhận được link đặt lại mật khẩu" });
    }

    [HttpPost("dat-lai-mat-khau")]
    public async Task<IActionResult> DatLaiMatKhau(YeuCauDatLai yeuCau)
    {
        var matKhau = yeuCau.MatKhauMoi ?? "";
        if (!MatKhauHopLe(matKhau))
            return Loi("Mật khẩu phải có ít nhất 8 ký tự, gồm cả chữ và số");

        var hash = MaBiMat.Bam(yeuCau.Ma ?? "");
        var taiKhoan = await db.TaiKhoan.FirstOrDefaultAsync(t => t.MaDatLaiHash == hash);
        if (taiKhoan is null || taiKhoan.HanDatLai < BayGio)
            return Loi("Link đặt lại không đúng, đã dùng hoặc đã hết hạn");

        taiKhoan.MatKhauHash = bamMatKhau.HashPassword(taiKhoan, matKhau);
        taiKhoan.MaDatLaiHash = null;
        taiKhoan.HanDatLai = null;
        taiKhoan.SoLanSai = 0;
        taiKhoan.KhoaDen = null;
        await db.SaveChangesAsync();
        await db.Phien.Where(p => p.TaiKhoanId == taiKhoan.Id).ExecuteDeleteAsync(); // đăng xuất mọi nơi
        return Ok(new { thongBao = "Đã đổi mật khẩu, hãy đăng nhập lại" });
    }

    private UnauthorizedObjectResult SaiThongTin() => Unauthorized(new { loi = "Thông tin đăng nhập không đúng" });

    /// <summary>Địa chỉ lấy từ cấu hình, không lấy từ request để tránh bị giả mạo link.</summary>
    private string DiaChiWeb => cauHinh["DiaChiWeb"] ?? "http://localhost:5100";

    private static bool MatKhauHopLe(string matKhau) =>
        matKhau.Length is >= 8 and <= 100 && matKhau.Any(char.IsLetter) && matKhau.Any(char.IsDigit);

    private BadRequestObjectResult Loi(string loi) => BadRequest(new { loi });
    private ConflictObjectResult Trung(string loi) => Conflict(new { loi });
}
