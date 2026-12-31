using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using CoTuong.Data;
using CoTuong.Game;
using Microsoft.Extensions.DependencyInjection;

namespace CoTuong.Tests;

public class MayTinhTests
{
    private static BanCo Ban(params (int H, int C, LoaiQuan Loai, Phe Phe)[] quan)
    {
        var ban = new BanCo();
        foreach (var q in quan) ban[new(q.H, q.C)] = new(q.Loai, q.Phe);
        return ban;
    }

    [Theory]
    [InlineData(DoKho.De)]
    [InlineData(DoKho.TrungBinh)]
    [InlineData(DoKho.Kho)]
    public void Nuoc_di_luon_hop_le_va_duoi_3_giay(DoKho doKho)
    {
        var ban = BanCo.KhoiTao();
        var luot = Phe.Do;
        for (var i = 0; i < 8; i++)
        {
            var dongHo = Stopwatch.StartNew();
            var nuoc = MayTinh.ChonNuoc(ban, luot, doKho)!.Value;
            Assert.True(dongHo.Elapsed < TimeSpan.FromSeconds(3), $"Nghĩ {dongHo.Elapsed}");
            Assert.True(LuatCo.KiemTra(ban, nuoc, luot).HopLe);
            ban.DiChuyen(nuoc);
            luot = LuatCo.DoiPhuong(luot);
        }
    }

    [Fact]
    public void Sinh_nuoc_giong_het_luat()
    {
        var ban = BanCo.KhoiTao();
        var luot = Phe.Do;
        var ngauNhien = new Random(1);
        for (var i = 0; i < 60; i++)
        {
            var theoLuat = LuatCo.CacNuocHopLe(ban, luot);
            Assert.Equal(theoLuat.ToHashSet(), MayTinh.CacNuoc(ban, luot).ToHashSet());
            if (theoLuat.Count == 0) break;
            ban.DiChuyen(theoLuat[ngauNhien.Next(theoLuat.Count)]);
            luot = LuatCo.DoiPhuong(luot);
        }
    }

    [Theory]
    [InlineData(DoKho.TrungBinh)]
    [InlineData(DoKho.Kho)]
    public void An_quan_Xe_dang_bo_ngo(DoKho doKho)
    {
        var ban = Ban((9, 4, LoaiQuan.Tuong, Phe.Do), (0, 3, LoaiQuan.Tuong, Phe.Den),
            (5, 0, LoaiQuan.Xe, Phe.Do), (5, 6, LoaiQuan.Xe, Phe.Den));
        Assert.Equal(new ViTri(5, 6), MayTinh.ChonNuoc(ban, Phe.Do, doKho)!.Value.Den);
    }

    [Fact]
    public void Thay_nuoc_chieu_bi_trong_mot_nuoc()
    {
        var ban = Ban((9, 3, LoaiQuan.Tuong, Phe.Do), (0, 4, LoaiQuan.Tuong, Phe.Den),
            (1, 8, LoaiQuan.Xe, Phe.Do), (2, 0, LoaiQuan.Xe, Phe.Do));
        var nuoc = MayTinh.ChonNuoc(ban, Phe.Do, DoKho.Kho)!.Value;
        ban.DiChuyen(nuoc);
        Assert.True(LuatCo.DaThua(ban, Phe.Den));
    }

    [Fact]
    public void Het_nuoc_thi_bao_khong_con_nuoc_di()
    {
        var ban = Ban((9, 3, LoaiQuan.Tuong, Phe.Do), (0, 4, LoaiQuan.Tuong, Phe.Den),
            (0, 8, LoaiQuan.Xe, Phe.Do), (1, 0, LoaiQuan.Xe, Phe.Do));
        Assert.Null(MayTinh.ChonNuoc(ban, Phe.Den, DoKho.Kho));
    }
}

public class VanMayApiTests : IDisposable
{
    private readonly MayChu _may = new();
    public void Dispose() => _may.Dispose();

    private static async Task<(string Ma, System.Text.Json.JsonElement Tt)> Tao(
        HttpClient web, string phe = "do", string doKho = "de")
    {
        var kq = await MayChu.Json(await web.PostAsJsonAsync("/api/van-may", new { doKho, phe, thoiGianPhut = 5 }));
        return (kq.GetProperty("maVan").GetString()!, kq.GetProperty("trangThai"));
    }

    private static object Tot => new { tuHang = 6, tuCot = 0, denHang = 5, denCot = 0 };

    [Fact]
    public async Task Di_mot_nuoc_thi_nhan_lai_nuoc_cua_may()
    {
        var web = await _may.DangNhapMoi("An Nguyen");
        var (ma, tt) = await Tao(web);
        Assert.Equal(32, tt.GetProperty("cacQuan").GetArrayLength());

        var kq = await MayChu.Json(await web.PostAsJsonAsync($"/api/van-may/{ma}/nuoc-di", Tot));
        Assert.Equal("Den", kq.GetProperty("nuocCuaMay").GetProperty("phe").GetString());
        Assert.Equal(2, kq.GetProperty("trangThai").GetProperty("soNuoc").GetInt32());

        // Hỏi quân Tướng vì máy không thể ăn nó ngay nước đầu (Mã thì có thể bị Pháo ăn)
        var goiY = await MayChu.Json(await web.GetAsync($"/api/van-may/{ma}/nuoc-hop-le?hang=9&cot=4"));
        Assert.Equal(1, goiY.GetArrayLength());
    }

    [Fact]
    public async Task Chon_Den_thi_may_di_truoc()
    {
        var web = await _may.DangNhapMoi("An Nguyen");
        var (_, tt) = await Tao(web, "den");
        Assert.Equal(1, tt.GetProperty("soNuoc").GetInt32());
        Assert.Equal("Den", tt.GetProperty("luot").GetString());
    }

    [Fact]
    public async Task Nuoc_sai_luat_bi_tu_choi_va_ban_khong_doi()
    {
        var web = await _may.DangNhapMoi("An Nguyen");
        var (ma, _) = await Tao(web);
        var r = await web.PostAsJsonAsync($"/api/van-may/{ma}/nuoc-di", new { tuHang = 6, tuCot = 0, denHang = 6, denCot = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var xem = await MayChu.Json(await web.GetAsync($"/api/van-may/{ma}"));
        Assert.Equal(0, xem.GetProperty("trangThai").GetProperty("soNuoc").GetInt32());
    }

    [Fact]
    public async Task Nguoi_khac_va_nguoi_chua_dang_nhap_khong_vao_duoc()
    {
        var (ma, _) = await Tao(await _may.DangNhapMoi("Chu Van"));
        var la = await _may.DangNhapMoi("Nguoi La");
        Assert.Equal(HttpStatusCode.NotFound, (await la.PostAsJsonAsync($"/api/van-may/{ma}/nuoc-di", Tot)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _may.CreateClient().GetAsync($"/api/van-may/{ma}")).StatusCode);
    }

    [Fact]
    public async Task Van_2_phut_va_may_di_truoc_tra_ve_the_co_truoc_do()
    {
        var web = await _may.DangNhapMoi("An Nguyen");
        var kq = await MayChu.Json(await web.PostAsJsonAsync("/api/van-may", new { doKho = "de", phe = "den", thoiGianPhut = 2 }));
        Assert.Equal(120_000, kq.GetProperty("truocKhiMayDi").GetProperty("gioDoMs").GetInt64());
        Assert.Equal(0, kq.GetProperty("truocKhiMayDi").GetProperty("soNuoc").GetInt32());
    }

    [Theory]
    [InlineData("sieu", "do", 5)]
    [InlineData("de", "xanh", 5)]
    [InlineData("de", "do", 7)]
    public async Task Tham_so_sai_bi_tu_choi(string doKho, string phe, int thoiGianPhut)
    {
        var web = await _may.DangNhapMoi("An Nguyen");
        var r = await web.PostAsJsonAsync("/api/van-may", new { doKho, phe, thoiGianPhut });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Dau_hang_thi_van_duoc_luu()
    {
        var web = await _may.DangNhapMoi("An Nguyen");
        var (ma, _) = await Tao(web);
        (await web.PostAsync($"/api/van-may/{ma}/dau-hang", null)).EnsureSuccessStatusCode();

        using var phamVi = _may.Services.CreateScope();
        var kq = Assert.Single(phamVi.ServiceProvider.GetRequiredService<CoTuongDb>().KetQuaVan);
        Assert.Equal(("MAY", "Den", "Máy (Dễ)"), (kq.MaPhong, kq.PheThang, kq.TenDen));
    }
}
