using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoTuong.Data;
using CoTuong.DichVu;
using Microsoft.Extensions.DependencyInjection;

namespace CoTuong.Tests;

public class TamDungTests : IDisposable
{
    private readonly MayChu _may = new();
    public void Dispose() => _may.Dispose();

    private T TrongDb<T>(Func<CoTuongDb, T> lam)
    {
        using var phamVi = _may.Services.CreateScope();
        return lam(phamVi.ServiceProvider.GetRequiredService<CoTuongDb>());
    }

    private async Task<(HttpClient Chu, HttpClient Khach, string Phong, string MaChu, string MaKhach)> VaoVan()
    {
        var chu = await _may.DangNhapMoi("Chu");
        var khach = await _may.DangNhapMoi("Khach");
        var phong = await MayChu.Json(await chu.PostAsJsonAsync("/api/phong", new { tenPhong = "P" }));
        var maPhong = phong.GetProperty("maPhong").GetString()!;
        var ve = await MayChu.Json(await khach.PostAsync($"/api/phong/{maPhong}/tham-gia", null));
        return (chu, khach, maPhong, phong.GetProperty("maNguoiChoi").GetString()!, ve.GetProperty("maNguoiChoi").GetString()!);
    }

    private static Task<HttpResponseMessage> Di(HttpClient web, string phong, string ma, int tuHang, int tuCot, int denHang, int denCot) =>
        web.PostAsJsonAsync($"/api/van-co/{phong}/nuoc-di", new { maNguoiChoi = ma, tuHang, tuCot, denHang, denCot });

    [Fact]
    public async Task Hai_ben_dong_y_tam_dung_roi_choi_tiep_dung_the_co()
    {
        var (chu, khach, phong, maChu, maKhach) = await VaoVan();
        (await Di(chu, phong, maChu, 7, 1, 7, 4)).EnsureSuccessStatusCode();
        (await chu.PostAsJsonAsync($"/api/van-co/{phong}/xin-tam-dung", new { maNguoiChoi = maChu })).EnsureSuccessStatusCode();

        // Người xin không tự đồng ý được
        var tuDongY = await chu.PostAsJsonAsync($"/api/van-co/{phong}/tra-loi-tam-dung", new { maNguoiChoi = maChu, dongY = true });
        Assert.Equal(HttpStatusCode.BadRequest, tuDongY.StatusCode);
        (await khach.PostAsJsonAsync($"/api/van-co/{phong}/tra-loi-tam-dung", new { maNguoiChoi = maKhach, dongY = true }))
            .EnsureSuccessStatusCode();

        var luu = TrongDb(db => db.VanTamDung.Single());
        Assert.Equal("71-74", luu.CacNuocDi);
        Assert.Equal(0, TrongDb(db => db.KetQuaVan.Count() + db.VanDangChoi.Count())); // chưa phải ván đã xong
        var vanMoi = await chu.PostAsJsonAsync($"/api/van-co/{phong}/van-moi", new { maNguoiChoi = maChu });
        Assert.Equal(HttpStatusCode.BadRequest, vanMoi.StatusCode);

        // Người khác không chơi tiếp được
        var nguoiLa = await _may.DangNhapMoi("NguoiLa");
        Assert.Equal(HttpStatusCode.Forbidden, (await nguoiLa.PostAsync($"/api/van-tam-dung/{luu.MaVan}/choi-tiep", null)).StatusCode);

        var veKhach = await MayChu.Json(await khach.PostAsync($"/api/van-tam-dung/{luu.MaVan}/choi-tiep", null));
        var phongMoi = veKhach.GetProperty("maPhong").GetString()!;
        Assert.Equal("Den", veKhach.GetProperty("phe").GetString()); // vẫn màu cũ dù vào trước
        Assert.Equal(HttpStatusCode.Conflict, (await nguoiLa.PostAsync($"/api/phong/{phongMoi}/tham-gia", null)).StatusCode);

        var loiMoi = (await MayChu.Json(await chu.GetAsync("/api/loi-moi")))[0];
        var veChu = await MayChu.Json(await chu.PostAsJsonAsync(
            $"/api/loi-moi/{loiMoi.GetProperty("id").GetString()}/tra-loi", new { dongY = true }));
        Assert.Equal("Do", veChu.GetProperty("phe").GetString());

        var ban = (await MayChu.Json(await chu.GetAsync($"/api/van-co/{phongMoi}")));
        Assert.Equal("Den", ban.GetProperty("trangThai").GetProperty("luot").GetString());
        Assert.Equal(1, ban.GetProperty("cacNuocDi").GetArrayLength());

        // Đi tiếp rồi đầu hàng: vẫn là một ván, không còn dòng tạm dừng
        (await Di(khach, phongMoi, veKhach.GetProperty("maNguoiChoi").GetString()!, 0, 1, 2, 2)).EnsureSuccessStatusCode();
        (await chu.PostAsJsonAsync($"/api/van-co/{phongMoi}/dau-hang",
            new { maNguoiChoi = veChu.GetProperty("maNguoiChoi").GetString() })).EnsureSuccessStatusCode();
        var xong = TrongDb(db => db.KetQuaVan.Single());
        Assert.Equal((luu.MaVan, "71-74 01-22"), (xong.MaVan, xong.CacNuocDi));
        Assert.Equal(0, TrongDb(db => db.VanTamDung.Count() + db.VanDangChoi.Count()));
    }

    [Fact]
    public async Task Tu_luu_tung_nuoc_va_server_tat_thi_thanh_van_tam_dung()
    {
        var (chu, khach, phong, maChu, maKhach) = await VaoVan();
        var trongTai = _may.Services.GetRequiredService<TrongTai>();
        (await Di(chu, phong, maChu, 7, 1, 7, 4)).EnsureSuccessStatusCode();
        await trongTai.Quet();
        (await Di(khach, phong, maKhach, 0, 1, 2, 2)).EnsureSuccessStatusCode();
        await trongTai.Quet();
        Assert.Equal("71-74 01-22", TrongDb(db => db.VanDangChoi.Single()).CacNuocDi);

        await trongTai.KhoiPhucVanBiNgat();
        Assert.Equal("71-74 01-22", TrongDb(db => db.VanTamDung.Single()).CacNuocDi);
        Assert.Equal(0, TrongDb(db => db.VanDangChoi.Count()));
    }

    [Fact]
    public async Task Tam_dung_van_voi_may_va_choi_tiep()
    {
        var web = await _may.DangNhapMoi("Chu");
        var van = await MayChu.Json(await web.PostAsJsonAsync("/api/van-may", new { doKho = "de", phe = "do" }));
        var ma = van.GetProperty("maVan").GetString();
        (await web.PostAsJsonAsync($"/api/van-may/{ma}/nuoc-di", new { tuHang = 7, tuCot = 1, denHang = 7, denCot = 4 }))
            .EnsureSuccessStatusCode();
        (await web.PostAsync($"/api/van-may/{ma}/tam-dung", null)).EnsureSuccessStatusCode();
        var luu = TrongDb(db => db.VanTamDung.Single());

        var tiep = await MayChu.Json(await web.PostAsync($"/api/van-may/tiep-tuc/{luu.MaVan}", null));
        Assert.Equal("De", tiep.GetProperty("doKho").GetString());
        Assert.Equal("Do", tiep.GetProperty("trangThai").GetProperty("luot").GetString());
        Assert.Equal(2, tiep.GetProperty("trangThai").GetProperty("soNuoc").GetInt32());
        // Bấm lại lần nữa vẫn là ván đang mở
        var lai = await MayChu.Json(await web.PostAsync($"/api/van-may/tiep-tuc/{luu.MaVan}", null));
        Assert.Equal(tiep.GetProperty("maVan").GetString(), lai.GetProperty("maVan").GetString());

        var nguoiLa = await _may.DangNhapMoi("NguoiLa");
        Assert.Equal(HttpStatusCode.NotFound, (await nguoiLa.PostAsync($"/api/van-may/tiep-tuc/{luu.MaVan}", null)).StatusCode);
    }

    [Fact]
    public async Task Job_chi_xoa_van_ket_thuc_qua_90_ngay_cung_chat()
    {
        var web = await _may.DangNhapMoi("Chu");
        var bayGio = _may.DongHo.GetUtcNow().UtcDateTime;
        KetQuaVan Van(int ngayTruoc) => new()
        {
            MaVan = Guid.NewGuid(), MaPhong = "ABCDEF", TenDo = "Chu", TenDen = "B", LyDo = "DauHang",
            CacNuocDi = "", KetThucLuc = bayGio.AddDays(-ngayTruoc)
        };
        TinNhan Chat(Guid maVan) => new()
        {
            MaPhong = "ABCDEF", MaVan = maVan, NguoiGui = "Chu", NoiDung = "hi", GuiLuc = bayGio.AddDays(-91)
        };
        var cu = Enumerable.Range(0, 101).Select(_ => Van(91)).ToList(); // hơn một nhóm xóa
        var moi = Van(89);
        var tamDung = new VanTamDung
        {
            MaVan = Guid.NewGuid(), MaPhong = "ABCDEF", TenDo = "Chu", TenDen = "B", CacNuocDi = "",
            TamDungLuc = bayGio.AddDays(-200)
        };
        TrongDb(db =>
        {
            db.AddRange(cu);
            db.AddRange(moi, tamDung, Chat(cu[0].MaVan), Chat(moi.MaVan), Chat(tamDung.MaVan));
            return db.SaveChanges();
        });

        // Chưa chạy job thì danh sách cũng đã không hiện ván quá hạn
        Assert.Equal(1, (await MayChu.Json(await web.GetAsync("/api/lich-su"))).GetProperty("tongSoVan").GetInt32());

        var job = _may.Services.GetRequiredService<DonVanCu>();
        await job.Quet();
        Assert.Equal(moi.MaVan, TrongDb(db => db.KetQuaVan.Single()).MaVan);
        Assert.Equal(1, TrongDb(db => db.VanTamDung.Count()));
        Assert.Equal(new[] { moi.MaVan, tamDung.MaVan }.Order(),
            TrongDb(db => db.TinNhan.Select(t => t.MaVan).ToList()).Order());
        Assert.Equal(0, await job.Quet());
    }
}
