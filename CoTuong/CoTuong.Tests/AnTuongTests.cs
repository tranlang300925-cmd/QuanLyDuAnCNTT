using System.Net.Http.Json;
using CoTuong.Game;
using Microsoft.Extensions.Time.Testing;

namespace CoTuong.Tests;

public class AnTuongTests
{
    private static BanCo Ban(params (int Hang, int Cot, LoaiQuan Loai, Phe Phe)[] cacQuan)
    {
        var ban = new BanCo();
        foreach (var q in cacQuan) ban[new(q.Hang, q.Cot)] = new(q.Loai, q.Phe);
        return ban;
    }

    private static NuocDi Nuoc(int a, int b, int c, int d) => new(new(a, b), new(c, d));

    [Fact]
    public void Khong_duoc_chieu_tuong_3_lan_lien_tiep()
    {
        var van = new VanCo(new FakeTimeProvider(), null, Ban(
            (9, 3, LoaiQuan.Tuong, Phe.Do), (0, 4, LoaiQuan.Tuong, Phe.Den), (5, 0, LoaiQuan.Xe, Phe.Do)));
        var (maDo, _) = van.ThamGia("Do")!.Value;
        var (maDen, _) = van.ThamGia("Den")!.Value;

        Assert.True(van.Di(maDo, Nuoc(5, 0, 5, 4)).Nuoc!.BiChieu);
        Assert.NotNull(van.Di(maDen, Nuoc(0, 4, 0, 5)).Nuoc);
        Assert.True(van.Di(maDo, Nuoc(5, 4, 5, 5)).Nuoc!.BiChieu);
        Assert.NotNull(van.Di(maDen, Nuoc(0, 5, 0, 4)).Nuoc);

        Assert.Contains(Nuoc(5, 5, 5, 4), van.NuocCam(Phe.Do));
        Assert.DoesNotContain(new ViTri(5, 4), van.NuocHopLe(maDo, new(5, 5)));
        Assert.Contains("3 lần", van.Di(maDo, Nuoc(5, 5, 5, 4)).Loi);

        // Đi một nước không chiếu thì được tính lại từ đầu
        Assert.NotNull(van.Di(maDo, Nuoc(5, 5, 5, 0)).Nuoc);
        Assert.Empty(van.NuocCam(Phe.Do));
    }

    [Fact]
    public void Canh_bao_mot_lan_roi_cho_di_va_bi_an_Tuong_thi_thua()
    {
        var van = new VanCo(new FakeTimeProvider(), null, Ban(
            (9, 3, LoaiQuan.Tuong, Phe.Do), (0, 5, LoaiQuan.Tuong, Phe.Den), (1, 4, LoaiQuan.Xe, Phe.Den)));
        var (maDo, _) = van.ThamGia("Do")!.Value;
        var (maDen, _) = van.ThamGia("Den")!.Value;

        var lan1 = van.Di(maDo, Nuoc(9, 3, 9, 4));
        Assert.Null(lan1.Nuoc);
        Assert.Contains("bị chiếu", lan1.Loi);
        Assert.NotNull(van.Di(maDo, Nuoc(9, 3, 9, 4)).Nuoc);

        Assert.NotNull(van.Di(maDen, Nuoc(1, 4, 9, 4)).Nuoc);
        var tt = van.TrangThai();
        Assert.True(tt.KetThuc);
        Assert.Equal("Den", tt.PheThang);
        Assert.Equal("AnTuong", tt.LyDoKetThuc);
    }

    [Fact]
    public void Lo_mat_Tuong_thi_Tuong_kia_bay_sang_an_duoc()
    {
        var ban = Ban((9, 4, LoaiQuan.Tuong, Phe.Do), (0, 4, LoaiQuan.Tuong, Phe.Den));
        Assert.True(LuatCo.KiemTra(ban, Nuoc(9, 4, 0, 4), Phe.Do).HopLe);
        Assert.Contains(Nuoc(9, 4, 0, 4), MayTinh.CacNuoc(ban, Phe.Do));
    }

    [Fact]
    public void May_muc_de_van_an_Tuong_khi_an_duoc()
    {
        var ban = Ban((9, 3, LoaiQuan.Tuong, Phe.Do), (0, 5, LoaiQuan.Tuong, Phe.Den), (1, 3, LoaiQuan.Xe, Phe.Den));
        for (var i = 0; i < 20; i++)
            Assert.Equal(Nuoc(1, 3, 9, 3), MayTinh.ChonNuoc(ban, Phe.Den, DoKho.De));
    }

    [Fact]
    public async Task Goi_y_nuoc_di_va_bao_doi_thu_dang_cho_van_moi()
    {
        using var may = new MayChu();
        var chu = await may.DangNhapMoi("Chu Phong");
        var khach = await may.DangNhapMoi("Khach");
        var ve = await MayChu.Json(await chu.PostAsJsonAsync("/api/phong", new { tenPhong = "P" }));
        var ma = ve.GetProperty("maPhong").GetString();
        var maDo = ve.GetProperty("maNguoiChoi").GetString();
        var veKhach = await MayChu.Json(await khach.PostAsync($"/api/phong/{ma}/tham-gia", null));
        var maDen = veKhach.GetProperty("maNguoiChoi").GetString();

        async Task<int> SoGoiY(HttpClient web, string? maNguoi) => (await MayChu.Json(
            await web.GetAsync($"/api/van-co/{ma}/nuoc-hop-le?maNguoiChoi={maNguoi}&hang=9&cot=1"))).GetArrayLength();
        Assert.Equal(2, await SoGoiY(chu, maDo));
        Assert.Equal(0, await SoGoiY(khach, maDen)); // chưa tới lượt Đen

        await khach.PostAsJsonAsync($"/api/van-co/{ma}/dau-hang", new { maNguoiChoi = maDen });
        await khach.PostAsJsonAsync($"/api/van-co/{ma}/van-moi", new { maNguoiChoi = maDen });
        var xem = await MayChu.Json(await chu.PostAsJsonAsync($"/api/van-co/{ma}/van-moi", new { maNguoiChoi = maDo }));
        Assert.True(xem.GetProperty("batDau").GetBoolean());
    }
}
