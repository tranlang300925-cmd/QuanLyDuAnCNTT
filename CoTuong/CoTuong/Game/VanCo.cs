namespace CoTuong.Game;

public record QuanTrenBan(int Hang, int Cot, string Loai, string Phe);

/// <summary>Ảnh chụp ván cờ để gửi cho trình duyệt.</summary>
public record TrangThaiVan(
    string Luot, int SoNuoc, bool BiChieu, bool KetThuc, string? PheThang,
    string? TenDo, string? TenDen, List<QuanTrenBan> CacQuan);

/// <summary>Thông tin một nước vừa đi, gửi cho mọi người trong phòng.</summary>
public record NuocDaDi(
    int SoThuTu, int TuHang, int TuCot, int DenHang, int DenCot,
    string Phe, string LuotTiep, bool BiChieu, bool KetThuc, string? PheThang);

/// <summary>Một ván đang chơi. Có khóa vì nhiều request có thể đến cùng lúc.</summary>
public class VanCo
{
    private readonly object _khoa = new();
    private readonly BanCo _ban = BanCo.KhoiTao();
    private readonly Dictionary<string, (Phe Phe, string Ten)> _nguoiChoi = [];
    private Phe _luot = Phe.Do; // Đỏ đi trước
    private int _soNuoc;
    private Phe? _pheThang;
    private bool _daDong;

    /// <summary>Người đầu tiên cầm Đỏ, người thứ hai cầm Đen. Trả về null nếu đã đủ hai người.</summary>
    public (string Ma, Phe Phe)? ThamGia(string ten)
    {
        lock (_khoa)
        {
            if (_daDong || _nguoiChoi.Count >= 2) return null;

            var phe = _nguoiChoi.Count == 0 ? Phe.Do : Phe.Den;
            var ma = Guid.NewGuid().ToString("N");
            _nguoiChoi[ma] = (phe, ten);
            return (ma, phe);
        }
    }

    /// <summary>Đóng ván nếu còn đang chờ đối thủ. Ván đang chơi hoặc đã chơi thì không đóng.</summary>
    public bool DongNeuDangCho()
    {
        lock (_khoa)
        {
            if (_nguoiChoi.Count >= 2) return false;
            _daDong = true;
            return true;
        }
    }

    /// <summary>Mã này cầm bên nào. Trả về null nếu là khán giả.</summary>
    public Phe? TimPhe(string? maNguoiChoi)
    {
        lock (_khoa)
            return maNguoiChoi is not null && _nguoiChoi.TryGetValue(maNguoiChoi, out var nguoi) ? nguoi.Phe : null;
    }

    /// <summary>Thử đi một nước. Thành công thì trả về Nuoc, sai thì trả về Loi.</summary>
    public (NuocDaDi? Nuoc, string? Loi) Di(string? maNguoiChoi, NuocDi nuoc)
    {
        lock (_khoa)
        {
            if (TimPhe(maNguoiChoi) is not { } phe) return (null, "Bạn không phải người chơi của ván này");
            if (_nguoiChoi.Count < 2) return (null, "Chưa đủ hai người chơi");
            if (_pheThang is not null) return (null, "Ván cờ đã kết thúc");
            if (phe != _luot) return (null, "Chưa đến lượt của bạn");

            var kiemTra = LuatCo.KiemTra(_ban, nuoc, phe);
            if (!kiemTra.HopLe) return (null, kiemTra.LyDo);

            _ban.DiChuyen(nuoc);
            _soNuoc++;
            _luot = LuatCo.DoiPhuong(phe);
            if (LuatCo.DaThua(_ban, _luot)) _pheThang = phe;

            return (new NuocDaDi(
                _soNuoc, nuoc.Tu.Hang, nuoc.Tu.Cot, nuoc.Den.Hang, nuoc.Den.Cot,
                phe.ToString(), _luot.ToString(), LuatCo.BiChieu(_ban, _luot),
                _pheThang is not null, _pheThang?.ToString()), null);
        }
    }

    public TrangThaiVan TrangThai()
    {
        lock (_khoa)
        {
            var quan = _ban.CacQuan()
                .Select(q => new QuanTrenBan(q.ViTri.Hang, q.ViTri.Cot, q.Quan.Loai.ToString(), q.Quan.Phe.ToString()))
                .ToList();
            return new(_luot.ToString(), _soNuoc, LuatCo.BiChieu(_ban, _luot),
                _pheThang is not null, _pheThang?.ToString(), TenCua(Phe.Do), TenCua(Phe.Den), quan);
        }
    }

    private string? TenCua(Phe phe) => _nguoiChoi.Values.FirstOrDefault(n => n.Phe == phe).Ten;
}
