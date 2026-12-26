using CoTuong.Game;
using CoTuong.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace CoTuong.DichVu;

/// <summary>Theo dõi các ván đang chơi và xử thua khi hết giờ, kể cả khi không ai gửi gì lên.</summary>
public class TrongTai(
    KhoVanCo kho, IHubContext<VanCoHub> hub, TimeProvider dongHo, ILogger<TrongTai> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken dung)
    {
        using var hen = new PeriodicTimer(TimeSpan.FromMilliseconds(500), dongHo);
        try
        {
            while (await hen.WaitForNextTickAsync(dung))
                await Quet();
        }
        catch (OperationCanceledException) { } // server đang tắt
    }

    public async Task Quet()
    {
        foreach (var phong in kho.TatCa())
        {
            try
            {
                if (phong.Van.KiemTraHetGio()) await BaoKetThuc(phong);
            }
            catch (Exception loi)
            {
                log.LogError(loi, "Lỗi khi kiểm tra phòng {Ma}", phong.Ma);
            }
        }
    }

    /// <summary>Báo kết quả cho cả phòng.</summary>
    public Task BaoKetThuc(Phong phong) =>
        hub.Clients.Group(phong.Ma).SendAsync("VanKetThuc", phong.Van.TrangThai());
}
