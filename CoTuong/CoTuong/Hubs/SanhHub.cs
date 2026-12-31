using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CoTuong.Hubs;

/// <summary>Kênh riêng cho từng người, để nhận "LoiMoi" và "TraLoiMoi" khi đang ở bất kỳ trang nào.</summary>
[Authorize]
public class SanhHub : Hub;
