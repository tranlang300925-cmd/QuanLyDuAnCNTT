using System.Security.Claims;
using System.Text.Encodings.Web;
using CoTuong.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CoTuong.DichVu;

/// <summary>Đọc token đăng nhập và cho biết request này là của ai.</summary>
public class XacThucPhien(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    CoTuongDb db, TimeProvider dongHo)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Ten = "Phien";
    public const string ClaimPhien = "phien";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var token = LayToken();
        if (token is null) return AuthenticateResult.NoResult();

        var hash = MaBiMat.Bam(token);
        var phien = await db.Phien.Include(p => p.TaiKhoan).FirstOrDefaultAsync(p => p.TokenHash == hash);
        if (phien is null || phien.HetHan < dongHo.GetUtcNow().UtcDateTime)
            return AuthenticateResult.Fail("Phiên đăng nhập không hợp lệ");

        var danhTinh = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, phien.TaiKhoanId.ToString()),
            new Claim(ClaimTypes.Name, phien.TaiKhoan!.TenHienThi),
            new Claim(ClaimPhien, hash)
        ], Ten);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(danhTinh), Ten));
    }

    private string? LayToken()
    {
        var header = Request.Headers.Authorization.ToString();
        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return header["Bearer ".Length..].Trim();

        // WebSocket của trình duyệt không gửi được header, SignalR gửi token qua query
        return Request.Path.StartsWithSegments("/hub") && Request.Query["access_token"] is { Count: > 0 } q
            ? q.ToString()
            : null;
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Response.WriteAsJsonAsync(new { loi = "Bạn cần đăng nhập" });
    }
}
