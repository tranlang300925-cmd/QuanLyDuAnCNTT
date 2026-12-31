using System.Collections.Concurrent;

namespace CoTuong.DichVu;

/// <summary>Chống spam chat: mỗi người tối đa 5 tin trong 5 giây.</summary>
public class GioiHanGui(TimeProvider dongHo)
{
    private const int SoTin = 5;
    private static readonly TimeSpan KhoangThoiGian = TimeSpan.FromSeconds(5);
    private readonly ConcurrentDictionary<int, Queue<DateTimeOffset>> _lanGui = new();

    public bool ChoPhep(int taiKhoanId)
    {
        var hang = _lanGui.GetOrAdd(taiKhoanId, _ => new());
        lock (hang)
        {
            var bayGio = dongHo.GetUtcNow();
            while (hang.Count > 0 && bayGio - hang.Peek() >= KhoangThoiGian) hang.Dequeue();
            if (hang.Count >= SoTin) return false;
            hang.Enqueue(bayGio);
            return true;
        }
    }
}
