using Microsoft.AspNetCore.Authorization;
using CoTuong.Game;
using Microsoft.AspNetCore.SignalR;

namespace CoTuong.Hubs;

public record KetQuaVaoPhong(string? MaNguoiChoi, string? Phe, TrangThaiVan TrangThai);

/// <summary>
/// Kết nối realtime. Server gửi cho cả phòng: "NuocDiMoi" sau mỗi nước đi, "NguoiChoiVao" khi có đối thủ.
/// </summary>
[Authorize]
public class VanCoHub(KhoVanCo kho) : Hub
{
    /// <summary>Mã người chơi lấy từ API tạo hoặc tham gia phòng. Không có mã thì vào xem.</summary>
    public async Task<KetQuaVaoPhong> VaoPhong(string maPhong, string? maNguoiChoi)
    {
        if (kho.Tim(maPhong) is not { } phong)
            throw new HubException("Không tìm thấy phòng");

        // Vào nhóm trước rồi mới lấy trạng thái, để không bỏ lỡ nước đi nào ở giữa
        await Groups.AddToGroupAsync(Context.ConnectionId, phong.Ma);

        var phe = phong.Van.TimPhe(maNguoiChoi);
        return new(phe is null ? null : maNguoiChoi, phe?.ToString(), phong.Van.TrangThai());
    }
}
