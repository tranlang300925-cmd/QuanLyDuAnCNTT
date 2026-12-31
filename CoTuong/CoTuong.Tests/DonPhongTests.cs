using System.Net;
using System.Net.Http.Json;
using CoTuong.DichVu;
using Microsoft.Extensions.DependencyInjection;

namespace CoTuong.Tests;

public class DonPhongTests : IDisposable
{
    private readonly MayChu _may = new();
    public void Dispose() => _may.Dispose();

    private async Task<string> TaoPhong(HttpClient web) =>
        (await MayChu.Json(await web.PostAsJsonAsync("/api/phong", new { tenPhong = "P" })))
        .GetProperty("maPhong").GetString()!;

    private Task<int> Quet() => _may.Services.GetRequiredService<DonPhongBoTrong>().Quet();

    [Fact]
    public async Task Chi_dong_phong_dang_cho_qua_30_phut()
    {
        var chu = await _may.DangNhapMoi("Chu");
        var khach = await _may.DangNhapMoi("Khach");
        var chu2 = await _may.DangNhapMoi("Chu Hai");
        var trong = await TaoPhong(chu2);
        var dangChoi = await TaoPhong(chu);
        (await khach.PostAsync($"/api/phong/{dangChoi}/tham-gia", null)).EnsureSuccessStatusCode();

        _may.DongHo.Advance(TimeSpan.FromMinutes(29));
        var moi = await TaoPhong(await _may.DangNhapMoi("Chu Ba"));
        _may.DongHo.Advance(TimeSpan.FromMinutes(2));
        await Quet();

        Assert.Equal(HttpStatusCode.NotFound, (await chu.GetAsync($"/api/phong/{trong}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await chu.GetAsync($"/api/phong/{dangChoi}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await chu.GetAsync($"/api/phong/{moi}")).StatusCode);
    }
}
