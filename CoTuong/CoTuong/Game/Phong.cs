namespace CoTuong.Game;

/// <summary>Một phòng chơi, mỗi phòng có đúng một ván cờ.</summary>
public class Phong(string ma, string ten, bool riengTu, DateTime taoLuc, VanCo van)
{
    public string Ma { get; } = ma;
    public string Ten { get; } = ten;

    /// <summary>Phòng riêng tư không hiện trong danh sách, chỉ vào được bằng mã hoặc link mời.</summary>
    public bool RiengTu { get; } = riengTu;

    public DateTime TaoLuc { get; } = taoLuc;

    /// <summary>Lần cuối có người vào hoặc đi quân, dùng để dọn phòng bỏ trống.</summary>
    public DateTime HoatDongCuoi { get; set; } = taoLuc;
    public VanCo Van { get; } = van;
}
