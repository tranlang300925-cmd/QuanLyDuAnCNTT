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
}

public class CoTuongDb(DbContextOptions<CoTuongDb> options) : DbContext(options)
{
    public DbSet<TaiKhoan> TaiKhoan => Set<TaiKhoan>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<TaiKhoan>().HasIndex(t => t.Email).IsUnique();
        model.Entity<TaiKhoan>().HasIndex(t => t.TenChuanHoa).IsUnique();
    }
}
