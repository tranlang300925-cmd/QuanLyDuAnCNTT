using Microsoft.EntityFrameworkCore;

namespace CoTuong.Data;

public class TaiKhoan
{
    public int Id { get; set; }

    /// <summary>Luôn lưu chữ thường để không trùng do khác hoa thường.</summary>
    public required string Email { get; set; }
    public required string TenHienThi { get; set; }

    /// <summary>Bản viết hoa của tên, dùng để kiểm tra trùng (kể cả chữ có dấu).</summary>
    public required string TenChuanHoa { get; set; }

    public string MatKhauHash { get; set; } = "";
    public bool DaXacThuc { get; set; }
    public DateTime TaoLuc { get; set; }

    /// <summary>Chỉ lưu mã đã băm, mã gốc chỉ nằm trong email.</summary>
    public string? MaXacThucHash { get; set; }
    public DateTime? HanXacThuc { get; set; }

    public int SoLanSai { get; set; }
    public DateTime? KhoaDen { get; set; }
    public string? MaDatLaiHash { get; set; }
    public DateTime? HanDatLai { get; set; }
}

/// <summary>Một lần đăng nhập. Xóa dòng là phiên hết hiệu lực.</summary>
public class PhienDangNhap
{
    public int Id { get; set; }
    public required string TokenHash { get; set; }
    public int TaiKhoanId { get; set; }
    public TaiKhoan? TaiKhoan { get; set; }
    public DateTime HetHan { get; set; }
}

/// <summary>Phần chung của ván đã xong và ván tạm dừng.</summary>
public abstract class VanLuu
{
    /// <summary>Mã phòng của mọi ván với máy.</summary>
    public const string PhongMay = "MAY";

    public int Id { get; set; }
    public Guid MaVan { get; set; }
    public required string MaPhong { get; set; }
    public required string TenDo { get; set; }
    public required string TenDen { get; set; }

    /// <summary>Các nước theo thứ tự, mỗi nước dạng "hàng cột-hàng cột", cách nhau bằng dấu cách.</summary>
    public required string CacNuocDi { get; set; }
}

public class KetQuaVan : VanLuu
{
    /// <summary>"Do", "Den" hoặc trống nếu hòa.</summary>
    public string? PheThang { get; set; }
    public required string LyDo { get; set; }
    public int SoNuoc { get; set; }
    public DateTime KetThucLuc { get; set; }
}

public class TinNhan
{
    public int Id { get; set; }
    public required string MaPhong { get; set; }

    /// <summary>Ván đang diễn ra lúc gửi, để xóa chat cùng ván cũ.</summary>
    public Guid MaVan { get; set; }
    public int TaiKhoanId { get; set; }
    public required string NguoiGui { get; set; }
    public required string NoiDung { get; set; }
    public DateTime GuiLuc { get; set; }
}

/// <summary>Ván đang tạm dừng. SCRUM-23 thêm dòng khi tạm dừng và xóa dòng khi chơi tiếp.</summary>
public class VanTamDung : VanLuu
{
    /// <summary>Thời gian còn lại, trống là không giới hạn.</summary>
    public long? GioDoMs { get; set; }
    public long? GioDenMs { get; set; }
    public DateTime TamDungLuc { get; set; }
}

/// <summary>Bản tự lưu của ván đang chơi, cập nhật sau mỗi nước. Server tắt giữa chừng thì thành ván tạm dừng.</summary>
public class VanDangChoi : VanLuu
{
    public long? GioDoMs { get; set; }
    public long? GioDenMs { get; set; }
}

public class CoTuongDb(DbContextOptions<CoTuongDb> options) : DbContext(options)
{
    public DbSet<TaiKhoan> TaiKhoan => Set<TaiKhoan>();
    public DbSet<PhienDangNhap> Phien => Set<PhienDangNhap>();
    public DbSet<KetQuaVan> KetQuaVan => Set<KetQuaVan>();
    public DbSet<TinNhan> TinNhan => Set<TinNhan>();
    public DbSet<VanTamDung> VanTamDung => Set<VanTamDung>();
    public DbSet<VanDangChoi> VanDangChoi => Set<VanDangChoi>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<TaiKhoan>().HasIndex(t => t.Email).IsUnique();
        model.Entity<TaiKhoan>().HasIndex(t => t.TenChuanHoa).IsUnique();
        model.Entity<PhienDangNhap>().HasIndex(p => p.TokenHash).IsUnique();
        model.Entity<TinNhan>().HasIndex(t => t.MaPhong);
        model.Entity<KetQuaVan>().HasIndex(v => v.MaVan);
        model.Entity<KetQuaVan>().HasIndex(v => v.TenDo);
        model.Entity<KetQuaVan>().HasIndex(v => v.TenDen);
        model.Entity<VanTamDung>().HasIndex(v => v.MaVan).IsUnique();
        model.Entity<VanDangChoi>().HasIndex(v => v.MaVan).IsUnique();
    }
}
