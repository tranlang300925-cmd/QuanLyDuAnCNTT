using System.Net.Http.Json;
using CoTuong.Data;
using CoTuong.Game;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace CoTuong.Tests;

public class KetThucTests
{
    [Fact]
    public void Dau_hang_thi_thua_va_khoa_ban_co()
    {
        var v = new VanThu();
        Assert.Null(v.Van.DauHang(v.Do));
        Assert.Equal("Den", v.Van.TrangThai().PheThang);
        Assert.Equal("Ván cờ đã kết thúc", v.Di(v.Do, 6, 0, 5, 0).Loi);
    }

    [Fact]
    public void Hoa_can_ca_hai_dong_y()
    {
        var v = new VanThu();
        v.Van.XinHoa(v.Do);
        Assert.NotNull(v.Van.TraLoiHoa(v.Do, true)); // không tự đồng ý được
        Assert.Null(v.Van.TraLoiHoa(v.Den, false));
        Assert.False(v.Van.TrangThai().KetThuc);

        v.Van.XinHoa(v.Den);
        v.Van.TraLoiHoa(v.Do, true);
        var tt = v.Van.TrangThai();
        Assert.True(tt.KetThuc);
        Assert.Null(tt.PheThang);
        Assert.Equal("HoaThoaThuan", tt.LyDoKetThuc);
    }

    [Fact]
    public void Mat_ket_noi_qua_60_giay_thi_thua_vao_lai_kip_thi_choi_tiep()
    {
        var v = new VanThu();
        v.Van.KetNoi(Phe.Do);
        v.Van.KetNoi(Phe.Den);

        Assert.True(v.Van.NgatKetNoi(Phe.Den));
        v.DongHo.Advance(TimeSpan.FromSeconds(59));
        Assert.False(v.Van.KiemTraXuThua());
        Assert.True(v.Van.KetNoi(Phe.Den));

        v.Van.NgatKetNoi(Phe.Den);
        v.DongHo.Advance(TimeSpan.FromSeconds(60));
        Assert.True(v.Van.KiemTraXuThua());
        Assert.Equal("Do", v.Van.TrangThai().PheThang);
        Assert.Equal("MatKetNoi", v.Van.TrangThai().LyDoKetThuc);
    }

    [Fact]
    public void Mo_hai_tab_dong_mot_tab_thi_van_con_ket_noi()
    {
        var v = new VanThu();
        v.Van.KetNoi(Phe.Do);
        v.Van.KetNoi(Phe.Do);
        Assert.False(v.Van.NgatKetNoi(Phe.Do));
    }

    [Fact]
    public void Van_moi_can_ca_hai_va_dat_lai_ban()
    {
        var v = new VanThu();
        v.Di(v.Do, 6, 0, 5, 0);
        v.Van.DauHang(v.Den);
        Assert.False(v.Van.XinVanMoi(v.Do).BatDau);
        Assert.True(v.Van.XinVanMoi(v.Den).BatDau);
        var tt = v.Van.TrangThai();
        Assert.False(tt.KetThuc);
        Assert.Equal(0, tt.SoNuoc);
        Assert.Equal(32, tt.CacQuan.Count);
    }

    [Fact]
    public async Task Ket_qua_duoc_luu_mot_lan_va_ngat_ket_noi_duoc_bao_cho_doi_thu()
    {
        using var may = new MayChu();
        var chu = await may.DangNhapMoi("Chu");
        var khach = await may.DangNhapMoi("Khach");
        var phong = await MayChu.Json(await chu.PostAsJsonAsync("/api/phong", new { tenPhong = "P" }));
        var maPhong = phong.GetProperty("maPhong").GetString()!;
        var maDo = phong.GetProperty("maNguoiChoi").GetString()!;
        var vao = await MayChu.Json(await khach.PostAsync($"/api/phong/{maPhong}/tham-gia", null));

        await using var hubChu = Hub(may, chu);
        await using var hubKhach = Hub(may, khach);
        var baoMat = new TaskCompletionSource<string>();
        hubChu.On<string, int>("DoiThuMatKetNoi", (phe, _) => baoMat.TrySetResult(phe));
        await hubChu.StartAsync();
        await hubKhach.StartAsync();
        await hubChu.InvokeAsync<object>("VaoPhong", maPhong, maDo);
        await hubKhach.InvokeAsync<object>("VaoPhong", maPhong, vao.GetProperty("maNguoiChoi").GetString());

        await hubKhach.StopAsync();
        Assert.Equal("Den", await baoMat.Task.WaitAsync(TimeSpan.FromSeconds(5)));

        (await chu.PostAsJsonAsync($"/api/van-co/{maPhong}/dau-hang", new { maNguoiChoi = maDo })).EnsureSuccessStatusCode();
        await chu.PostAsJsonAsync($"/api/van-co/{maPhong}/dau-hang", new { maNguoiChoi = maDo });

        using var phamVi = may.Services.CreateScope();
        var kq = Assert.Single(phamVi.ServiceProvider.GetRequiredService<CoTuongDb>().KetQuaVan);
        Assert.Equal(("Den", "DauHang", "Chu", "Khach"), (kq.PheThang, kq.LyDo, kq.TenDo, kq.TenDen));
    }

    private static HubConnection Hub(MayChu may, HttpClient web) =>
        new HubConnectionBuilder().WithUrl(new Uri(may.Server.BaseAddress, "hub/van-co"), o =>
        {
            o.Transports = HttpTransportType.LongPolling; // server test không mở cổng thật
            o.HttpMessageHandlerFactory = _ => may.Server.CreateHandler();
            o.AccessTokenProvider = () => Task.FromResult<string?>(web.DefaultRequestHeaders.Authorization!.Parameter);
        }).Build();
}
