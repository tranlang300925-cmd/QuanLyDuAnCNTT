using System.Net.Http.Json;
using CoTuong.Data;
using CoTuong.DichVu;
using Microsoft.Extensions.DependencyInjection;

namespace CoTuong.Tests;

public class DonTaiKhoanTests : IDisposable
{
    private readonly MayChu _may = new();
    public void Dispose() => _may.Dispose();

    private async Task DangKyKhongXacThuc(string ten)
    {
        var web = _may.CreateClient();
        (await web.PostAsJsonAsync("/api/tai-khoan/dang-ky",
            new { email = ten + "@x.com", matKhau = "matkhau123", tenHienThi = ten })).EnsureSuccessStatusCode();
    }

    private List<string> CacTen()
    {
        using var phamVi = _may.Services.CreateScope();
        return phamVi.ServiceProvider.GetRequiredService<CoTuongDb>().TaiKhoan
            .Select(t => t.TenHienThi).OrderBy(t => t).ToList();
    }

    [Fact]
    public async Task Chi_xoa_tai_khoan_chua_xac_thuc_qua_24_gio()
    {
        await _may.DangNhapMoi("DaXacThuc");
        await DangKyKhongXacThuc("QuaHan");
        _may.DongHo.Advance(TimeSpan.FromHours(23));
        await DangKyKhongXacThuc("ConHan");
        var job = _may.Services.GetRequiredService<DonTaiKhoan>();

        await job.Quet();
        Assert.Equal(3, CacTen().Count); // mới 23 giờ, chưa xóa ai

        _may.DongHo.Advance(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));
        await job.Quet();
        Assert.Equal(new[] { "ConHan", "DaXacThuc" }, CacTen());
        Assert.Equal(0, await job.Quet());
    }
}
