using CoTuong.Data;
using CoTuong.Game;

namespace CoTuong.DichVu;

/// <summary>Vé vào phòng. MaNguoiChoi là bí mật, chỉ người đó được giữ.</summary>
public record VeVaoPhong(string MaPhong, string MaNguoiChoi, string Phe);

/// <summary>Kết quả vào phòng: có Ve là thành công, không thì Loi và MaHttp cho biết vì sao.</summary>
public record KetQuaVaoCho(VeVaoPhong? Ve, string? Loi, int MaHttp, bool NguoiMoi = false, Phong? Phong = null);

/// <summary>
/// Tạo, vào, rời phòng. Dùng chung một khóa để mỗi tài khoản chỉ ở một phòng, kể cả khi bấm hai lần cùng lúc.
/// </summary>
public class QuanLyPhong(KhoVanCo kho, TimeProvider dongHo)
{
    private readonly object _khoa = new();

    private DateTime BayGio => dongHo.GetUtcNow().UtcDateTime;

    /// <summary>Phòng mà tài khoản đang chờ hoặc đang chơi. Ván đã xong không tính.</summary>
    public Phong? PhongDangO(int taiKhoanId) =>
        kho.TatCa().FirstOrDefault(p => p.NguoiChoi.ContainsKey(taiKhoanId) && !p.Van.DaXong);

    public KetQuaVaoCho Tao(int taiKhoanId, string tenNguoi, string tenPhong, bool riengTu, int giay, Phe cam)
    {
        lock (_khoa)
        {
            if (PhongDangO(taiKhoanId) is { } cu) return DangOPhongKhac(cu);

            var phong = kho.TaoPhong(tenPhong, riengTu, giay);
            phong.ChuPhong = tenNguoi;
            var (ma, phe) = phong.Van.ThamGia(tenNguoi, cam)!.Value; // phòng mới nên luôn còn chỗ
            phong.NguoiChoi[taiKhoanId] = (ma, phe);
            return new(new(phong.Ma, ma, phe.ToString()), null, StatusCodes.Status200OK, true, phong);
        }
    }

    public KetQuaVaoCho ThamGia(int taiKhoanId, string tenNguoi, string maPhong)
    {
        lock (_khoa)
        {
            if (kho.Tim(maPhong) is not { } phong)
                return new(null, "Không tìm thấy phòng", StatusCodes.Status404NotFound);

            // Đã ở trong phòng này thì trả lại vé cũ để vào lại
            if (phong.NguoiChoi.TryGetValue(taiKhoanId, out var cho))
                return new(new(phong.Ma, cho.Ma, cho.Phe.ToString()), null, StatusCodes.Status200OK, false, phong);

            if (PhongDangO(taiKhoanId) is { } cu) return DangOPhongKhac(cu);
            if (phong.Van.ThamGia(tenNguoi) is not { } ve)
                return new(null, "Phòng đã đầy", StatusCodes.Status409Conflict);

            phong.NguoiChoi[taiKhoanId] = (ve.Ma, ve.Phe);
            phong.HoatDongCuoi = BayGio;
            return new(new(phong.Ma, ve.Ma, ve.Phe.ToString()), null, StatusCodes.Status200OK, true, phong);
        }
    }

    /// <summary>Vào phòng chơi tiếp của ván này, chưa có thì mở phòng riêng tư mới dựng lại thế cờ.</summary>
    public KetQuaVaoCho ChoiTiep(int taiKhoanId, string tenNguoi, VanTamDung luu)
    {
        lock (_khoa)
        {
            var dangMo = kho.TatCa().FirstOrDefault(p => p.Van.MaVan == luu.MaVan && !p.Van.DaXong);
            if (dangMo is not null) return ThamGia(taiKhoanId, tenNguoi, dangMo.Ma);
            if (PhongDangO(taiKhoanId) is { } cu) return DangOPhongKhac(cu);

            var phong = kho.TaoPhong("Chơi tiếp ván tạm dừng", riengTu: true);
            phong.ChuPhong = tenNguoi;
            phong.Van.KhoiPhuc(new(luu.MaVan, luu.TenDo, luu.TenDen, luu.CacNuocDi, 0, luu.GioDoMs, luu.GioDenMs));
            var (ma, phe) = phong.Van.ThamGia(tenNguoi)!.Value;
            phong.NguoiChoi[taiKhoanId] = (ma, phe);
            return new(new(phong.Ma, ma, phe.ToString()), null, StatusCodes.Status200OK, true, phong);
        }
    }

    /// <summary>Rời phòng. Đang chơi mà rời thì xử đầu hàng. Trả về null nếu không ở trong phòng.</summary>
    public Phong? Roi(int taiKhoanId, string maPhong)
    {
        lock (_khoa)
        {
            if (kho.Tim(maPhong) is not { } phong || !phong.NguoiChoi.TryGetValue(taiKhoanId, out var cho))
                return null;

            if (phong.Van.DongNeuDangCho()) // chưa có đối thủ thì đóng phòng luôn
            {
                kho.Xoa(phong.Ma);
                phong.NguoiChoi.Clear();
                return phong;
            }

            phong.Van.DauHang(cho.Ma); // ván đã xong thì lệnh này không làm gì
            phong.NguoiChoi.TryRemove(taiKhoanId, out _);
            phong.CoNguoiRoi = true;
            if (phong.NguoiChoi.IsEmpty) kho.Xoa(phong.Ma);
            return phong;
        }
    }

    private static KetQuaVaoCho DangOPhongKhac(Phong cu) =>
        new(null, $"Bạn đang ở phòng {cu.Ma}, hãy rời phòng đó trước", StatusCodes.Status409Conflict);
}
