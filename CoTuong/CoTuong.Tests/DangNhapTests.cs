using System.Net;
using System.Net.Http.Json;

namespace CoTuong.Tests;

public class DangNhapTests : IDisposable
{
    private readonly MayChu _may = new();
    private readonly HttpClient _web;

    public DangNhapTests() => _web = _may.CreateClient();
    public void Dispose() => _may.Dispose();

    private async Task DangKy(bool xacThuc = true)
    {
        await _web.PostAsJsonAsync("/api/tai-khoan/dang-ky",
            new { email = "a@x.com", matKhau = "matkhau123", tenHienThi = "Anh" });
        if (xacThuc) await _web.GetAsync("/api/tai-khoan/xac-thuc?ma=" + _may.HopThu.MaCuoi("a@x.com"));
    }

    private Task<HttpResponseMessage> DangNhap(string matKhau = "matkhau123", string email = "a@x.com") =>
        _web.PostAsJsonAsync("/api/tai-khoan/dang-nhap", new { email, matKhau });

    [Fact]
    public async Task Chua_xac_thuc_thi_khong_dang_nhap_duoc()
    {
        await DangKy(xacThuc: false);
        Assert.Equal(HttpStatusCode.Forbidden, (await DangNhap()).StatusCode);
    }

    [Fact]
    public async Task Sai_email_va_sai_mat_khau_bao_giong_nhau()
    {
        await DangKy();
        var saiMk = await DangNhap("saimatkhau1");
        var saiEmail = await DangNhap(email: "khong@x.com");
        Assert.Equal(HttpStatusCode.Unauthorized, saiMk.StatusCode);
        Assert.Equal(await saiMk.Content.ReadAsStringAsync(), await saiEmail.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Sai_5_lan_thi_khoa_15_phut()
    {
        await DangKy();
        for (var i = 0; i < 5; i++) await DangNhap("saimatkhau1");
        Assert.Equal(HttpStatusCode.TooManyRequests, (await DangNhap()).StatusCode);

        _may.DongHo.Advance(TimeSpan.FromMinutes(16));
        Assert.Equal(HttpStatusCode.OK, (await DangNhap()).StatusCode);
    }

    [Fact]
    public async Task Dang_xuat_thi_token_het_dung_duoc()
    {
        var web = await _may.DangNhapMoi("Binh");
        Assert.Equal(HttpStatusCode.OK, (await web.GetAsync("/api/tai-khoan/toi")).StatusCode);
        await web.PostAsync("/api/tai-khoan/dang-xuat", null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await web.GetAsync("/api/tai-khoan/toi")).StatusCode);
    }

    [Fact]
    public async Task Phien_het_han_sau_7_ngay()
    {
        var web = await _may.DangNhapMoi("Binh");
        _may.DongHo.Advance(TimeSpan.FromDays(8));
        Assert.Equal(HttpStatusCode.Unauthorized, (await web.GetAsync("/api/tai-khoan/toi")).StatusCode);
    }

    [Fact]
    public async Task Quen_mat_khau_dat_lai_duoc_mot_lan()
    {
        await DangKy();
        await _web.PostAsJsonAsync("/api/tai-khoan/quen-mat-khau", new { email = "a@x.com" });
        var yeuCau = new { ma = _may.HopThu.MaCuoi("a@x.com"), matKhauMoi = "matkhaumoi1" };

        Assert.Equal(HttpStatusCode.OK, (await _web.PostAsJsonAsync("/api/tai-khoan/dat-lai-mat-khau", yeuCau)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _web.PostAsJsonAsync("/api/tai-khoan/dat-lai-mat-khau", yeuCau)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await DangNhap("matkhaumoi1")).StatusCode);
    }

    [Theory]
    [InlineData("/api/phong")]
    [InlineData("/api/phong/ABC123")]
    public async Task Chua_dang_nhap_thi_khong_goi_duoc_api_phong(string url) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _web.GetAsync(url)).StatusCode);

    [Fact]
    public async Task Tao_phong_lay_ten_tu_tai_khoan()
    {
        var web = await _may.DangNhapMoi("Chủ Phòng");
        await web.PostAsJsonAsync("/api/phong", new { tenPhong = "Phòng thử" });
        var ds = await MayChu.Json(await web.GetAsync("/api/phong"));
        Assert.Equal("Chủ Phòng", ds[0].GetProperty("tenDo").GetString());
    }
}
