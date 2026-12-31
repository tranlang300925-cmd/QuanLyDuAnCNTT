using CoTuong.Game;
using Microsoft.Extensions.Time.Testing;

namespace CoTuong.Tests;

/// <summary>Một ván đủ hai người để test trực tiếp, không cần server.</summary>
public class VanThu
{
    public FakeTimeProvider DongHo { get; } = new();
    public VanCo Van { get; }
    public string Do { get; }
    public string Den { get; }

    public VanThu(int? phut = 5)
    {
        Van = new VanCo(DongHo, phut is { } p ? TimeSpan.FromMinutes(p) : null);
        Do = Van.ThamGia("Đỏ")!.Value.Ma;
        Den = Van.ThamGia("Đen")!.Value.Ma;
    }

    public (NuocDaDi? Nuoc, string? Loi) Di(string ma, int tuHang, int tuCot, int denHang, int denCot) =>
        Van.Di(ma, new NuocDi(new(tuHang, tuCot), new(denHang, denCot)));
}
