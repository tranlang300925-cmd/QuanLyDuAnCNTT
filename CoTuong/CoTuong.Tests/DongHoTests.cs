namespace CoTuong.Tests;

public class DongHoTests
{
    private static readonly long Phut = 60_000;

    [Fact]
    public void Chi_tru_gio_ben_dang_toi_luot_va_khong_cong_them()
    {
        var v = new VanThu(5);
        v.DongHo.Advance(TimeSpan.FromMinutes(1));
        v.Di(v.Do, 6, 0, 5, 0);
        v.DongHo.Advance(TimeSpan.FromMinutes(2));

        var tt = v.Van.TrangThai();
        Assert.Equal(4 * Phut, tt.GioDoMs);
        Assert.Equal(3 * Phut, tt.GioDenMs);
    }

    [Fact]
    public void Het_gio_la_thua_va_dong_ho_dung()
    {
        var v = new VanThu(5);
        v.DongHo.Advance(TimeSpan.FromMinutes(6));

        Assert.True(v.Van.KiemTraHetGio());
        Assert.False(v.Van.KiemTraHetGio()); // chỉ báo một lần
        v.DongHo.Advance(TimeSpan.FromMinutes(1));
        var tt = v.Van.TrangThai();
        Assert.Equal("Den", tt.PheThang);
        Assert.Equal(0, tt.GioDoMs);
        Assert.Equal(5 * Phut, tt.GioDenMs);
    }

    [Fact]
    public void Nuoc_gui_toi_sau_khi_het_gio_bi_tu_choi()
    {
        var v = new VanThu(5);
        v.DongHo.Advance(TimeSpan.FromMinutes(5));
        var (nuoc, loi) = v.Di(v.Do, 6, 0, 5, 0);
        Assert.Null(nuoc);
        Assert.Equal("Ván cờ đã kết thúc", loi);
    }
}
