using System.Collections.Concurrent;

namespace CoTuong.Game;

/// <summary>Một ván người đấu với máy. MaNguoi, MaMay không gửi ra ngoài.</summary>
public class VanMay
{
    public required string Ma { get; init; }
    public required int TaiKhoanId { get; init; }
    public required DoKho DoKho { get; init; }
    public required VanCo Van { get; init; }
    public required string MaNguoi { get; init; }
    public required string MaMay { get; init; }
    public required Phe PheNguoi { get; init; }
    public DateTime HoatDongCuoi { get; set; }
}

/// <summary>Các ván với máy đang giữ trong bộ nhớ, tách riêng nên không hiện trong danh sách phòng.</summary>
public class KhoVanMay
{
    private readonly ConcurrentDictionary<string, VanMay> _cacVan = new(StringComparer.OrdinalIgnoreCase);

    public void Them(VanMay van) => _cacVan[van.Ma] = van;
    public VanMay? Tim(string ma) => _cacVan.GetValueOrDefault(ma);
    public IEnumerable<VanMay> TatCa() => _cacVan.Values;
    public bool Xoa(string ma) => _cacVan.TryRemove(ma, out _);
}
