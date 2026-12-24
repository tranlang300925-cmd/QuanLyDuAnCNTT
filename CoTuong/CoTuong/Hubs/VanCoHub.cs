using CoTuong.Game;
using Microsoft.AspNetCore.SignalR;

namespace CoTuong.Hubs;

public record KetQuaVaoPhong(string? MaNguoiChoi, string? Phe, TrangThaiVan TrangThai);

/// <summary>Kết nối realtime. Server gửi sự kiện "NuocDiMoi" cho cả phòng sau mỗi nước đi.</summary>
public class VanCoHub(KhoVanCo kho) : Hub
{
    public async Task<KetQuaVaoPhong> VaoPhong(string maPhong, string? maNguoiChoi)
    {
        if (string.IsNullOrWhiteSpace(maPhong) || maPhong.Length > 20)
            throw new HubException("Mã phòng không hợp lệ");

        // Vào nhóm trước rồi mới lấy trạng thái, để không bỏ lỡ nước đi nào ở giữa
        await Groups.AddToGroupAsync(Context.ConnectionId, maPhong);

        var van = kho.LayHoacTao(maPhong);
        var (ma, phe) = van.ThamGia(maNguoiChoi);
        return new(ma, phe?.ToString(), van.TrangThai());
    }
}
