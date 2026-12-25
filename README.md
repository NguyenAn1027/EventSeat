<p align="center">
  <img src="docs/images/eventseat.svg" width="100%" alt="EventSeat · Hệ thống đặt vé sự kiện · UIT SE347">
</p>

<p align="center">
  <strong>Chọn ghế trên sơ đồ, giữ chỗ trong 5 phút và nhận vé QR để vào cửa.</strong><br>
  Đồ án SE347 · Công nghệ web và ứng dụng · Trường Đại học Công nghệ Thông tin, ĐHQG TP.HCM
</p>

<p align="center">
  <a href="https://github.com/NguyenAn1027/EventSeat/actions/workflows/ci.yml"><img src="https://github.com/NguyenAn1027/EventSeat/actions/workflows/ci.yml/badge.svg?branch=main" alt="EventSeat CI"></a>
  <img src="https://img.shields.io/badge/ASP.NET_Core-10-512BD4?logo=dotnet&amp;logoColor=white" alt="ASP.NET Core 10">
  <img src="https://img.shields.io/badge/PostgreSQL-17-336791?logo=postgresql&amp;logoColor=white" alt="PostgreSQL 17">
  <img src="https://img.shields.io/badge/Docker-Compose-087CC1?logo=docker&amp;logoColor=white" alt="Docker Compose">
</p>

<p align="center">
  <a href="#chạy-bằng-docker-compose"><strong>Chạy dự án</strong></a> &nbsp;·&nbsp;
  <a href="#thử-từ-lúc-chọn-ghế-đến-khi-vào-cửa">Thử đặt vé</a> &nbsp;·&nbsp;
  <a href="docs/UI_UX.md">Giao diện</a> &nbsp;·&nbsp;
  <a href="docs/ARCHITECTURE.md">Kiến trúc</a> &nbsp;·&nbsp;
  <a href="#kiểm-thử-và-tài-liệu">Kiểm thử</a>
</p>

![Trang chủ EventSeat với nút Khám phá sự kiện](docs/images/home.png)

## EventSeat hoạt động thế nào?

| Chọn ghế | Xác nhận đơn | Check-in |
| --- | --- | --- |
| Khách xem sơ đồ theo suất và chọn 1–8 ghế. Khi nhiều người cùng giữ một ghế, PostgreSQL chỉ cho một giao dịch thành công. | Hệ thống mô phỏng thanh toán và phát một vé QR cho mỗi ghế. Gửi lại yêu cầu xác nhận vẫn trả về cùng đơn. | Admin kiểm tra mã vé tại cửa. Hệ thống ghi giờ vào lần đầu và cảnh báo nếu vé đã dùng. |

Ứng dụng dùng ASP.NET Core MVC và Razor để hiển thị trang, JavaScript Fetch để cập nhật danh mục và sơ đồ ghế, Identity để phân quyền và Entity Framework Core để truy cập PostgreSQL. Doanh thu trên dashboard là tổng giá trị các đơn đã xác nhận trong mô phỏng.

## Chạy bằng Docker Compose

Cần Docker Engine hoặc Docker Desktop có Compose. Chạy tại thư mục chứa `EventSeat.slnx`.

1. Sao chép `.env.example` thành `.env` nếu chưa có. Trên PowerShell dùng `Copy-Item .env.example .env` cho bản clone mới.
2. Điền cấu hình bên dưới. Để thử đủ quy trình mua vé và check-in, hãy cấu hình cả tài khoản Admin và khóa QR trước khi khởi động.
3. Chạy các lệnh sau.

```sh
docker compose config --quiet
docker compose up --build --detach
docker compose ps --all
```

| Biến trong `.env` | Cách đặt |
|---|---|
| `POSTGRES_PASSWORD` | Mật khẩu riêng cho PostgreSQL local. Đây là biến bắt buộc. |
| `SEED_ADMIN_EMAIL`, `SEED_ADMIN_PASSWORD` | Điền cả hai để tạo Admin hoặc để trống cả hai. Dùng email riêng và mật khẩu từ 10 ký tự có chữ hoa, chữ thường, chữ số và ký tự đặc biệt. |
| `TICKET_QR_KEY_ID` | Ví dụ `local-v1`. Cho phép 1–32 chữ cái ASCII, chữ số, dấu gạch ngang hoặc gạch dưới. |
| `TICKET_QR_SIGNING_KEY` | Chuỗi Base64 của ít nhất 32 byte ngẫu nhiên. Có thể tạo một lần bằng `openssl rand -base64 32`. Giữ nguyên khóa và mã khóa khi khởi động lại. |

Đặt giá trị chứa ký tự `$` trong dấu nháy đơn trong `.env`. Chỉ chia sẻ file mẫu. Khi `db` sẵn sàng, `init` áp dụng migration, tạo dữ liệu mẫu rồi thoát với mã 0. Sau đó `web` khởi động.

Mở [trang chủ](http://127.0.0.1:8080/) và kiểm tra [readiness](http://127.0.0.1:8080/health/ready). Nếu chưa vào được, xem `docker compose logs db init web`. Dùng `docker compose down` để dừng và giữ lại dữ liệu trong volume.

## Thử từ lúc chọn ghế đến khi vào cửa

Dùng hai cửa sổ trình duyệt có phiên đăng nhập riêng, chẳng hạn một cửa sổ thường và một cửa sổ riêng tư.

| Bước | Thao tác | Kết quả cần quan sát |
|---|---|---|
| 1 | Đăng ký tài khoản khách hàng, vào [Sự kiện](http://127.0.0.1:8080/Events) và lọc theo ngày hoặc thể loại. | Danh sách cập nhật tại chỗ. Bản cài mới có 5 sự kiện công khai và 1 bản nháp chỉ Admin thấy. |
| 2 | Mở suất còn bán, chọn 1–8 ghế và giữ ghế. | Đồng hồ đếm ngược tối đa 5 phút. Có thể trả ghế trước khi xác nhận. |
| 3 | Xác nhận đơn, mở [Vé của tôi](http://127.0.0.1:8080/my-tickets) rồi chọn một vé. | Mỗi ghế có một vé. Chọn **Sao chép mã check-in** khi đã cấu hình QR. |
| 4 | Ở cửa sổ thứ hai, đăng nhập Admin và dán mã vào [Check-in](http://127.0.0.1:8080/admin/checkin) hai lần. | Lần đầu ghi nhận giờ vào cửa. Lần thứ hai báo vé đã dùng. |
| 5 | Mở [Đơn hàng](http://127.0.0.1:8080/admin/orders) và [Dashboard](http://127.0.0.1:8080/admin/dashboard). | Đối chiếu số đơn, số vé và doanh thu theo cùng bộ lọc. Có thể xuất CSV từ danh sách đơn. |

Dữ liệu mẫu dùng lịch cố định vào tháng 1/2027. Nếu đã đóng bán, vào [Quản lý sự kiện](http://127.0.0.1:8080/admin/events), tạo sự kiện nháp, thêm suất tương lai cùng ghế và giá rồi công bố.

## Hai người cùng giữ một ghế thì sao?

Sơ đồ ghế cập nhật định kỳ nên hai trình duyệt có thể cùng thấy một ghế trống. Khi nhận yêu cầu, máy chủ khóa các dòng ghế theo thứ tự ID, đọc giờ PostgreSQL rồi kiểm tra lại toàn bộ nhóm. Nếu một ghế đã có người giữ hoặc đã bán, giao dịch bị hủy và trả `409 SEAT_UNAVAILABLE`. Khi xác nhận, ràng buộc duy nhất trên ghế của suất diễn ngăn phát vé thứ hai.

Có thể quan sát tranh chấp ở [Stress Lab](http://127.0.0.1:8080/admin/stress-lab) bằng tài khoản Admin trên dữ liệu thử. Xem [giao thức khóa](docs/adr/002-seat-concurrency.md) và [kiểm thử nhiều phiên HTTP](docs/TEST_PLAN.md).

## Kiểm thử và tài liệu

Tại [4cdefec](https://github.com/NguyenAn1027/EventSeat/commit/4cdefece7812ec37defb583f0a7bd7890d9bcef8), bản Release trên máy phát triển đạt **84/84 test xUnit**. [GitHub Actions](https://github.com/NguyenAn1027/EventSeat/actions/runs/51723942354) đã chạy thành công cả kiểm thử PostgreSQL và Docker Compose. Xem [phạm vi đã kiểm chứng](docs/TEST_RESULTS.md) và [cách chạy lại](docs/TEST_PLAN.md).

| Nội dung | Tài liệu |
|---|---|
| Phạm vi và cách sử dụng | [Yêu cầu](docs/REQUIREMENTS.md) · [Luồng giao diện](docs/UI_UX.md) |
| Thiết kế | [Kiến trúc và chạy .NET local](docs/ARCHITECTURE.md) · [Mô hình dữ liệu](docs/ERD.md) · [HTTP API](docs/API.md) |
| Quyết định kỹ thuật | [Nền tảng](docs/adr/001-stack-and-architecture.md) · [Giữ ghế](docs/adr/002-seat-concurrency.md) · [QR và check-in](docs/adr/003-ticketing-qr.md) |
| Quá trình thực hiện | [Các hạng mục và pull request](docs/TEAM_CONTRIBUTIONS.md) |
