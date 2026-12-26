namespace CoTuong.Game;

public record QuanTrenBan(int Hang, int Cot, string Loai, string Phe);

/// <summary>Ảnh chụp ván cờ để gửi cho trình duyệt.</summary>
public record TrangThaiVan(
    string Luot, int SoNuoc, bool BiChieu, bool KetThuc, string? PheThang,
    string? TenDo, string? TenDen, List<QuanTrenBan> CacQuan,
    long? GioDoMs, long? GioDenMs);

/// <summary>Thông tin một nước vừa đi, gửi cho mọi người trong phòng.</summary>
public record NuocDaDi(
    int SoThuTu, int TuHang, int TuCot, int DenHang, int DenCot,
    string Phe, string LuotTiep, bool BiChieu, bool KetThuc, string? PheThang,
    long? GioDoMs, long? GioDenMs);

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

    private readonly TimeProvider _dongHo;
    private readonly TimeSpan?[] _gioConLai; // theo Phe; null là không giới hạn
    private DateTime? _mocLuot;              // lúc bên đang tới lượt bắt đầu bị tính giờ

    public VanCo(TimeProvider dongHo, TimeSpan? thoiGianMoiBen)
    {
        _dongHo = dongHo;
        _gioConLai = [thoiGianMoiBen, thoiGianMoiBen];
    }

    private DateTime BayGio => _dongHo.GetUtcNow().UtcDateTime;

    /// <summary>Người đầu tiên cầm Đỏ, người thứ hai cầm Đen. Trả về null nếu đã đủ hai người.</summary>
    public (string Ma, Phe Phe)? ThamGia(string ten)
    {
        lock (_khoa)
        {
            if (_daDong || _nguoiChoi.Count >= 2) return null;

            var phe = _nguoiChoi.Count == 0 ? Phe.Do : Phe.Den;
            var ma = Guid.NewGuid().ToString("N");
            _nguoiChoi[ma] = (phe, ten);
            if (_nguoiChoi.Count == 2) _mocLuot = BayGio; // đủ người thì đồng hồ Đỏ bắt đầu chạy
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
            XuThuaNeuHetGio(); // hết giờ rồi thì nước gửi tới muộn không được tính
            if (_pheThang is not null) return (null, "Ván cờ đã kết thúc");
            if (phe != _luot) return (null, "Chưa đến lượt của bạn");

            var kiemTra = LuatCo.KiemTra(_ban, nuoc, phe);
            if (!kiemTra.HopLe) return (null, kiemTra.LyDo);

            _ban.DiChuyen(nuoc);
            _soNuoc++;
            _gioConLai[(int)phe] = GioConLai(phe); // trừ giờ bên vừa đi, không cộng thêm
            _mocLuot = BayGio;
            _luot = LuatCo.DoiPhuong(phe);
            if (LuatCo.DaThua(_ban, _luot)) KetThuc(phe);

            return (new NuocDaDi(
                _soNuoc, nuoc.Tu.Hang, nuoc.Tu.Cot, nuoc.Den.Hang, nuoc.Den.Cot,
                phe.ToString(), _luot.ToString(), LuatCo.BiChieu(_ban, _luot),
                _pheThang is not null, _pheThang?.ToString(), GioMs(Phe.Do), GioMs(Phe.Den)), null);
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
                _pheThang is not null, _pheThang?.ToString(), TenCua(Phe.Do), TenCua(Phe.Den), quan,
                GioMs(Phe.Do), GioMs(Phe.Den));
        }
    }

    /// <summary>Xử thua nếu bên đang tới lượt đã hết giờ. Trả về true đúng lúc ván vừa kết thúc.</summary>
    public bool KiemTraHetGio()
    {
        lock (_khoa) return XuThuaNeuHetGio();
    }

    private bool XuThuaNeuHetGio()
    {
        if (_pheThang is not null || _mocLuot is null || GioConLai(_luot) is not { } con || con > TimeSpan.Zero)
            return false;
        _gioConLai[(int)_luot] = TimeSpan.Zero;
        KetThuc(LuatCo.DoiPhuong(_luot));
        return true;
    }

    private void KetThuc(Phe thang)
    {
        _pheThang = thang;
        _mocLuot = null; // dừng đồng hồ
    }

    private TimeSpan? GioConLai(Phe phe)
    {
        if (_gioConLai[(int)phe] is not { } con) return null;
        if (phe == _luot && _mocLuot is { } moc) con -= BayGio - moc;
        return con > TimeSpan.Zero ? con : TimeSpan.Zero;
    }

    private long? GioMs(Phe phe) => (long?)GioConLai(phe)?.TotalMilliseconds;

    private string? TenCua(Phe phe) => _nguoiChoi.Values.FirstOrDefault(n => n.Phe == phe).Ten;
}
