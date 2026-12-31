using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CoTuong.Tests;

public class PhongTests : IDisposable
{
    private readonly MayChu _may = new();
    public void Dispose() => _may.Dispose();

    private static Task<HttpResponseMessage> Tao(HttpClient web, string? mauQuan = null) =>
        web.PostAsJsonAsync("/api/phong", new { tenPhong = "P", thoiGianGiay = 50, mauQuan });

    private static async Task<string> MaPhong(HttpResponseMessage r) =>
        (await MayChu.Json(r)).GetProperty("maPhong").GetString()!;

    private static Task<HttpResponseMessage> Vao(HttpClient web, string ma) =>
        web.PostAsync($"/api/phong/{ma}/tham-gia", null);

    [Theory]
    [InlineData(50, HttpStatusCode.OK)]
    [InlineData(60, HttpStatusCode.OK)]
    [InlineData(300, HttpStatusCode.OK)]
    [InlineData(600, HttpStatusCode.BadRequest)]
    public async Task Chi_nhan_50_giay_1_phut_5_phut(int thoiGianGiay, HttpStatusCode mongDoi)
    {
        var web = await _may.DangNhapMoi("An Nguyen");
        var r = await web.PostAsJsonAsync("/api/phong", new { tenPhong = "P", thoiGianGiay });
        Assert.Equal(mongDoi, r.StatusCode);
    }

    [Fact]
    public async Task Chon_mau_quan_va_danh_sach_co_chu_phong_thoi_gian()
    {
        var chu = await _may.DangNhapMoi("Chu Phong");
        var khach = await _may.DangNhapMoi("Khach");
        var ve = await MayChu.Json(await Tao(chu, "den"));
        Assert.Equal("Den", ve.GetProperty("phe").GetString());

        var p = (await MayChu.Json(await khach.GetAsync("/api/phong")))[0];
        Assert.Equal("Chu Phong", p.GetProperty("chuPhong").GetString());
        Assert.Equal(50, p.GetProperty("thoiGianGiay").GetInt32());
        Assert.Equal("DangCho", p.GetProperty("trangThai").GetString());

        var veKhach = await MayChu.Json(await Vao(khach, ve.GetProperty("maPhong").GetString()!));
        Assert.Equal("Do", veKhach.GetProperty("phe").GetString());
    }

    [Fact]
    public async Task Moi_nguoi_chi_o_mot_phong_va_vao_lai_nhan_ve_cu()
    {
        var chu = await _may.DangNhapMoi("Chu Phong");
        var ma = await MaPhong(await Tao(chu));
        Assert.Equal(HttpStatusCode.Conflict, (await Tao(chu)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Vao(chu, ma)).StatusCode);

        var khac = await _may.DangNhapMoi("Nguoi Khac");
        var ma2 = await MaPhong(await Tao(khac));
        Assert.Equal(HttpStatusCode.Conflict, (await Vao(khac, ma)).StatusCode);

        await khac.PostAsync($"/api/phong/{ma2}/roi", null);
        Assert.Equal(HttpStatusCode.OK, (await Vao(khac, ma)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Vao(await _may.DangNhapMoi("Thu Ba"), ma)).StatusCode);
    }

    [Fact]
    public async Task Roi_phong_cho_thi_dong_roi_giua_van_thi_thua()
    {
        var chu = await _may.DangNhapMoi("Chu Phong");
        var khach = await _may.DangNhapMoi("Khach");
        var trong = await MaPhong(await Tao(chu));
        await chu.PostAsync($"/api/phong/{trong}/roi", null);
        Assert.Equal(HttpStatusCode.NotFound, (await chu.GetAsync($"/api/phong/{trong}")).StatusCode);

        var ma = await MaPhong(await Tao(chu));
        await Vao(khach, ma);
        await khach.PostAsync($"/api/phong/{ma}/roi", null);
        var p = await MayChu.Json(await chu.GetAsync($"/api/phong/{ma}"));
        Assert.Equal("DaKetThuc", p.GetProperty("trangThai").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await chu.GetAsync("/api/phong/cua-toi")).StatusCode);
    }

    [Fact]
    public async Task Moi_ban_theo_ten_dong_y_thi_vao_phong()
    {
        var chu = await _may.DangNhapMoi("Chu Phong");
        var ban = await _may.DangNhapMoi("Bạn Thân");
        var ma = await MaPhong(await Tao(chu));

        Task<HttpResponseMessage> Moi(string ten) => chu.PostAsJsonAsync("/api/loi-moi", new { maPhong = ma, tenBan = ten });
        Assert.Equal(HttpStatusCode.BadRequest, (await Moi("Chu Phong")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Moi("Không Có")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Moi("bạn thân")).StatusCode);

        var ds = await MayChu.Json(await ban.GetAsync("/api/loi-moi"));
        var url = $"/api/loi-moi/{ds[0].GetProperty("id").GetString()}/tra-loi";
        Assert.Equal(HttpStatusCode.OK, (await ban.PostAsJsonAsync(url, new { dongY = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ban.PostAsJsonAsync(url, new { dongY = true })).StatusCode);
        Assert.Equal(ma, (await MayChu.Json(await ban.GetAsync("/api/phong/cua-toi"))).GetProperty("maPhong").GetString());
    }

    [Fact]
    public async Task Loi_moi_het_han_sau_5_phut()
    {
        var chu = await _may.DangNhapMoi("Chu Phong");
        var ban = await _may.DangNhapMoi("Ban Than");
        var ma = await MaPhong(await Tao(chu));
        await chu.PostAsJsonAsync("/api/loi-moi", new { maPhong = ma, tenBan = "Ban Than" });
        _may.DongHo.Advance(TimeSpan.FromMinutes(6));
        Assert.Equal(0, (await MayChu.Json(await ban.GetAsync("/api/loi-moi"))).GetArrayLength());
    }

    [Fact]
    public async Task Chat_chi_cho_nguoi_trong_phong_va_co_gioi_han()
    {
        var chu = await _may.DangNhapMoi("Chu Phong");
        var khach = await _may.DangNhapMoi("Khach");
        var la = await _may.DangNhapMoi("Nguoi La");
        var ma = await MaPhong(await Tao(chu));
        await Vao(khach, ma);
        Task<HttpResponseMessage> Gui(HttpClient web, string noiDung) =>
            web.PostAsJsonAsync($"/api/chat/{ma}", new { noiDung });

        Assert.Equal(HttpStatusCode.Forbidden, (await Gui(la, "hi")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await la.GetAsync($"/api/chat/{ma}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Gui(chu, "   ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Gui(chu, new string('a', 501))).StatusCode);

        for (var i = 0; i < 5; i++) Assert.Equal(HttpStatusCode.OK, (await Gui(chu, $"<b>{i}</b>")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Gui(chu, "nữa")).StatusCode);
        _may.DongHo.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(HttpStatusCode.OK, (await Gui(chu, "nữa")).StatusCode);

        var lichSu = await MayChu.Json(await khach.GetAsync($"/api/chat/{ma}"));
        Assert.Equal(6, lichSu.GetArrayLength());
        Assert.Equal("<b>0</b>", lichSu[0].GetProperty("noiDung").GetString()); // giữ nguyên chữ, giao diện lo hiển thị
    }
}
