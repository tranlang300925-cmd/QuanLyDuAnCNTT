using System.Diagnostics;

namespace CoTuong.Game;

public enum DoKho { De, TrungBinh, Kho }

/// <summary>Máy chọn nước đi: tìm kiếm negamax có cắt tỉa alpha-beta, đào sâu dần trong giới hạn thời gian.</summary>
public static class MayTinh
{
    private const int DiemChieuBi = 1_000_000;

    private static readonly (int, int)[] Thang = [(1, 0), (-1, 0), (0, 1), (0, -1)];
    private static readonly (int, int)[] Cheo = [(1, 1), (1, -1), (-1, 1), (-1, -1)];
    private static readonly (int, int)[] Voi = [(2, 2), (2, -2), (-2, 2), (-2, -2)];
    private static readonly (int, int)[] Ngua = [(2, 1), (2, -1), (-2, 1), (-2, -1), (1, 2), (1, -2), (-1, 2), (-1, -2)];

    private sealed class HetGioNghi : Exception;

    public static TimeSpan ThoiGianNghi(DoKho doKho) => doKho switch
    {
        DoKho.Kho => TimeSpan.FromSeconds(2),
        DoKho.TrungBinh => TimeSpan.FromSeconds(1),
        _ => TimeSpan.FromMilliseconds(300)
    };

    /// <summary>Trả về null nếu bên này không còn nước đi nào.</summary>
    public static NuocDi? ChonNuoc(BanCo ban, Phe phe, DoKho doKho, TimeSpan? gioiHan = null, Random? ngauNhien = null,
        IReadOnlySet<NuocDi>? cam = null)
    {
        ngauNhien ??= Random.Shared;
        var cacNuoc = CacNuoc(ban, phe).Where(n => cam?.Contains(n) != true).ToArray();
        if (cacNuoc.Length == 0) return null;
        // Ăn được Tướng thì ăn luôn, kể cả mức Dễ
        foreach (var n in cacNuoc)
            if (ban[n.Den] is { Loai: LoaiQuan.Tuong }) return n;
        ngauNhien.Shuffle(cacNuoc); // để hai ván không giống hệt nhau

        // Dễ: thỉnh thoảng đi bừa, còn lại chỉ nhìn đúng một nước
        if (doKho == DoKho.De && ngauNhien.Next(100) < 40) return cacNuoc[0];

        var doSauToiDa = doKho switch { DoKho.De => 1, DoKho.TrungBinh => 2, _ => 8 };
        var dongHo = Stopwatch.StartNew();
        var han = gioiHan ?? ThoiGianNghi(doKho);
        var thuTu = SapXep(ban, cacNuoc).ToList();
        var totNhat = thuTu[0];

        for (var doSau = 1; doSau <= doSauToiDa; doSau++)
        {
            try
            {
                var alpha = -DiemChieuBi * 2;
                var chon = thuTu[0];
                foreach (var nuoc in thuTu)
                {
                    var diem = -Tim(Thu(ban, nuoc), LuatCo.DoiPhuong(phe), doSau - 1, -DiemChieuBi * 2, -alpha, 1,
                        doKho != DoKho.De, dongHo, doSau == 1 ? TimeSpan.MaxValue : han);
                    if (diem > alpha) (alpha, chon) = (diem, nuoc);
                }
                totNhat = chon;
                thuTu.Remove(chon);
                thuTu.Insert(0, chon); // lần đào sâu sau xét nước hay nhất trước
                if (alpha >= DiemChieuBi - 100 || dongHo.Elapsed > han / 2) break;
            }
            catch (HetGioNghi) { break; } // dùng kết quả của độ sâu đã tính xong
        }
        return totNhat;
    }

    /// <summary>Mọi nước đi hợp lệ. Chỉ thử các ô quân đó có thể tới, luật vẫn do LuatCo quyết định.</summary>
    public static IEnumerable<NuocDi> CacNuoc(BanCo ban, Phe phe)
    {
        foreach (var (tu, quan) in ban.CacQuan().ToList())
        {
            if (quan.Phe != phe) continue;
            // Tướng còn có thể bay thẳng theo cột để ăn Tướng kia
            var cacODich = quan.Loai == LoaiQuan.Tuong
                ? CacODich(tu, quan).Concat(Enumerable.Range(0, 10).Where(h => Math.Abs(h - tu.Hang) > 1)
                    .Select(h => new ViTri(h, tu.Cot)))
                : CacODich(tu, quan);
            foreach (var den in cacODich)
            {
                var nuoc = new NuocDi(tu, den);
                if (den.TrongBan && LuatCo.KiemTra(ban, nuoc, phe).HopLe) yield return nuoc;
            }
        }
    }

    private static IEnumerable<ViTri> CacODich(ViTri tu, QuanCo quan)
    {
        if (quan.Loai is LoaiQuan.Xe or LoaiQuan.Phao)
        {
            for (var h = 0; h < 10; h++) if (h != tu.Hang) yield return new(h, tu.Cot);
            for (var c = 0; c < 9; c++) if (c != tu.Cot) yield return new(tu.Hang, c);
            yield break;
        }
        var buoc = quan.Loai switch
        {
            LoaiQuan.Si => Cheo,
            LoaiQuan.Tinh => Voi,
            LoaiQuan.Ma => Ngua,
            _ => Thang
        };
        foreach (var (dh, dc) in buoc) yield return new(tu.Hang + dh, tu.Cot + dc);
    }

    private static int Tim(BanCo ban, Phe phe, int doSau, int alpha, int beta, int cach,
        bool xetAnQuan, Stopwatch dongHo, TimeSpan han)
    {
        if (dongHo.Elapsed > han) throw new HetGioNghi();
        if (doSau == 0)
            return xetAnQuan ? XetAnQuan(ban, phe, alpha, beta, 3, dongHo, han) : Diem(ban, phe);

        var coNuoc = false;
        foreach (var nuoc in SapXep(ban, CacNuoc(ban, phe)))
        {
            coNuoc = true;
            var diem = -Tim(Thu(ban, nuoc), LuatCo.DoiPhuong(phe), doSau - 1, -beta, -alpha, cach + 1,
                xetAnQuan, dongHo, han);
            if (diem >= beta) return beta;
            if (diem > alpha) alpha = diem;
        }
        // Hết nước là thua (cả chiếu bí lẫn bị vây), thua càng muộn càng đỡ
        return coNuoc ? alpha : -DiemChieuBi + cach;
    }

    /// <summary>Tính tiếp các nước ăn quân để không đánh giá giữa chừng một đợt đổi quân.</summary>
    private static int XetAnQuan(BanCo ban, Phe phe, int alpha, int beta, int conLai, Stopwatch dongHo, TimeSpan han)
    {
        var diem = Diem(ban, phe);
        if (diem >= beta) return beta;
        if (diem > alpha) alpha = diem;
        if (conLai == 0) return alpha;

        foreach (var nuoc in SapXep(ban, CacNuoc(ban, phe).Where(n => ban[n.Den] is not null)))
        {
            if (dongHo.Elapsed > han) throw new HetGioNghi();
            var d = -XetAnQuan(Thu(ban, nuoc), LuatCo.DoiPhuong(phe), -beta, -alpha, conLai - 1, dongHo, han);
            if (d >= beta) return beta;
            if (d > alpha) alpha = d;
        }
        return alpha;
    }

    /// <summary>Xét nước ăn quân to bằng quân nhỏ trước để cắt tỉa được nhiều.</summary>
    private static IEnumerable<NuocDi> SapXep(BanCo ban, IEnumerable<NuocDi> cacNuoc) =>
        cacNuoc.OrderByDescending(n => ban[n.Den] is { } biAn ? GiaTri(biAn.Loai) * 10 - GiaTri(ban[n.Tu]!.Value.Loai) / 10 : 0);

    private static BanCo Thu(BanCo ban, NuocDi nuoc)
    {
        var moi = ban.SaoChep();
        moi.DiChuyen(nuoc);
        return moi;
    }

    private static int GiaTri(LoaiQuan loai) => loai switch
    {
        LoaiQuan.Tuong => 10_000,
        LoaiQuan.Xe => 900,
        LoaiQuan.Phao => 450,
        LoaiQuan.Ma => 400,
        LoaiQuan.Si or LoaiQuan.Tinh => 200,
        _ => 100
    };

    private static int Diem(BanCo ban, Phe phe)
    {
        var tong = 0;
        foreach (var (viTri, quan) in ban.CacQuan())
        {
            var diem = GiaTri(quan.Loai);
            var daTien = quan.Phe == Phe.Do ? 9 - viTri.Hang : viTri.Hang; // số hàng đã tiến
            var giua = 4 - Math.Abs(viTri.Cot - 4);
            if (quan.Loai == LoaiQuan.Tot && daTien >= 5) diem += 100 + giua * 10;
            if (quan.Loai is LoaiQuan.Ma or LoaiQuan.Xe or LoaiQuan.Phao) diem += giua * 5 + Math.Min(daTien, 7) * 3;
            tong += quan.Phe == phe ? diem : -diem;
        }
        return tong;
    }
}
