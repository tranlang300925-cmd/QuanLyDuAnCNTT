using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace CoTuong.Game;

/// <summary>Giữ các phòng và ván đang chơi trong bộ nhớ server. Tắt server là mất hết.</summary>
public class KhoVanCo(TimeProvider dongHo)
{
    private const string KyTuMa = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // bỏ I, O, 0, 1 cho dễ đọc
    private readonly ConcurrentDictionary<string, Phong> _cacPhong = new(StringComparer.OrdinalIgnoreCase);

    public Phong TaoPhong(string ten, bool riengTu, int thoiGianGiay = 300)
    {
        while (true)
        {
            var phong = new Phong(RandomNumberGenerator.GetString(KyTuMa, 6), ten, riengTu, dongHo.GetUtcNow().UtcDateTime,
                new VanCo(dongHo, TimeSpan.FromSeconds(thoiGianGiay)), thoiGianGiay);
            if (_cacPhong.TryAdd(phong.Ma, phong)) return phong; // trùng mã thì sinh mã khác
        }
    }

    public Phong? Tim(string maPhong) => _cacPhong.GetValueOrDefault(maPhong);

    public IEnumerable<Phong> PhongCongKhai() =>
        _cacPhong.Values.Where(p => !p.RiengTu).OrderByDescending(p => p.TaoLuc);

    public IEnumerable<Phong> TatCa() => _cacPhong.Values;

    public bool Xoa(string maPhong) => _cacPhong.TryRemove(maPhong, out _);
}
