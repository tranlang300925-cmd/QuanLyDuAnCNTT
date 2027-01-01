# QuanLyDuAnCNTT
Quản lý dự án CNTT - Web đánh cờ tướng


## Chạy thử

Cần .NET 10 SDK.

```
cd CoTuong/CoTuong
dotnet run --launch-profile http
```

Mở http://localhost:5100, đăng ký, rồi lấy link xác thực in ở cửa sổ đang chạy server (email giả lập).
Muốn chơi thử hai người thì mở hai tab, mỗi tab đăng nhập một tài khoản.

| Trang | Việc |
|---|---|
| `/dang-ky`, `/dang-nhap`, `/quen-mat-khau` | Tài khoản |
| `/phong`, `/phong/{maPhong}` | Danh sách phòng, phòng chờ và ván hai người |
| `/choi-voi-may` | Ván với máy |

Thời gian mỗi bên: ván hai người chọn 50 giây, 1 phút hoặc 5 phút; ván với máy cố định 2 phút.
Mỗi bên không được chiếu tướng 3 nước liên tiếp.

Database là file `cotuong.db` tự tạo khi chạy. Khi cấu trúc bảng thay đổi thì xóa file này để tạo lại.

Chạy test: `cd CoTuong` rồi `dotnet test`.

## API cần đăng nhập

Gửi header `Authorization: Bearer <token>` (token lấy từ `POST /api/tai-khoan/dang-nhap`).

| API | Việc |
|---|---|
| `POST /api/tai-khoan/dang-ky`, `GET /xac-thuc`, `POST /dang-nhap`, `/dang-xuat`, `/quen-mat-khau`, `/dat-lai-mat-khau` | Tài khoản |
| `GET`/`POST /api/phong`, `GET /cua-toi`, `GET /{maPhong}`, `POST /{maPhong}/tham-gia`, `/roi` | Phòng (mỗi người chỉ ở một phòng) |
| `GET`/`POST /api/loi-moi`, `POST /{id}/tra-loi` | Mời bạn theo tên, nhận qua hub `/hub/sanh` |
| `GET`/`POST /api/chat/{maPhong}` | Chat chữ, tin mới phát qua hub `/hub/van-co` tên `TinNhan` (hiển thị bằng `textContent`) |
| `POST /api/van-co/{maPhong}/nuoc-di`, `/dau-hang`, `/xin-hoa`, `/tra-loi-hoa`, `/van-moi` | Ván với người |
| `GET /api/van-co/{maPhong}/nuoc-hop-le` | Các ô quân đang chọn đi được |
| `POST /api/van-may`, `GET /{ma}`, `GET /{ma}/nuoc-hop-le`, `POST /{ma}/nuoc-di`, `/dau-hang` | Ván với máy |
| `GET /api/van-co/{maPhong}` | Bàn cờ, giờ còn lại và các nước đã đi của phòng |
| `GET /api/lich-su?trang=&ketQua=&loaiVan=`, `GET /api/lich-su/{maVan}` | Lịch sử ván (20 ván mỗi trang), xem lại một ván |
| `GET /api/van-tam-dung`, `GET /{maVan}`, `POST /{maVan}/choi-tiep` | Ván đang tạm dừng, mở lại phòng và mời đối thủ chơi tiếp |
| `POST /api/van-co/{maPhong}/xin-tam-dung`, `/tra-loi-tam-dung` | Tạm dừng ván khi hai bên đồng ý |
| `POST /api/van-may/{ma}/tam-dung`, `/api/van-may/tiep-tuc/{maVan}` | Tạm dừng và chơi tiếp ván với máy |

`ketQua` là `thang`, `thua` hoặc `hoa`. `loaiVan` là `nguoi` hoặc `may`.

## Job chạy nền

Tài khoản chưa xác thực sau 24 giờ bị xóa, quét mỗi 60 phút (đổi bằng `DonTaiKhoan:ChuKyPhut` trong `appsettings.json`).

Ván đã kết thúc quá 90 ngày bị xóa cùng chat của ván đó, chạy lúc server bật và mỗi ngày lúc 3 giờ sáng (đổi bằng `DonVanCu:GioChay`). Ván đang chơi và tạm dừng không bị xóa.

Ván đang chơi được tự lưu sau mỗi nước. Server tắt giữa chừng thì lần bật sau ván đó nằm trong danh sách tạm dừng.
