using CoTuong.Data;
using Microsoft.EntityFrameworkCore;

namespace CoTuong.DichVu;

/// <summary>Job định kỳ xóa các tài khoản chưa xác thực email sau 24 giờ kể từ lúc đăng ký.</summary>
public class DonTaiKhoan(
    IServiceScopeFactory phamVi, TimeProvider dongHo, IConfiguration cauHinh, ILogger<DonTaiKhoan> log)
    : BackgroundService
{
    private static readonly TimeSpan HetHan = TimeSpan.FromHours(24);
    private TimeSpan ChuKy => TimeSpan.FromMinutes(cauHinh.GetValue("DonTaiKhoan:ChuKyPhut", 60));

    protected override async Task ExecuteAsync(CancellationToken dung)
    {
        using var hen = new PeriodicTimer(ChuKy, dongHo);
        try
        {
            do
            {
                try
                {
                    await Quet(dung);
                }
                catch (Exception loi) when (loi is not OperationCanceledException)
                {
                    log.LogError(loi, "Dọn tài khoản bị lỗi, lần chạy sau sẽ thử lại");
                }
            } while (await hen.WaitForNextTickAsync(dung));
        }
        catch (OperationCanceledException) { } // server đang tắt
    }

    /// <summary>Một lần quét. Trả về số tài khoản đã xóa.</summary>
    public async Task<int> Quet(CancellationToken dung = default)
    {
        var bayGio = dongHo.GetUtcNow().UtcDateTime;
        var hanCuoi = bayGio - HetHan;

        using var scope = phamVi.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CoTuongDb>();

        // Một câu lệnh DELETE duy nhất: hoặc xóa hết, hoặc không xóa gì. Mã xác thực nằm cùng dòng nên mất theo.
        var daXoa = await db.TaiKhoan
            .Where(t => !t.DaXacThuc && t.TaoLuc < hanCuoi)
            .ExecuteDeleteAsync(dung);

        log.LogInformation("Dọn tài khoản lúc {Luc:u}: đã xóa {So} tài khoản chưa xác thực", bayGio, daXoa);
        return daXoa;
    }
}
