using System.Net;
using System.Net.Http.Json;
using CoTuong.Data;
using Microsoft.Extensions.DependencyInjection;

namespace CoTuong.Tests;

public class DangKyTests : IDisposable
{
    private readonly MayChu _may = new();
    private readonly HttpClient _web;

    public DangKyTests() => _web = _may.CreateClient();
    public void Dispose() => _may.Dispose();

    private Task<HttpResponseMessage> DangKy(string email = "a@x.com", string matKhau = "matkhau123", string ten = "Người Một") =>
        _web.PostAsJsonAsync("/api/tai-khoan/dang-ky", new { email, matKhau, tenHienThi = ten });

    [Fact]
    public async Task Hop_le_thi_tao_tai_khoan_mat_khau_da_bam_va_gui_email()
    {
        Assert.Equal(HttpStatusCode.Created, (await DangKy()).StatusCode);

        using var phamVi = _may.Services.CreateScope();
        var tk = Assert.Single(phamVi.ServiceProvider.GetRequiredService<CoTuongDb>().TaiKhoan);
        Assert.False(tk.DaXacThuc);
        Assert.DoesNotContain("matkhau123", tk.MatKhauHash);
        Assert.Single(_may.HopThu.Thu);
    }

    [Theory]
    [InlineData("khong-phai-email", "matkhau123", "Ten Ok")]
    [InlineData("a@x.com", "ngan1", "Ten Ok")]
    [InlineData("a@x.com", "chiconchu", "Ten Ok")]
    [InlineData("a@x.com", "1234567890", "Ten Ok")]
    [InlineData("a@x.com", "matkhau123", "ab")]
    [InlineData("a@x.com", "matkhau123", "ten dai qua hai muoi ky tu")]
    public async Task Du_lieu_sai_thi_tu_choi(string email, string matKhau, string ten)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await DangKy(email, matKhau, ten)).StatusCode);
        Assert.Empty(_may.HopThu.Thu);
    }

    [Fact]
    public async Task Trung_email_hoac_ten_khong_phan_biet_hoa_thuong()
    {
        await DangKy();
        Assert.Equal(HttpStatusCode.Conflict, (await DangKy(email: "A@X.com", ten: "Tên Khác")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await DangKy(email: "b@x.com", ten: "NGƯỜI MỘT")).StatusCode);
    }

    [Fact]
    public async Task Link_xac_thuc_chi_dung_mot_lan()
    {
        await DangKy();
        var url = "/api/tai-khoan/xac-thuc?ma=" + _may.HopThu.MaCuoi("a@x.com");
        Assert.Equal(HttpStatusCode.OK, (await _web.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _web.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Link_qua_24_gio_thi_loi_va_cho_dang_ky_lai()
    {
        await DangKy();
        var ma = _may.HopThu.MaCuoi("a@x.com");
        _may.DongHo.Advance(TimeSpan.FromHours(25));

        Assert.Equal(HttpStatusCode.BadRequest, (await _web.GetAsync("/api/tai-khoan/xac-thuc?ma=" + ma)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await DangKy()).StatusCode);
    }

    [Fact]
    public async Task Gui_email_loi_thi_khong_de_lai_tai_khoan_treo()
    {
        _may.HopThu.Hong = true;
        Assert.Equal(HttpStatusCode.BadGateway, (await DangKy()).StatusCode);

        _may.HopThu.Hong = false;
        Assert.Equal(HttpStatusCode.Created, (await DangKy()).StatusCode);
    }
}
