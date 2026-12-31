using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using CoTuong.DichVu;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace CoTuong.Tests;

/// <summary>Email bắt lại để test đọc link.</summary>
public class HopThu : IGuiEmail
{
    public List<(string Den, string NoiDung)> Thu { get; } = [];
    public bool Hong { get; set; }

    public Task Gui(string den, string tieuDe, string noiDung)
    {
        if (Hong) throw new InvalidOperationException("Máy chủ mail hỏng");
        lock (Thu) Thu.Add((den, noiDung));
        return Task.CompletedTask;
    }

    public string MaCuoi(string den) =>
        Regex.Match(Thu.Last(t => t.Den == den).NoiDung, "ma=([0-9a-f]+)").Groups[1].Value;
}

/// <summary>Server thật chạy trong bộ nhớ, database riêng cho mỗi lần dùng, đồng hồ chỉnh được.</summary>
public class MayChu : WebApplicationFactory<Program>
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"cotuong-test-{Guid.NewGuid():N}.db");

    public HopThu HopThu { get; } = new();
    public FakeTimeProvider DongHo { get; } = new(DateTimeOffset.UtcNow);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:CoTuong", $"Data Source={_db};Pooling=False");
        builder.UseSetting("MayChoMs", "0"); // test không cần máy đánh chậm
        builder.ConfigureTestServices(s =>
        {
            s.AddSingleton<IGuiEmail>(HopThu);
            s.AddSingleton<TimeProvider>(DongHo);
        });
    }

    public static async Task<JsonElement> Json(HttpResponseMessage r) =>
        await r.Content.ReadFromJsonAsync<JsonElement>();

    /// <summary>Đăng ký, xác thực, đăng nhập và trả về client đã gắn token.</summary>
    public async Task<HttpClient> DangNhapMoi(string ten)
    {
        var web = CreateClient();
        var email = $"{Guid.NewGuid():N}@x.com";
        (await web.PostAsJsonAsync("/api/tai-khoan/dang-ky", new { email, matKhau = "matkhau123", tenHienThi = ten }))
            .EnsureSuccessStatusCode();
        (await web.GetAsync("/api/tai-khoan/xac-thuc?ma=" + HopThu.MaCuoi(email))).EnsureSuccessStatusCode();
        var kq = await Json(await web.PostAsJsonAsync("/api/tai-khoan/dang-nhap", new { email, matKhau = "matkhau123" }));
        web.DefaultRequestHeaders.Authorization = new("Bearer", kq.GetProperty("token").GetString());
        return web;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (File.Exists(_db)) File.Delete(_db);
    }
}
