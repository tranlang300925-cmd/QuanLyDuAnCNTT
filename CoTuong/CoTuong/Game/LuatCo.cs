namespace CoTuong.Game;

public readonly record struct KetQuaKiemTra(bool HopLe, string? LyDo)
{
    public static KetQuaKiemTra Ok => new(true, null);
    public static KetQuaKiemTra Loi(string lyDo) => new(false, lyDo);
}

/// <summary>Luật cờ tướng: cách đi từng quân, chiếu tướng, hết nước đi.</summary>
public static class LuatCo
{
    public static Phe DoiPhuong(Phe phe) => phe == Phe.Do ? Phe.Den : Phe.Do;

    /// <summary>Kiểm tra một nước đi, trả về lý do nếu không hợp lệ.</summary>
    public static KetQuaKiemTra KiemTra(BanCo ban, NuocDi nuoc, Phe luot)
    {
        if (!nuoc.Tu.TrongBan || !nuoc.Den.TrongBan)
            return KetQuaKiemTra.Loi("Vị trí nằm ngoài bàn cờ");
        if (ban[nuoc.Tu] is not { } quan)
            return KetQuaKiemTra.Loi("Không có quân ở ô xuất phát");
        if (quan.Phe != luot)
            return KetQuaKiemTra.Loi("Chưa đến lượt của bên này");
        if (ban[nuoc.Den]?.Phe == luot)
            return KetQuaKiemTra.Loi("Ô đích đang có quân cùng bên");
        // Ăn được Tướng là thắng ngay, không cần xét Tướng mình
        if (AnDuocTuong(ban, nuoc, quan)) return KetQuaKiemTra.Ok;
        if (!DungCachDi(ban, nuoc, quan))
            return KetQuaKiemTra.Loi("Quân này không đi như vậy được");

        // Đi thử trên bản sao để xem Tướng mình có bị chiếu không
        var thu = ban.SaoChep();
        thu.DiChuyen(nuoc);
        return BiChieu(thu, luot)
            ? KetQuaKiemTra.Loi("Nước đi này làm Tướng của bạn bị chiếu")
            : KetQuaKiemTra.Ok;
    }

    /// <summary>
    /// Nước đúng cách đi của quân nhưng để Tướng mình bị chiếu. Người chơi được cảnh báo rồi vẫn đi được.
    /// </summary>
    public static bool ChiSaiVeHoTuong(BanCo ban, NuocDi nuoc, Phe luot)
    {
        if (!nuoc.Tu.TrongBan || !nuoc.Den.TrongBan || ban[nuoc.Tu] is not { } quan) return false;
        return quan.Phe == luot && ban[nuoc.Den]?.Phe != luot && DungCachDi(ban, nuoc, quan);
    }

    private static bool AnDuocTuong(BanCo ban, NuocDi nuoc, QuanCo quan)
    {
        if (ban[nuoc.Den] is not { Loai: LoaiQuan.Tuong }) return false;
        if (DungCachDi(ban, nuoc, quan)) return true;
        // Hai Tướng lộ mặt: Tướng bay thẳng sang ăn
        return quan.Loai == LoaiQuan.Tuong && nuoc.Tu.Cot == nuoc.Den.Cot && DemQuanGiua(ban, nuoc.Tu, nuoc.Den) == 0;
    }

    /// <summary>Tướng của phe này có đang bị chiếu (hoặc hai Tướng đối mặt) không.</summary>
    public static bool BiChieu(BanCo ban, Phe phe)
    {
        ViTri? viTriTuong = null;
        foreach (var (viTri, quan) in ban.CacQuan())
            if (quan == new QuanCo(LoaiQuan.Tuong, phe))
                viTriTuong = viTri;

        if (viTriTuong is not { } tuong) return true;

        foreach (var (viTri, quan) in ban.CacQuan())
        {
            if (quan.Phe == phe) continue;
            if (DungCachDi(ban, new(viTri, tuong), quan)) return true;

            // Lộ mặt tướng: cùng cột, giữa hai Tướng không có quân nào
            if (quan.Loai == LoaiQuan.Tuong && viTri.Cot == tuong.Cot
                && DemQuanGiua(ban, viTri, tuong) == 0) return true;
        }
        return false;
    }

    /// <summary>Tất cả nước đi hợp lệ của một phe.</summary>
    public static List<NuocDi> CacNuocHopLe(BanCo ban, Phe phe)
    {
        var ketQua = new List<NuocDi>();
        foreach (var (tu, quan) in ban.CacQuan())
        {
            if (quan.Phe != phe) continue;
            for (int h = 0; h < 10; h++)
                for (int c = 0; c < 9; c++)
                {
                    var nuoc = new NuocDi(tu, new(h, c));
                    if (KiemTra(ban, nuoc, phe).HopLe) ketQua.Add(nuoc);
                }
        }
        return ketQua;
    }

    /// <summary>Phe đến lượt mà hết nước đi thì thua, dù có đang bị chiếu hay không.</summary>
    public static bool DaThua(BanCo ban, Phe phe) => CacNuocHopLe(ban, phe).Count == 0;

    private static bool DungCachDi(BanCo ban, NuocDi nuoc, QuanCo quan)
    {
        var (tu, den) = nuoc;
        int dh = den.Hang - tu.Hang, dc = den.Cot - tu.Cot;
        int ah = Math.Abs(dh), ac = Math.Abs(dc);

        switch (quan.Loai)
        {
            case LoaiQuan.Tuong: // 1 ô ngang/dọc, trong cung
                return ah + ac == 1 && TrongCung(den, quan.Phe);

            case LoaiQuan.Si: // 1 ô chéo, trong cung
                return ah == 1 && ac == 1 && TrongCung(den, quan.Phe);

            case LoaiQuan.Tinh: // 2 ô chéo, không qua sông, không bị cản mắt
                return ah == 2 && ac == 2 && !DaQuaSong(den, quan.Phe)
                    && ban[new(tu.Hang + dh / 2, tu.Cot + dc / 2)] is null;

            case LoaiQuan.Ma: // hình chữ nhật 2x1, không bị cản chân
                if (ah == 2 && ac == 1) return ban[new(tu.Hang + dh / 2, tu.Cot)] is null;
                if (ah == 1 && ac == 2) return ban[new(tu.Hang, tu.Cot + dc / 2)] is null;
                return false;

            case LoaiQuan.Xe: // đi thẳng, không có quân cản
                return ThangHang(ah, ac) && DemQuanGiua(ban, tu, den) == 0;

            case LoaiQuan.Phao: // đi như Xe, muốn ăn phải có đúng 1 quân làm ngòi
                return ThangHang(ah, ac)
                    && DemQuanGiua(ban, tu, den) == (ban[den] is null ? 0 : 1);

            case LoaiQuan.Tot: // tiến 1 ô, qua sông thì được đi ngang, không đi lùi
                int tien = quan.Phe == Phe.Do ? -1 : 1;
                return (dh == tien && dc == 0)
                    || (dh == 0 && ac == 1 && DaQuaSong(tu, quan.Phe));

            default:
                return false;
        }
    }

    private static bool ThangHang(int ah, int ac) => (ah == 0) != (ac == 0);

    private static bool TrongCung(ViTri v, Phe phe) =>
        v.Cot is >= 3 and <= 5 && (phe == Phe.Do ? v.Hang >= 7 : v.Hang <= 2);

    private static bool DaQuaSong(ViTri v, Phe phe) =>
        phe == Phe.Do ? v.Hang <= 4 : v.Hang >= 5;

    /// <summary>Đếm số quân nằm giữa hai ô trên cùng hàng hoặc cùng cột.</summary>
    private static int DemQuanGiua(BanCo ban, ViTri a, ViTri b)
    {
        int bh = Math.Sign(b.Hang - a.Hang), bc = Math.Sign(b.Cot - a.Cot), dem = 0;
        for (var v = new ViTri(a.Hang + bh, a.Cot + bc); v != b; v = new(v.Hang + bh, v.Cot + bc))
            if (ban[v] is not null) dem++;
        return dem;
    }
}
