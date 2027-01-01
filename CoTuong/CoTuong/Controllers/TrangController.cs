using Microsoft.AspNetCore.Mvc;

namespace CoTuong.Controllers;

/// <summary>Các trang giao diện. Dữ liệu và kiểm tra đăng nhập nằm ở API, trang chỉ gọi API.</summary>
public class TrangController : Controller
{
    [HttpGet("/dang-ky")] public IActionResult DangKy() => View();
    [HttpGet("/dang-nhap")] public IActionResult DangNhap() => View();
    [HttpGet("/quen-mat-khau")] public IActionResult QuenMatKhau() => View();
    [HttpGet("/xac-thuc")] public IActionResult XacThuc() => View();
    [HttpGet("/phong")] public IActionResult DanhSachPhong() => View();
    [HttpGet("/phong/{ma}")] public IActionResult Phong(string ma) => View(model: ma);
    [HttpGet("/choi-voi-may")] public IActionResult ChoiVoiMay() => View();
    [HttpGet("/lich-su")] public IActionResult LichSu() => View();
    [HttpGet("/lich-su/{maVan:guid}")] public IActionResult XemLai(Guid maVan) => View(model: maVan);
}
