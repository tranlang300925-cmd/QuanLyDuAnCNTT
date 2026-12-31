namespace CoTuong.Game;

public record QuanTrenBan(int Hang, int Cot, string Loai, string Phe);

public enum LyDoKetThuc { ChieuBi, HetNuocDi, HetGio, DauHang, HoaThoaThuan, MatKetNoi, AnTuong }

/// <summary>Ảnh chụp ván cờ để gửi cho trình duyệt. KetThuc mà PheThang trống là hòa.</summary>
public record TrangThaiVan(
    string Luot, int SoNuoc, bool BiChieu, bool KetThuc, string? PheThang,
    string? TenDo, string? TenDen, List<QuanTrenBan> CacQuan,
    long? GioDoMs, long? GioDenMs, string? LyDoKetThuc, string? PheXinHoa, string? PheXinVanMoi);

/// <summary>Thông tin một nước vừa đi, gửi cho mọi người trong phòng.</summary>
public record NuocDaDi(
    int SoThuTu, int TuHang, int TuCot, int DenHang, int DenCot,
    string Phe, string LuotTiep, bool BiChieu, bool KetThuc, string? PheThang,
    long? GioDoMs, long? GioDenMs, string? LyDoKetThuc);

/// <summary>Kết quả một ván đã xong, dùng để lưu vào database.</summary>
public record KetQuaCuoiVan(
    Guid MaVan, string TenDo, string TenDen, string? PheThang, string LyDo, int SoNuoc, string CacNuocDi);

/// <summary>Một ván đang chơi. Có khóa vì nhiều request có thể đến cùng lúc.</summary>
public class VanCo
{
    public static readonly TimeSpan ChoVaoLai = TimeSpan.FromSeconds(60);

    private readonly object _khoa = new();
    private readonly TimeProvider _dongHo;
    private readonly TimeSpan? _thoiGianMoiBen; // null là không giới hạn
    private readonly Dictionary<string, (Phe Phe, string Ten)> _nguoiChoi = [];
    private readonly int[] _soKetNoi = new int[2];              // theo Phe
    private readonly DateTime?[] _matKetNoiTu = new DateTime?[2];
    private readonly bool[] _muonVanMoi = new bool[2];
    private bool _daDong;
    private readonly BanCo? _banDau; // thế cờ bắt đầu khác mặc định, dùng khi kiểm thử
    private readonly int[] _daCanhBaoO = [-1, -1]; // theo Phe: đã cảnh báo hở Tướng ở nước thứ mấy

    private readonly int[] _chieuLienTiep = new int[2];         // theo Phe: số nước chiếu liền nhau

    // Trạng thái của ván hiện tại, đặt lại khi chơi ván mới
    private BanCo _ban = null!;
    private List<NuocDi> _cacNuoc = null!;
    private TimeSpan?[] _gioConLai = null!;
    private Guid _maVan;
    private Phe _luot;
    private Phe? _pheThang;
    private Phe? _pheXinHoa;
    private LyDoKetThuc? _lyDo;
    private DateTime? _mocLuot; // lúc bên đang tới lượt bắt đầu bị tính giờ
    private bool _daLayKetQua;

    public VanCo(TimeProvider dongHo, TimeSpan? thoiGianMoiBen, BanCo? banDau = null)
    {
        _banDau = banDau;
        _dongHo = dongHo;
        _thoiGianMoiBen = thoiGianMoiBen;
        DatLaiBan();
    }

    private DateTime BayGio => _dongHo.GetUtcNow().UtcDateTime;
    private bool DaKetThuc => _lyDo is not null;
    private bool DangChoi => _nguoiChoi.Count == 2 && !DaKetThuc;

    private void DatLaiBan()
    {
        _ban = _banDau?.SaoChep() ?? BanCo.KhoiTao();
        Array.Fill(_daCanhBaoO, -1);
        Array.Clear(_chieuLienTiep);
        _cacNuoc = [];
        _gioConLai = [_thoiGianMoiBen, _thoiGianMoiBen];
        _maVan = Guid.NewGuid();
        _luot = Phe.Do; // Đỏ đi trước
        _pheThang = null;
        _pheXinHoa = null;
        _lyDo = null;
        _mocLuot = null;
        _daLayKetQua = false;
        Array.Clear(_muonVanMoi);
    }

    public bool DaXong { get { lock (_khoa) return DaKetThuc; } }
    public Guid MaVan { get { lock (_khoa) return _maVan; } }

    /// <summary>Người đầu tiên cầm Đỏ, người thứ hai cầm Đen. Trả về null nếu đã đủ hai người.</summary>
    public (string Ma, Phe Phe)? ThamGia(string ten, Phe? muonCam = null)
    {
        lock (_khoa)
        {
            if (_daDong || _nguoiChoi.Count >= 2) return null;

            var phe = _nguoiChoi.Count == 0
                ? muonCam ?? Phe.Do
                : LuatCo.DoiPhuong(_nguoiChoi.Values.First().Phe);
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
            if (KiemTraDangChoi(maNguoiChoi, out var phe) is { } chuaDuoc) return (null, chuaDuoc);
            if (phe != _luot) return (null, "Chưa đến lượt của bạn");

            var kiemTra = LuatCo.KiemTra(_ban, nuoc, phe);
            if (!kiemTra.HopLe && !LuatCo.ChiSaiVeHoTuong(_ban, nuoc, phe)) return (null, kiemTra.LyDo);
            if (NuocCam(phe).Contains(nuoc))
                return (null, "Không được chiếu tướng 3 lần liên tiếp. Hãy đi nước khác.");
            if (!kiemTra.HopLe)
            {

                // Mỗi lượt chỉ cảnh báo một lần, người chơi vẫn muốn đi thì cho đi
                if (_daCanhBaoO[(int)phe] != _cacNuoc.Count)
                {
                    _daCanhBaoO[(int)phe] = _cacNuoc.Count;
                    return (null, $"{kiemTra.LyDo}. Nếu vẫn muốn đi, hãy đi lại.");
                }
            }

            var anTuong = _ban[nuoc.Den] is { Loai: LoaiQuan.Tuong };
            _ban.DiChuyen(nuoc);
            _cacNuoc.Add(nuoc);
            _chieuLienTiep[(int)phe] = LuatCo.BiChieu(_ban, LuatCo.DoiPhuong(phe)) ? _chieuLienTiep[(int)phe] + 1 : 0;
            _gioConLai[(int)phe] = GioConLai(phe); // trừ giờ bên vừa đi, không cộng thêm
            _mocLuot = BayGio;
            _luot = LuatCo.DoiPhuong(phe);
            if (_pheXinHoa != phe) _pheXinHoa = null; // đi quân nghĩa là bỏ qua lời xin hòa của đối phương

            if (anTuong)
                KetThuc(phe, Game.LyDoKetThuc.AnTuong);
            else if (LuatCo.DaThua(_ban, _luot))
                KetThuc(phe, LuatCo.BiChieu(_ban, _luot) ? Game.LyDoKetThuc.ChieuBi : Game.LyDoKetThuc.HetNuocDi);

            return (new NuocDaDi(
                _cacNuoc.Count, nuoc.Tu.Hang, nuoc.Tu.Cot, nuoc.Den.Hang, nuoc.Den.Cot,
                phe.ToString(), _luot.ToString(), LuatCo.BiChieu(_ban, _luot),
                DaKetThuc, _pheThang?.ToString(), GioMs(Phe.Do), GioMs(Phe.Den), _lyDo?.ToString()), null);
        }
    }

    public string? DauHang(string? maNguoiChoi)
    {
        lock (_khoa)
        {
            if (KiemTraDangChoi(maNguoiChoi, out var phe) is { } loi) return loi;
            KetThuc(LuatCo.DoiPhuong(phe), Game.LyDoKetThuc.DauHang);
            return null;
        }
    }

    public string? XinHoa(string? maNguoiChoi)
    {
        lock (_khoa)
        {
            if (KiemTraDangChoi(maNguoiChoi, out var phe) is { } loi) return loi;
            if (_pheXinHoa is not null) return "Đang có lời xin hòa chờ trả lời";
            _pheXinHoa = phe;
            return null;
        }
    }

    public string? TraLoiHoa(string? maNguoiChoi, bool dongY)
    {
        lock (_khoa)
        {
            if (KiemTraDangChoi(maNguoiChoi, out var phe) is { } loi) return loi;
            if (_pheXinHoa is null || _pheXinHoa == phe) return "Không có lời xin hòa nào của đối thủ";
            if (dongY) KetThuc(null, Game.LyDoKetThuc.HoaThoaThuan);
            else _pheXinHoa = null;
            return null;
        }
    }

    /// <summary>Cả hai cùng muốn thì bắt đầu ván mới trong phòng.</summary>
    public (bool BatDau, string? Loi) XinVanMoi(string? maNguoiChoi)
    {
        lock (_khoa)
        {
            if (TimPhe(maNguoiChoi) is not { } phe) return (false, "Bạn không phải người chơi của ván này");
            if (!DaKetThuc) return (false, "Ván hiện tại chưa kết thúc");

            _muonVanMoi[(int)phe] = true;
            if (!_muonVanMoi[0] || !_muonVanMoi[1]) return (false, null);

            DatLaiBan();
            _mocLuot = BayGio;
            return (true, null);
        }
    }

    /// <summary>Các ô mà quân ở vị trí này đi được mà không hở Tướng. Trống nếu chưa tới lượt.</summary>
    public List<ViTri> NuocHopLe(string? maNguoiChoi, ViTri tu)
    {
        lock (_khoa)
        {
            if (!DangChoi || TimPhe(maNguoiChoi) != _luot) return [];
            var cam = NuocCam(_luot);
            return MayTinh.CacNuoc(_ban, _luot).Where(n => n.Tu == tu && !cam.Contains(n)).Select(n => n.Den).ToList();
        }
    }

    /// <summary>Đã chiếu 2 lần liền thì không được chiếu lần thứ 3. Ăn được Tướng, hoặc không còn
    /// nước nào khác ngoài chiếu, thì không cấm (tránh kẹt ván).</summary>
    public HashSet<NuocDi> NuocCam(Phe phe)
    {
        lock (_khoa)
        {
            if (_chieuLienTiep[(int)phe] < 2) return [];
            var cacNuoc = MayTinh.CacNuoc(_ban, phe).ToList();
            var cam = cacNuoc.Where(n =>
            {
                if (_ban[n.Den] is { Loai: LoaiQuan.Tuong }) return false;
                var thu = _ban.SaoChep();
                thu.DiChuyen(n);
                return LuatCo.BiChieu(thu, LuatCo.DoiPhuong(phe));
            }).ToHashSet();
            return cam.Count < cacNuoc.Count ? cam : [];
        }
    }

    /// <summary>Người chơi tên này có đang mở trang ván cờ không.</summary>
    public bool DangKetNoi(string ten)
    {
        lock (_khoa) return _nguoiChoi.Values.Any(n => n.Ten == ten && _soKetNoi[(int)n.Phe] > 0);
    }

    /// <summary>Người chơi mở một kết nối realtime. Trả về true nếu họ vừa quay lại sau khi mất kết nối.</summary>
    public bool KetNoi(Phe phe)
    {
        lock (_khoa)
        {
            XuThuaNeuCan(); // quay lại quá trễ thì vẫn thua
            _soKetNoi[(int)phe]++;
            var quayLai = _matKetNoiTu[(int)phe] is not null && DangChoi;
            _matKetNoiTu[(int)phe] = null;
            return quayLai;
        }
    }

    /// <summary>Đóng một kết nối. Trả về true nếu người chơi không còn kết nối nào giữa ván.</summary>
    public bool NgatKetNoi(Phe phe)
    {
        lock (_khoa)
        {
            if (_soKetNoi[(int)phe] > 0) _soKetNoi[(int)phe]--;
            if (_soKetNoi[(int)phe] > 0 || !DangChoi) return false;
            _matKetNoiTu[(int)phe] = BayGio;
            return true;
        }
    }

    /// <summary>Xử thua nếu hết giờ hoặc mất kết nối quá lâu.</summary>
    public bool KiemTraXuThua()
    {
        lock (_khoa) return XuThuaNeuCan();
    }

    /// <summary>Trả về kết quả đúng một lần sau khi ván kết thúc, để chỉ lưu và báo một lần.</summary>
    public KetQuaCuoiVan? LayKetQua()
    {
        lock (_khoa)
        {
            if (!DaKetThuc || _daLayKetQua) return null;
            _daLayKetQua = true;
            var nuocDi = string.Join(" ", _cacNuoc.Select(n => $"{n.Tu.Hang}{n.Tu.Cot}-{n.Den.Hang}{n.Den.Cot}"));
            return new(_maVan, TenCua(Phe.Do)!, TenCua(Phe.Den)!, _pheThang?.ToString(), _lyDo!.Value.ToString(),
                _cacNuoc.Count, nuocDi);
        }
    }

    /// <summary>Bản sao bàn cờ và bên đang tới lượt, cho máy tính nước đi.</summary>
    public (BanCo Ban, Phe Luot, bool KetThuc) ChupBanCo()
    {
        lock (_khoa) return (_ban.SaoChep(), _luot, DaKetThuc);
    }

    public TrangThaiVan TrangThai()
    {
        lock (_khoa)
        {
            var quan = _ban.CacQuan()
                .Select(q => new QuanTrenBan(q.ViTri.Hang, q.ViTri.Cot, q.Quan.Loai.ToString(), q.Quan.Phe.ToString()))
                .ToList();
            return new(_luot.ToString(), _cacNuoc.Count, LuatCo.BiChieu(_ban, _luot),
                DaKetThuc, _pheThang?.ToString(), TenCua(Phe.Do), TenCua(Phe.Den), quan,
                GioMs(Phe.Do), GioMs(Phe.Den), _lyDo?.ToString(), _pheXinHoa?.ToString(),
                _muonVanMoi[0] == _muonVanMoi[1] ? null : (_muonVanMoi[0] ? Phe.Do : Phe.Den).ToString());
        }
    }

    private string? KiemTraDangChoi(string? maNguoiChoi, out Phe phe)
    {
        phe = default;
        if (TimPhe(maNguoiChoi) is not { } cuaToi) return "Bạn không phải người chơi của ván này";
        phe = cuaToi;
        if (_nguoiChoi.Count < 2) return "Chưa đủ hai người chơi";
        XuThuaNeuCan(); // hết giờ rồi thì thao tác gửi tới muộn không được tính
        return DaKetThuc ? "Ván cờ đã kết thúc" : null;
    }

    private bool XuThuaNeuCan()
    {
        if (!DangChoi) return false;

        if (GioConLai(_luot) is { } con && con <= TimeSpan.Zero)
        {
            _gioConLai[(int)_luot] = TimeSpan.Zero;
            KetThuc(LuatCo.DoiPhuong(_luot), Game.LyDoKetThuc.HetGio);
            return true;
        }

        // Ai mất kết nối trước thì hết hạn chờ trước
        Phe[] cacPhe = [Phe.Do, Phe.Den];
        var qua = cacPhe.Where(p => BayGio - _matKetNoiTu[(int)p] >= ChoVaoLai)
            .OrderBy(p => _matKetNoiTu[(int)p]).ToList();
        if (qua.Count == 0) return false;
        KetThuc(LuatCo.DoiPhuong(qua[0]), Game.LyDoKetThuc.MatKetNoi);
        return true;
    }

    private void KetThuc(Phe? thang, LyDoKetThuc lyDo)
    {
        _gioConLai[(int)_luot] = GioConLai(_luot); // chốt giờ rồi dừng đồng hồ
        _mocLuot = null;
        _pheThang = thang;
        _lyDo = lyDo;
        _pheXinHoa = null;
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
