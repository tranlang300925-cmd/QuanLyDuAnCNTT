using System.Net;
using System.Net.Http.Json;

namespace CoTuong.Tests;

public class BanCoTests : IDisposable
{
    private readonly MayChu _may = new();
    public void Dispose() => _may.Dispose();

    [Fact]
    public async Task Tra_ve_ban_co_cho_dung_nguoi_choi_cua_phong()
    {
        var chu = await _may.DangNhapMoi("Chu");
        var khach = await _may.DangNhapMoi("Khach");
        var nguoiLa = await _may.DangNhapMoi("NguoiLa");
        var phong = await MayChu.Json(await chu.PostAsJsonAsync("/api/phong", new { tenPhong = "P" }));
        var url = $"/api/van-co/{phong.GetProperty("maPhong").GetString()}";

        Assert.Equal(HttpStatusCode.NotFound, (await chu.GetAsync("/api/van-co/KHONG1")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await chu.GetAsync(url)).StatusCode); // chưa có đối thủ
        Assert.Equal(HttpStatusCode.Unauthorized, (await _may.CreateClient().GetAsync(url)).StatusCode);

        (await khach.PostAsync($"/api/phong/{phong.GetProperty("maPhong").GetString()}/tham-gia", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await nguoiLa.GetAsync(url)).StatusCode);

        var dau = await MayChu.Json(await chu.GetAsync(url));
        Assert.Equal(32, dau.GetProperty("trangThai").GetProperty("cacQuan").GetArrayLength());
        Assert.Equal("Do", dau.GetProperty("trangThai").GetProperty("luot").GetString());

        (await chu.PostAsJsonAsync(url + "/nuoc-di",
            new { maNguoiChoi = phong.GetProperty("maNguoiChoi").GetString(), tuHang = 7, tuCot = 1, denHang = 7, denCot = 4 }))
            .EnsureSuccessStatusCode();
        var sau = await MayChu.Json(await khach.GetAsync(url));
        Assert.Equal("Den", sau.GetProperty("pheCuaBan").GetString());
        Assert.Equal("Den", sau.GetProperty("trangThai").GetProperty("luot").GetString());
        var nuoc = Assert.Single(sau.GetProperty("cacNuocDi").EnumerateArray());
        Assert.Equal(4, nuoc.GetProperty("denCot").GetInt32());
    }
}
