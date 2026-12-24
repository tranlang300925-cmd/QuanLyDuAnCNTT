using System.Collections.Concurrent;

namespace CoTuong.Game;

/// <summary>Giữ các ván đang chơi trong bộ nhớ server. Tắt server là mất hết.</summary>
public class KhoVanCo
{
    private readonly ConcurrentDictionary<string, VanCo> _cacVan = new();

    // TODO SCRUM-9: chỉ tạo ván khi phòng thật sự tồn tại
    public VanCo LayHoacTao(string maPhong) => _cacVan.GetOrAdd(maPhong, _ => new VanCo());

    public VanCo? Tim(string maPhong) => _cacVan.GetValueOrDefault(maPhong);

    public bool Xoa(string maPhong) => _cacVan.TryRemove(maPhong, out _);
}
