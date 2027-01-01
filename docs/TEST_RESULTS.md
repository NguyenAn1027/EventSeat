# Kết quả kiểm thử EventSeat

## Hạn mức ghế và thời gian giữ · 01/01/2027

- Build Release trên Windows với PostgreSQL 17 đạt 0 lỗi, 0 cảnh báo. Cả 98 kiểm thử xUnit đều đạt, không bỏ qua ca nào.
- Kiểm thử các mức 2, 4, 6 và 8 ghế, từ chối cấu hình sai, xử lý yêu cầu đồng thời và tính cả vé đã mua lẫn ghế đang giữ trên từng suất. Lượt giữ mới kéo dài tối đa 10 phút và kết thúc sớm khi suất đóng bán.
- Docker Compose chạy trên bản sao chỉ gồm các file dự kiến đưa lên GitHub. Đạt 5/5 nhóm HTTP cơ bản và 11/11 nhóm nghiệp vụ có QR. Sau khi tạo lại container với cùng volume và khóa ký, đơn hàng, vé và mã QR vẫn khớp.

Các kết quả trên được chạy tại máy phát triển. Xem [GitHub Actions](https://github.com/NguyenAn1027/EventSeat/actions/workflows/ci.yml) để kiểm tra từng commit đã push.

## Kiểm tra local ngày 31/12/2026

Bản Release trên Windows, .NET SDK 10.0.403 và PostgreSQL 17. Các lần thử ghi dữ liệu dùng cơ sở dữ liệu riêng. Kết quả này chưa xác nhận trạng thái GitHub Actions của các thay đổi local.

| Hạng mục | Kết quả |
|---|---|
| Build và xUnit | 0 lỗi, 0 cảnh báo. Đạt 93/93 trong lần chạy cuối, không bỏ qua ca nào. |
| Vòng đời | Kiểm tra quyền tạm ngừng và mở lại, xác nhận trong khi tạm ngừng, tranh chấp lưu trữ, vé đã quét và lượt giữ hết hạn. |
| Dashboard | Đối chiếu tổng đơn và vé với SQL tại ranh giới ngày UTC+7. Kiểm tra số vé chưa quét, mẫu số bằng 0, ghế đã hết hạn giữ và bộ lọc qua Fetch. |
| Compose và HTTP | 5/5 nhóm cơ bản, 11/11 nhóm nghiệp vụ có QR. Đơn, vé và QR giữ nguyên sau khi tạo lại container với cùng volume và khóa ký. |
| Chrome | Kiểm tra bốn mẫu ghế, vùng giá, ẩn, hoàn tác, làm lại, xem trước, đổi địa điểm và lưu suất. Kiểm tra chiều rộng 390, 768, 1366 và 1920 px. |
| Stress Lab | 10, 25, 50, 100 giao dịch cùng tranh một ghế. Mỗi mức có đúng một thành công, còn lại xung đột, không có lỗi. |
| 50 phiên HTTP riêng | 1 phản hồi 201, 49 phản hồi 409, không có 5xx. Đối chiếu SQL thành công với pool 60 kết nối. |
| SignalR và camera | Trình duyệt thứ hai thấy ghế chuyển từ trống sang giữ, trả rồi bán. Camera mô phỏng đọc QR, lần quét thứ hai trả already_used. Chưa thử thiết bị vật lý. |

Các mục dưới đây lưu kết quả của các phiên bản trước. Số nhóm HTTP thay đổi khi gộp các kiểm tra và thay luồng lưu trữ vé còn hiệu lực bằng luồng tạm ngừng bán.

## Live Monitor, đồng bộ ghế và check-in

Lần chạy Release ở đợt này trên PostgreSQL 17 hoàn tất trong 57 giây, đạt 90/90 kiểm thử xUnit, bao gồm kiểm tra quyền kết nối Live Monitor của User và Admin.

Các kết quả dưới đây đến từ đợt kiểm tra riêng trên Chrome với dữ liệu thử. Mỗi yêu cầu phát một thông báo khi bắt đầu và một thông báo khi kết thúc.

| Mức tải | Giữ được | Xung đột | Lỗi | Thông báo nhận được |
|---:|---:|---:|---:|---:|
| 10 | 1 | 9 | 0 | 20 |
| 25 | 1 | 24 | 0 | 50 |
| 50 | 1 | 49 | 0 | 100 |
| 100 | 1 | 99 | 0 | 200 |

- Live Monitor hiện đúng kết quả từng ô. Lịch sử có 4 lượt và CSV có 185 dòng dữ liệu. Khi chặn thư viện SignalR, báo cáo cuối vẫn khôi phục đủ kết quả ở mức 10.
- Hai phiên độc lập thấy các thay đổi giữ, trả và đặt ghế. Sau khi chủ động đóng WebSocket, phiên quan sát kết nối lại và nhận được thông báo kể cả khi tắt polling. Phiên chặn SignalR vẫn nhận thay đổi qua polling.
- Camera mô phỏng phát hình QR do EventSeat cấp. Lần đầu trả về `ok`, lần hai trả về `already_used` và số vé đã vào cửa giữ nguyên. Đã kiểm tra tắt camera, từ chối cấp quyền và nhập mã sai. Chưa thử camera vật lý.

## Đợt kiểm tra sơ đồ, hạn mức và soát vé

- Bốn kiểm thử xUnit bổ sung bao phủ lịch mẫu, giới hạn 8 ghế khi hai nhóm rời nhau cùng được yêu cầu, giới hạn tần suất và việc đối chiếu suất, giờ cùng hai lần quét đồng thời.
- Chrome tạo 60 ghế, áp 3 mức giá, ẩn và hoàn tác, thử vượt 300 ghế, đổi địa điểm, lưu và mở lại. Đã kiểm tra chiều rộng 390 px.
- Đã xác nhận từ chối vé đến sớm, kiểm tra tùy chọn ngoài giờ ở Development bằng camera mô phỏng và đối chiếu số vé theo suất. Chưa xác minh thiết bị camera vật lý.

## Kiểm tra Compose và HTTP smoke

Đã tái hiện lỗi trên bản cũ khi script tìm lớp CSS `showtime`. Bản sửa kiểm tra liên kết giữa nút chọn suất và API ghế. Kết quả dưới đây đo trên máy phát triển với Docker Compose, PostgreSQL 17 và Python 3.12.10. Cổng HTTP của Compose được đổi sang 5083 để tách khỏi ứng dụng demo.

| Hạng mục | Kết quả |
|---|---|
| Release | 0 lỗi, 0 cảnh báo. Đạt 90/90 kiểm thử xUnit. |
| HTTP cơ bản | Đạt 5/5 nhóm kiểm tra. Chạy lại thành công sau khi đóng bán suất mẫu trong database thử. |
| HTTP nghiệp vụ | Đạt 13/13 nhóm kiểm tra, gồm tạo suất mới, đặt vé, phân quyền Live Monitor, từ chối sai sự kiện và check-in lặp. |
| Tạo lại container | Sau `docker compose down` và `up --detach --no-build`, đối chiếu SQL khớp tài khoản, đơn, vé và thời điểm check-in. Mã kiểm tra ảnh QR vẫn khớp. |
| 50 phiên HTTP độc lập | 1 phản hồi 201, 49 phản hồi 409, 0 lỗi 5xx. Đối soát SQL đạt. Xác nhận lần đầu trả 201 và gửi lại trả 200. |

Các số liệu local không dự báo tải thực tế. Xem [GitHub Actions](https://github.com/NguyenAn1027/EventSeat/actions/workflows/ci.yml) để kiểm tra trạng thái của từng commit trên GitHub.

## Đợt đo trước khi thêm Live Monitor

Các số liệu sau đo trên trang Admin tại ghế A1 của sự kiện “Công nghệ và những ý tưởng mới”, PostgreSQL 17 với 130 kết nối tối đa. Mỗi dòng là một lần chạy, theo thứ tự tăng dần. Thời gian chuẩn bị kết nối tách khỏi thời gian tranh ghế.

| Lượt | Đỉnh giao dịch đồng thời | Giữ được | Xung đột | Lỗi | Chuẩn bị (ms) | Tranh ghế (ms) |
|---:|---:|---:|---:|---:|---:|---:|
| 10 | 10 | 1 | 9 | 0 | 392,5 | 1.390,6 |
| 25 | 25 | 1 | 24 | 0 | 426,4 | 498 |
| 50 | 50 | 1 | 49 | 0 | 668,2 | 760,1 |
| 100 | 100 | 1 | 99 | 0 | 1.314,6 | 1.431,5 |

Cả bốn lần đều ghi nhận đúng một lượt giữ hợp lệ trước khi dọn. Sau khi dọn, sơ đồ trả về ghế trống. Truy vấn trực tiếp cuối đợt xác nhận A1 không có vé, con trỏ giữ hoặc lượt giữ còn hạn. Lần thử bổ sung trên ghế C5 của “Đêm nhạc dưới ánh đèn” cũng đạt 1 thành công, 99 xung đột và 0 lỗi với 100 giao dịch mở đồng thời.

Các lần đo dùng một phiên Admin. Mức tải, trạng thái khởi động và việc tái sử dụng kết nối có thể ảnh hưởng đến thời gian. Xem [cách chạy thử nhiều phiên HTTP](TEST_PLAN.md) để đánh giá luồng khác.

## Lịch sử CI ngày 25/12/2026

Mốc mã nguồn [4cdefec](https://github.com/NguyenAn1027/EventSeat/commit/4cdefece7812ec37defb583f0a7bd7890d9bcef8) sau khi hợp nhất [PR #12](https://github.com/NguyenAn1027/EventSeat/pull/12). Các số liệu dưới đây gắn với phiên bản đó.

### Chạy trên máy phát triển

Build Release với .NET SDK 10.0.403 hoàn tất với **0 lỗi và 0 cảnh báo**. Lần chạy xác minh trên PostgreSQL đạt **84/84 test xUnit** trong 59 giây, không có test thất bại hoặc bị bỏ qua.

| Nhóm test trong [EventSeat.Tests](../tests/EventSeat.Tests) | Đạt |
|---|---:|
| AccountMigrationTests | 2 |
| CatalogIntegrationTests | 14 |
| ConfigurationTests | 3 |
| HoldIntegrationTests, gồm xác nhận, vé và quản trị đơn | 31 |
| MigrationIntegrationTests | 3 |
| Phase1IntegrationTests | 22 |
| SeatMapIntegrationTests | 5 |
| TimeTests | 4 |
| **Tổng** | **84** |

### GitHub Actions

[Cả hai job trong lần chạy 51723942354](https://github.com/NguyenAn1027/EventSeat/actions/runs/51723942354) đã thành công.

| Job | Phạm vi |
|---|---|
| Release build and PostgreSQL tests | Restore, biên dịch Release, chạy xUnit với PostgreSQL. |
| Docker Compose and HTTP smoke | Khởi tạo dịch vụ, kiểm tra HTTP và QR, tái khởi động với cùng volume rồi đối chiếu dữ liệu. |
