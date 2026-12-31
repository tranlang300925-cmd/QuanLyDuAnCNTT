# QuanLyDuAnCNTT
Quản lý dự án CNTT - Web đánh cờ tướng


## Chạy thử

Cần .NET 10 SDK.

```
cd CoTuong/CoTuong
dotnet run --launch-profile http
```

Mở http://localhost:5100/thu-tai-khoan.html, đăng ký, rồi lấy link xác thực in ở cửa sổ đang chạy server (email giả lập).
Muốn chơi thử hai người thì mở hai tab, mỗi tab đăng nhập một tài khoản.

Database là file `cotuong.db` tự tạo khi chạy. Khi cấu trúc bảng thay đổi thì xóa file này để tạo lại.

Chạy test: `cd CoTuong` rồi `dotnet test`.

## API cần đăng nhập

Gửi header `Authorization: Bearer <token>` (token lấy từ `POST /api/tai-khoan/dang-nhap`).

| API | Việc |
|---|---|
| `POST /api/tai-khoan/dang-ky`, `GET /xac-thuc`, `POST /dang-nhap`, `/dang-xuat`, `/quen-mat-khau`, `/dat-lai-mat-khau` | Tài khoản |
| `/api/phong` | Danh sách, tạo, tham gia phòng |
| `POST /api/van-co/{maPhong}/nuoc-di`, `/dau-hang`, `/xin-hoa`, `/tra-loi-hoa`, `/van-moi` | Ván với người |
| `POST /api/van-may`, `GET /{ma}`, `GET /{ma}/nuoc-hop-le`, `POST /{ma}/nuoc-di`, `/dau-hang` | Ván với máy |
| `GET /api/van-co/{maPhong}` | Bàn cờ, giờ còn lại và các nước đã đi của phòng |
| `GET /api/lich-su?trang=&ketQua=&loaiVan=`, `GET /api/lich-su/{maVan}` | Lịch sử ván (20 ván mỗi trang), xem lại một ván |
| `GET /api/van-tam-dung`, `GET /{maVan}` | Ván đang tạm dừng (có dữ liệu sau khi làm SCRUM-23) |

`ketQua` là `thang`, `thua` hoặc `hoa`. `loaiVan` là `nguoi` hoặc `may`.

## Job chạy nền

Tài khoản chưa xác thực sau 24 giờ bị xóa, quét mỗi 60 phút (đổi bằng `DonTaiKhoan:ChuKyPhut` trong `appsettings.json`).
