namespace CoTuong.DichVu;

public interface IGuiEmail
{
    Task Gui(string den, string tieuDe, string noiDung);
}

/// <summary>Email giả lập cho đồ án: in nội dung ra console thay vì gửi thật.</summary>
public class GuiEmailGiaLap(ILogger<GuiEmailGiaLap> log) : IGuiEmail
{
    public Task Gui(string den, string tieuDe, string noiDung)
    {
        log.LogWarning("[EMAIL GIẢ LẬP] Đến: {Den} | {TieuDe}\n{NoiDung}", den, tieuDe, noiDung);
        return Task.CompletedTask;
    }
}
