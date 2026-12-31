using System.Collections.Concurrent;

namespace CoTuong.DichVu;

public record LoiMoi(Guid Id, string MaPhong, string TenPhong, int TuTaiKhoan, string TuTen, int DenTaiKhoan, DateTime HetHan);

/// <summary>Lời mời đang chờ trả lời, giữ trong bộ nhớ, hết hạn sau 5 phút.</summary>
public class KhoLoiMoi(TimeProvider dongHo)
{
    public static readonly TimeSpan Han = TimeSpan.FromMinutes(5);
    private readonly ConcurrentDictionary<Guid, LoiMoi> _cacLoiMoi = new();

    private DateTime BayGio => dongHo.GetUtcNow().UtcDateTime;

    /// <summary>Mời lại cùng người vào cùng phòng thì thay lời mời cũ.</summary>
    public LoiMoi Them(string maPhong, string tenPhong, int tu, string tuTen, int den)
    {
        foreach (var cu in _cacLoiMoi.Values)
            if ((cu.DenTaiKhoan == den && cu.MaPhong == maPhong) || cu.HetHan <= BayGio)
                _cacLoiMoi.TryRemove(cu.Id, out _);

        var moi = new LoiMoi(Guid.NewGuid(), maPhong, tenPhong, tu, tuTen, den, BayGio + Han);
        _cacLoiMoi[moi.Id] = moi;
        return moi;
    }

    public IEnumerable<LoiMoi> CuaToi(int taiKhoanId) =>
        _cacLoiMoi.Values.Where(m => m.DenTaiKhoan == taiKhoanId && m.HetHan > BayGio).OrderBy(m => m.HetHan);

    /// <summary>Lấy ra để trả lời, mỗi lời mời chỉ dùng được một lần.</summary>
    public LoiMoi? Lay(Guid id, int taiKhoanId) =>
        _cacLoiMoi.TryGetValue(id, out var m) && m.DenTaiKhoan == taiKhoanId && m.HetHan > BayGio
        && _cacLoiMoi.TryRemove(id, out _) ? m : null;
}
