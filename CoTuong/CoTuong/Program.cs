using CoTuong.Data;
using CoTuong.DichVu;
using CoTuong.Game;
using CoTuong.Hubs;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSignalR();             // realtime
builder.Services.AddSingleton<KhoVanCo>(); // giữ các ván đang chơi trong bộ nhớ
builder.Services.AddDbContext<CoTuongDb>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("CoTuong") ?? "Data Source=cotuong.db"));
builder.Services.AddSingleton<IPasswordHasher<TaiKhoan>, PasswordHasher<TaiKhoan>>();
builder.Services.AddSingleton<IGuiEmail, GuiEmailGiaLap>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<KhoVanMay>();
builder.Services.AddSingleton<QuanLyPhong>();
builder.Services.AddSingleton<KhoLoiMoi>();
builder.Services.AddSingleton<GioiHanGui>();
builder.Services.AddSingleton<TrongTai>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<TrongTai>());
builder.Services.AddSingleton<DonPhongBoTrong>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<DonPhongBoTrong>());
builder.Services.AddSingleton<DonTaiKhoan>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<DonTaiKhoan>());
builder.Services.AddSingleton<DonVanCu>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<DonVanCu>());
builder.Services.AddAuthentication(XacThucPhien.Ten)
    .AddScheme<AuthenticationSchemeOptions, XacThucPhien>(XacThucPhien.Ten, null);

var app = builder.Build();

// Tạo file database nếu chưa có. Đổi cấu trúc bảng thì xóa cotuong.db để tạo lại.
using (var phamVi = app.Services.CreateScope())
    phamVi.ServiceProvider.GetRequiredService<CoTuongDb>().Database.EnsureCreated();
await app.Services.GetRequiredService<TrongTai>().KhoiPhucVanBiNgat();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapHub<VanCoHub>("/hub/van-co");       // địa chỉ kết nối SignalR
app.MapHub<SanhHub>("/hub/sanh");          // kênh nhận lời mời

app.Run();

public partial class Program; // để project test khởi động được server
