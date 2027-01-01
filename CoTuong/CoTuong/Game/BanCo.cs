namespace CoTuong.Game;

public enum Phe { Do, Den }

public enum LoaiQuan { Tuong, Si, Tinh, Ma, Xe, Phao, Tot }

public readonly record struct QuanCo(LoaiQuan Loai, Phe Phe);

/// <summary>Vị trí trên bàn cờ: Hang 0-9 (0 là hàng cuối bên Đen, 9 là hàng cuối bên Đỏ), Cot 0-8.</summary>
public readonly record struct ViTri(int Hang, int Cot)
{
    public bool TrongBan => Hang is >= 0 and <= 9 && Cot is >= 0 and <= 8;
}

public readonly record struct NuocDi(ViTri Tu, ViTri Den);

/// <summary>Chỉ lưu quân nào đang đứng ở đâu, không chứa luật.</summary>
public class BanCo
{
    private readonly QuanCo?[,] _o = new QuanCo?[10, 9];

    public QuanCo? this[ViTri v]
    {
        get => _o[v.Hang, v.Cot];
        set => _o[v.Hang, v.Cot] = value;
    }

    /// <summary>Tạo bàn cờ với 32 quân ở vị trí ban đầu.</summary>
    public static BanCo KhoiTao()
    {
        var ban = new BanCo();
        LoaiQuan[] hangCuoi =
        [
            LoaiQuan.Xe, LoaiQuan.Ma, LoaiQuan.Tinh, LoaiQuan.Si, LoaiQuan.Tuong,
            LoaiQuan.Si, LoaiQuan.Tinh, LoaiQuan.Ma, LoaiQuan.Xe
        ];

        for (int cot = 0; cot < 9; cot++)
        {
            ban[new(0, cot)] = new(hangCuoi[cot], Phe.Den);
            ban[new(9, cot)] = new(hangCuoi[cot], Phe.Do);
        }
        foreach (int cot in new[] { 1, 7 })
        {
            ban[new(2, cot)] = new(LoaiQuan.Phao, Phe.Den);
            ban[new(7, cot)] = new(LoaiQuan.Phao, Phe.Do);
        }
        for (int cot = 0; cot < 9; cot += 2)
        {
            ban[new(3, cot)] = new(LoaiQuan.Tot, Phe.Den);
            ban[new(6, cot)] = new(LoaiQuan.Tot, Phe.Do);
        }
        return ban;
    }

    public BanCo SaoChep()
    {
        var moi = new BanCo();
        Array.Copy(_o, moi._o, _o.Length);
        return moi;
    }

    /// <summary>Di chuyển quân, không kiểm tra luật. Gọi LuatCo.KiemTra trước.</summary>
    public void DiChuyen(NuocDi nuoc)
    {
        this[nuoc.Den] = this[nuoc.Tu];
        this[nuoc.Tu] = null;
    }

    /// <summary>Danh sách quân ở dạng gửi được cho trình duyệt.</summary>
    public List<QuanTrenBan> CacQuanDeGui() =>
        CacQuan().Select(q => new QuanTrenBan(q.ViTri.Hang, q.ViTri.Cot, q.Quan.Loai.ToString(), q.Quan.Phe.ToString()))
            .ToList();

    public IEnumerable<(ViTri ViTri, QuanCo Quan)> CacQuan()
    {
        for (int h = 0; h < 10; h++)
            for (int c = 0; c < 9; c++)
                if (_o[h, c] is { } quan)
                    yield return (new ViTri(h, c), quan);
    }
}
