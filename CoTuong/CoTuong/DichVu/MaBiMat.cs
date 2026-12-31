using System.Security.Cryptography;
using System.Text;

namespace CoTuong.DichVu;

/// <summary>Sinh mã ngẫu nhiên khó đoán và băm trước khi lưu.</summary>
public static class MaBiMat
{
    public static string TaoMoi() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    public static string Bam(string ma) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(ma)));
}
