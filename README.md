<p align="center">
  <img src="docs/images/eventseat.svg" width="100%" alt="EventSeat · Hệ thống đặt vé sự kiện · UIT SE347">
</p>

<p align="center">
  <strong>Chọn ghế trên sơ đồ, giữ chỗ tối đa 10 phút và nhận vé QR để vào cửa.</strong><br>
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
  <a href="#stress-lab">Stress Lab</a> &nbsp;·&nbsp;
  <a href="docs/UI_UX.md">Giao diện</a> &nbsp;·&nbsp;
  <a href="docs/DIAGRAMS.md">Sơ đồ nghiệp vụ</a> &nbsp;·&nbsp;
  <a href="docs/ARCHITECTURE.md">Kiến trúc</a> &nbsp;·&nbsp;
  <a href="#kiểm-thử-và-tài-liệu">Kiểm thử</a>
</p>

![Sơ đồ EventSeat với ba vùng giá, ghế B3 đang chọn và tổng tiền 450.000 đồng](docs/images/seats.png)

## EventSeat hoạt động thế nào?

Hai người cùng chọn B3, ai sẽ nhận được vé? **Chọn ghế** chỉ cập nhật giỏ vé trên trình duyệt. Khi khách nhấn **Giữ ghế**, PostgreSQL kiểm tra lại toàn bộ nhóm ghế trong một giao dịch. SignalR báo cho các phiên đang xem cùng suất để tải trạng thái mới.

| Bước | Trải nghiệm |
|---|---|
| Chọn và giữ | Mỗi tài khoản được tối đa **4 ghế mỗi suất** theo mặc định, tính cả vé đã mua và ghế đang giữ trên mọi tab. Admin có thể chọn 2, 4, 6 hoặc 8 ghế khi tạo hoặc sửa sự kiện. Thời gian giữ tối đa 10 phút. |
| Xác nhận | Mỗi ghế nhận một vé QR. Gửi lại yêu cầu xác nhận cho cùng lượt giữ trả về đơn đã tạo. |
| Vào cửa | Admin quét QR bằng camera hoặc dán mã. Vé quét lại hiển thị giờ vào cửa lần đầu. |

Ứng dụng dùng ASP.NET Core MVC 10, Razor, Identity, EF Core và PostgreSQL 17. Thanh toán được mô phỏng. Doanh thu trên dashboard là tổng giá trị các đơn đã xác nhận.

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
| 2 | Mở cùng suất ở cả hai cửa sổ. Chọn 1–4 ghế với hạn mức mặc định và giữ ở cửa sổ đầu. | Cửa sổ đầu có đồng hồ đếm ngược. Cửa sổ thứ hai thấy ghế đang được giữ. |
| 3 | Xác nhận đơn, mở [Vé của tôi](http://127.0.0.1:8080/my-tickets) rồi chọn một vé. | Mỗi ghế có một vé. Chọn **Sao chép mã check-in** khi đã cấu hình QR. |
| 4 | Ở cửa sổ thứ hai, đăng nhập Admin và mở [Check-in](http://127.0.0.1:8080/admin/checkin). Chọn đúng suất. Nếu thử vé tương lai ở Development, đánh dấu **Thử ngoài giờ**. Quét QR hoặc dán cùng mã hai lần. | Lần đầu ghi nhận giờ vào cửa. Lần thứ hai báo vé đã dùng. |
| 5 | Mở [Đơn hàng](http://127.0.0.1:8080/admin/orders) và [Dashboard](http://127.0.0.1:8080/admin/dashboard). | Đối chiếu số đơn, số vé và doanh thu theo cùng bộ lọc. Có thể xuất CSV từ danh sách đơn. |

Khi tạo database mới, hệ thống tạo danh mục mẫu và chưa có lịch sử mua vé. Để kiểm tra doanh thu và check-in, hãy tạo đơn bằng tài khoản khách rồi đăng nhập Admin ở cửa sổ khác.

Năm sự kiện công khai diễn lúc 19:00 giờ Việt Nam, sau ngày khởi tạo lần lượt 7, 14, 21, 30 và 45 ngày. Mỗi suất đóng bán trước 30 phút. Chạy lại khởi tạo giữ nguyên lịch cũ và các vé đã phát hành.

## Thiết kế sơ đồ và soát vé

Trong [Quản lý sự kiện](http://127.0.0.1:8080/admin/events), mở một bản nháp → **Thêm suất diễn**. Sơ đồ mặc định có 60 ghế. Chọn Mini (24), Standard (60), Premium (96), Large (180) hoặc tự đặt kích thước đến 300 ghế. Chọn hàng để áp giá, ẩn ghế rồi bấm **Xem như khách**. Tổng tiền nếu bán hết chỉ tính ghế mở bán. Với địa điểm có sẵn, quản trị viên chọn ghế và chỉnh giá trên sơ đồ gốc.

![Tạo 60 ghế với ba vùng giá trong trang quản trị](docs/images/builder.png)

Tại cửa, Admin chọn đúng suất trước khi quét. Cổng mở từ 2 giờ trước đến 4 giờ sau giờ bắt đầu. Vé sai sự kiện, sai suất hoặc ngoài giờ không bị ghi nhận đã dùng. Tùy chọn **Thử ngoài giờ** chỉ có trong Development và vẫn ghi nhận lượt sử dụng thật. Xem [sơ đồ nghiệp vụ](docs/DIAGRAMS.md).

## Điều hành bán vé

Khi cần dừng nhận khách mới, vào **Quản trị sự kiện → Chi tiết → Tạm ngừng bán**. Trang sự kiện vẫn hiển thị. Khách đang giữ ghế còn hạn vẫn xác nhận được và nhân viên vẫn soát vé được. Chọn **Mở bán lại** khi còn suất trong hạn bán.

**Lưu trữ** sẽ ẩn sự kiện vĩnh viễn. Hộp thoại cho biết số ghế đang giữ và số suất, đơn, vé bị ảnh hưởng. Hệ thống chặn lưu trữ đến khi hết lượt giữ và đã qua 4 giờ sau giờ bắt đầu của mọi suất có vé.

[Dashboard](http://127.0.0.1:8080/admin/dashboard) có bộ lọc 7 ngày, 30 ngày và khoảng ngày tùy chọn theo giờ Việt Nam. Doanh thu và số vé trong kỳ tính theo ngày xác nhận đơn. Tỷ lệ lấp đầy và check-in dùng toàn bộ dữ liệu của các suất được chọn.

![Dashboard quản trị với số liệu thử nghiệm](docs/images/dashboard.png)

## Stress Lab

Đăng nhập Admin, mở [Stress Lab](http://127.0.0.1:8080/admin/stress-lab), chọn suất, ghế trống và mức tải **10, 25, 50 hoặc 100**. Chỉ chạy trên dữ liệu thử vì các giao dịch thực sự giữ ghế trong lúc đo.

![Live Monitor với 100 yêu cầu tranh ghế A1 và lịch sử bốn lượt chạy](docs/images/stress-lab.png)

Trong lượt 100 yêu cầu ở trên, một giao dịch giữ được A1, 99 giao dịch gặp xung đột dự kiến và không có lỗi. Chọn một ô để xem độ trễ của yêu cầu đó. Mở lịch sử để so sánh thời gian tranh ghế giữa các lượt chạy và tải CSV. Sau mỗi lượt, ứng dụng dọn dữ liệu giữ thử và tải lại sơ đồ.

Stress Lab chạy nhiều giao dịch từ một phiên Admin. Xem [kế hoạch kiểm thử](docs/TEST_PLAN.md) để thử với nhiều phiên HTTP độc lập và [cơ chế khóa ghế](docs/adr/002-seat-concurrency.md) để hiểu cách ngăn bán trùng.

## Kiểm thử và tài liệu

Bản Release trên máy phát triển đạt **98/98 kiểm thử xUnit** với PostgreSQL. [Kết quả kiểm thử](docs/TEST_RESULTS.md) ghi riêng các lần kiểm tra trên Chrome và mốc CI trước đó. [GitHub Actions](https://github.com/NguyenAn1027/EventSeat/actions/workflows/ci.yml) hiển thị trạng thái của các commit đã đẩy lên GitHub.

| Nội dung | Tài liệu |
|---|---|
| Phạm vi và cách sử dụng | [Yêu cầu](docs/REQUIREMENTS.md) · [Luồng giao diện](docs/UI_UX.md) |
| Thiết kế | [Kiến trúc và chạy .NET local](docs/ARCHITECTURE.md) · [Mô hình dữ liệu](docs/ERD.md) · [HTTP API và SignalR](docs/API.md) |
| Phân tích nghiệp vụ | [18 ca sử dụng và 5 đặc tả](docs/USE_CASES.md) · [Vòng đời sự kiện](docs/diagrams/event-lifecycle.svg) |
| Quyết định kỹ thuật | [Nền tảng](docs/adr/001-stack-and-architecture.md) · [Giữ ghế](docs/adr/002-seat-concurrency.md) · [QR và check-in](docs/adr/003-ticketing-qr.md) |
| Quá trình thực hiện | [Các hạng mục và pull request](docs/TEAM_CONTRIBUTIONS.md) |
