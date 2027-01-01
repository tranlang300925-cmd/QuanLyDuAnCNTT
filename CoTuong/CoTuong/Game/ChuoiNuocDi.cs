namespace CoTuong.Game;

public record NuocTrongVan(int SoThuTu, string Phe, int TuHang, int TuCot, int DenHang, int DenCot);

/// <summary>Đổi danh sách nước đi sang chuỗi lưu trong database (ví dụ "71-74 01-22") và ngược lại.</summary>
public static class ChuoiNuocDi
{
    public static string Ghi(IEnumerable<NuocDi> cacNuoc) =>
        string.Join(" ", cacNuoc.Select(n => $"{n.Tu.Hang}{n.Tu.Cot}-{n.Den.Hang}{n.Den.Cot}"));

    public static List<NuocDi> Doc(string chuoi) =>
        chuoi.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(n => new NuocDi(new(n[0] - '0', n[1] - '0'), new(n[3] - '0', n[4] - '0')))
            .ToList();

    /// <summary>Thêm số thứ tự và bên đi (Đỏ luôn đi trước) để gửi cho trình duyệt.</summary>
    public static List<NuocTrongVan> DanhSo(IEnumerable<NuocDi> cacNuoc) =>
        cacNuoc.Select((n, i) => new NuocTrongVan(
            i + 1, (i % 2 == 0 ? Phe.Do : Phe.Den).ToString(), n.Tu.Hang, n.Tu.Cot, n.Den.Hang, n.Den.Cot)).ToList();
}
