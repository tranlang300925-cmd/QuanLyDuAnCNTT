using System.Net;
using System.Net.Http.Json;
using CoTuong.Data;
using Microsoft.Extensions.DependencyInjection;

namespace CoTuong.Tests;

public class LichSuTests : IDisposable
{
    private readonly MayChu _may = new();
    public void Dispose() => _may.Dispose();

    private void Luu(params object[] cacDong)
    {
        using var phamVi = _may.Services.CreateScope();
        var db = phamVi.ServiceProvider.GetRequiredService<CoTuongDb>();
        db.AddRange(cacDong);
        db.SaveChanges();
    }

    private static KetQuaVan Van(string tenDo, string tenDen, string? thang, int phut, string phong = "ABCDEF") => new()
    {
        MaVan = Guid.NewGuid(), MaPhong = phong, TenDo = tenDo, TenDen = tenDen, PheThang = thang,
        LyDo = "DauHang", SoNuoc = 2, CacNuocDi = "71-74 01-22", KetThucLuc = new DateTime(2026, 12, 1).AddMinutes(phut)
    };

    [Fact]
    public async Task Van_voi_nguoi_va_voi_may_deu_vao_lich_su_va_xem_lai_duoc()
    {
        var chu = await _may.DangNhapMoi("Chu");
        var khach = await _may.DangNhapMoi("Khach");
        var phong = await MayChu.Json(await chu.PostAsJsonAsync("/api/phong", new { tenPhong = "P" }));
        var maPhong = phong.GetProperty("maPhong").GetString();
        var maNguoiChoi = phong.GetProperty("maNguoiChoi").GetString();
        await khach.PostAsync($"/api/phong/{maPhong}/tham-gia", null);
        await chu.PostAsJsonAsync($"/api/van-co/{maPhong}/nuoc-di",
            new { maNguoiChoi, tuHang = 7, tuCot = 1, denHang = 7, denCot = 4 });
        (await chu.PostAsJsonAsync($"/api/van-co/{maPhong}/dau-hang", new { maNguoiChoi })).EnsureSuccessStatusCode();

        _may.DongHo.Advance(TimeSpan.FromMinutes(1));
        var vanMay = await MayChu.Json(await chu.PostAsJsonAsync("/api/van-may", new { doKho = "de", phe = "do" }));
        (await chu.PostAsync($"/api/van-may/{vanMay.GetProperty("maVan").GetString()}/dau-hang", null)).EnsureSuccessStatusCode();

        var cuaChu = (await MayChu.Json(await chu.GetAsync("/api/lich-su"))).GetProperty("cacVan");
        Assert.Equal(new[] { "May", "Nguoi" }, cuaChu.EnumerateArray().Select(v => v.GetProperty("loaiVan").GetString()));
        Assert.EndsWith("Z", cuaChu[0].GetProperty("ketThucLuc").GetString());

        var cuaKhach = Assert.Single((await MayChu.Json(await khach.GetAsync("/api/lich-su"))).GetProperty("cacVan").EnumerateArray());
        Assert.Equal("Thang", cuaKhach.GetProperty("ketQua").GetString());
        Assert.Equal("Chu", cuaKhach.GetProperty("doiThu").GetString());

        var chiTiet = await MayChu.Json(await khach.GetAsync("/api/lich-su/" + cuaKhach.GetProperty("maVan").GetString()));
        var nuoc = Assert.Single(chiTiet.GetProperty("cacNuocDi").EnumerateArray());
        Assert.Equal(("Do", 7, 1, 7, 4), (nuoc.GetProperty("phe").GetString(), nuoc.GetProperty("tuHang").GetInt32(),
            nuoc.GetProperty("tuCot").GetInt32(), nuoc.GetProperty("denHang").GetInt32(), nuoc.GetProperty("denCot").GetInt32()));
    }

    [Fact]
    public async Task Loc_va_phan_trang()
    {
        var web = await _may.DangNhapMoi("Lang");
        Luu(Enumerable.Range(0, 21).Select(i => (object)Van("Lang", "B", "Do", i)).ToArray());
        Luu(Van("B", "Lang", "Do", 100), Van("B", "Lang", null, 101), Van("Lang", "Máy (Dễ)", "Den", 102, "MAY"),
            Van("B", "C", "Do", 103));

        async Task<(int Tong, int TrongTrang)> Dem(string loc)
        {
            var kq = await MayChu.Json(await web.GetAsync("/api/lich-su?" + loc));
            return (kq.GetProperty("tongSoVan").GetInt32(), kq.GetProperty("cacVan").GetArrayLength());
        }

        Assert.Equal((24, 20), await Dem(""));
        Assert.Equal((24, 4), await Dem("trang=2"));
        Assert.Equal((24, 0), await Dem("trang=2000000000"));
        Assert.Equal((21, 20), await Dem("ketQua=thang"));
        Assert.Equal((2, 2), await Dem("ketQua=thua"));
        Assert.Equal((1, 1), await Dem("ketQua=hoa"));
        Assert.Equal((1, 1), await Dem("loaiVan=may"));
        Assert.Equal((1, 1), await Dem("ketQua=thua&loaiVan=nguoi"));
        Assert.Equal(HttpStatusCode.BadRequest, (await web.GetAsync("/api/lich-su?ketQua=abc")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await web.GetAsync("/api/lich-su?trang=0")).StatusCode);
    }

    [Fact]
    public async Task Nguoi_khac_khong_xem_duoc()
    {
        var web = await _may.DangNhapMoi("NguoiLa");
        var giaMay = await _may.DangNhapMoi("Máy (Dễ)");
        var van = Van("A", "B", "Do", 0);
        var vanMay = Van("A", "Máy (Dễ)", "Do", 0, "MAY");
        Luu(van, vanMay);

        Assert.Equal(HttpStatusCode.Forbidden, (await web.GetAsync($"/api/lich-su/{van.MaVan}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await web.GetAsync($"/api/lich-su/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _may.CreateClient().GetAsync("/api/lich-su")).StatusCode);

        // Đặt tên trùng tên máy cũng không xem được ván với máy của người khác
        Assert.Equal(HttpStatusCode.Forbidden, (await giaMay.GetAsync($"/api/lich-su/{vanMay.MaVan}")).StatusCode);
        Assert.Equal(0, (await MayChu.Json(await giaMay.GetAsync("/api/lich-su"))).GetProperty("tongSoVan").GetInt32());
    }

    [Fact]
    public async Task Tai_van_tam_dung_dung_the_co_luot_va_gio()
    {
        var web = await _may.DangNhapMoi("Lang");
        var nguoiLa = await _may.DangNhapMoi("NguoiLa");
        var van = new VanTamDung
        {
            MaVan = Guid.NewGuid(), MaPhong = "ABCDEF", TenDo = "B", TenDen = "Lang", CacNuocDi = "71-74 01-22 74-34",
            GioDoMs = 1000, GioDenMs = 2000, TamDungLuc = new DateTime(2026, 12, 1)
        };
        Luu(van);

        var trongDanhSach = Assert.Single((await MayChu.Json(await web.GetAsync("/api/van-tam-dung"))).EnumerateArray());
        Assert.Equal(3, trongDanhSach.GetProperty("soNuoc").GetInt32());

        var kq = await MayChu.Json(await web.GetAsync($"/api/van-tam-dung/{van.MaVan}"));
        Assert.Equal("Den", kq.GetProperty("luot").GetString());
        Assert.Equal(2000, kq.GetProperty("gioDenMs").GetInt64());
        Assert.Equal(31, kq.GetProperty("cacQuan").GetArrayLength()); // Pháo Đỏ đã ăn một Tốt
        Assert.Equal(HttpStatusCode.Forbidden, (await nguoiLa.GetAsync($"/api/van-tam-dung/{van.MaVan}")).StatusCode);
    }
}
