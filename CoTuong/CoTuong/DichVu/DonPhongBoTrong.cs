using CoTuong.Game;
using CoTuong.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace CoTuong.DichVu;

/// <summary>Job định kỳ đóng các phòng "Đang chờ" không có hoạt động quá lâu.</summary>
public class DonPhongBoTrong(
    KhoVanCo kho, KhoVanMay khoMay, IHubContext<VanCoHub> hub, TimeProvider dongHo,
    IConfiguration cauHinh, ILogger<DonPhongBoTrong> log) : BackgroundService
{
    private TimeSpan ChuKy => TimeSpan.FromMinutes(cauHinh.GetValue("DonPhong:ChuKyPhut", 5));
    private TimeSpan HetHan => TimeSpan.FromMinutes(cauHinh.GetValue("DonPhong:HetHanPhut", 30));

    protected override async Task ExecuteAsync(CancellationToken dung)
    {
        using var hen = new PeriodicTimer(ChuKy, dongHo);
        try
        {
            while (await hen.WaitForNextTickAsync(dung))
                await Quet();
        }
        catch (OperationCanceledException) { } // server đang tắt
    }

    /// <summary>Một lần quét. Trả về số phòng đã đóng.</summary>
    public async Task<int> Quet()
    {
        var bayGio = dongHo.GetUtcNow().UtcDateTime;
        var daDong = 0;
        foreach (var phong in kho.TatCa())
        {
            try
            {
                if (bayGio - phong.HoatDongCuoi < HetHan || !phong.Van.DongNeuDangCho()) continue;
                kho.Xoa(phong.Ma);
                daDong++;
                await hub.Clients.Group(phong.Ma).SendAsync("PhongDaDong", phong.Ma);
            }
            catch (Exception loi) // lỗi một phòng không được làm hỏng các phòng còn lại
            {
                log.LogError(loi, "Không đóng được phòng {Ma}", phong.Ma);
            }
        }
        // Ván với máy bị bỏ dở cũng được giải phóng khỏi bộ nhớ
        foreach (var van in khoMay.TatCa())
            if (bayGio - van.HoatDongCuoi >= HetHan) khoMay.Xoa(van.Ma);

        log.LogInformation("Dọn phòng lúc {Luc:u}: đã đóng {So} phòng", bayGio, daDong);
        return daDong;
    }
}
