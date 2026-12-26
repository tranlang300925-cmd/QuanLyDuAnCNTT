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

public class CoTuongDb(DbContextOptions<CoTuongDb> options) : DbContext(options)
{
    public DbSet<TaiKhoan> TaiKhoan => Set<TaiKhoan>();
    public DbSet<PhienDangNhap> Phien => Set<PhienDangNhap>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<TaiKhoan>().HasIndex(t => t.Email).IsUnique();
        model.Entity<TaiKhoan>().HasIndex(t => t.TenChuanHoa).IsUnique();
        model.Entity<PhienDangNhap>().HasIndex(p => p.TokenHash).IsUnique();
    }
}
