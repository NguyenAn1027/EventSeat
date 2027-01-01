# HTTP API và SignalR của EventSeat

## Danh mục, tài khoản và quản trị sự kiện

| Phương thức và đường dẫn | Quyền | Kết quả |
|---|---|---|
| GET / | Công khai | Trang chủ Razor |
| GET /Events?q=&category=&page=1 | Công khai | HTML, tối đa 12 sự kiện đã công bố mỗi trang |
| GET /Events/Search | Công khai | Cùng bộ lọc, trả HTML của vùng kết quả cho Fetch |
| GET /Events/Details/{id} | Công khai | Chi tiết Published hoặc SalesPaused. Draft, Archived và mã không tồn tại trả 404 |
| GET /health/live | Công khai | Kiểm tra tiến trình web, độc lập với kết nối database |
| GET /health/ready | Công khai | 200 khi đã áp dụng đủ migration, đọc được bảng Events và có các role User/Admin. 503 nếu một điều kiện chưa đạt |
| GET, POST /Identity/Account/Register và /Identity/Account/Login | Công khai | Biểu mẫu tiếng Việt. Đăng ký gán `User`. POST yêu cầu CSRF. Chỉ chuyển hướng nội bộ |
| POST /Identity/Account/Logout | Phiên web | Yêu cầu CSRF, xóa cookie đăng nhập |
| GET /admin/events, /admin/events/{id}, /admin/events/create, /admin/events/{id}/edit | Admin | Danh sách, chi tiết quản trị và biểu mẫu sự kiện |
| POST /admin/events/create, /admin/events/{id}/edit | Admin | Tạo Draft hoặc sửa thông tin sự kiện Draft/Published/SalesPaused |
| POST /admin/events/{id}/pause, /admin/events/{id}/resume | Admin | Tạm ngừng khi đang bán, mở lại khi còn suất chưa đóng bán. Sai trạng thái trả 409. |
| POST /admin/events/{id}/publish, /admin/events/{id}/archive, /admin/events/{id}/delete | Admin | Công bố, lưu trữ hoặc xóa nháp chưa có suất |
| GET /admin/events/{eventId}/showtimes/create, /admin/events/{eventId}/showtimes/{id}/edit | Admin | Chỉ mở biểu mẫu suất cho sự kiện Draft. Suất phải thuộc sự kiện |
| POST /admin/events/{eventId}/showtimes/save | Admin | Lưu suất, sơ đồ và giá trong một giao dịch, chỉ khi sự kiện Draft |

Cả `/Events` và `/Events/Search` nhận `q` tối đa 100 ký tự, `category` tối đa 60 ký tự và `page` từ 1 đến 10.000. Dữ liệu sai trả 400. Bộ lọc thể loại lấy từ các sự kiện Published hoặc SalesPaused. Tìm theo tên chuẩn hóa Unicode NFC và không phân biệt hoa thường cho tiếng Việt trên PostgreSQL 17 UTF-8, kể cả với locale `C`.

Các bộ lọc bổ sung gồm `date` (ngày diễn theo giờ Việt Nam), `minPrice` và `maxPrice` (mỗi giá trị từ 0 đến 100.000.000 VND). Bộ lọc kiểm tra từng điều kiện trên các suất còn bán của cùng sự kiện. Hai ngưỡng giá có thể khớp hai ghế khác nhau. `sort` nhận `soonest`, `price_asc` hoặc `price_desc`, mặc định xếp theo tên. Ví dụ `GET /Events/Search?sort=soonest&minPrice=50000` trả một đoạn HTML để thay vùng kết quả.

Trang chi tiết, ngày trên thẻ và giá thấp nhất chỉ dùng các suất có `SalesCloseAt` sau thời điểm UTC của máy chủ. Sự kiện Published hoặc SalesPaused vẫn xuất hiện trong kết quả khi hết suất mở bán, với trạng thái tương ứng.

Người dùng đã đăng nhập xem hồ sơ tại `GET /Identity/Account/Profile` và đổi mật khẩu bằng `POST /Identity/Account/Profile/Password`. Biểu mẫu gửi `currentPassword`, `newPassword` và `confirmPassword`.

Trang quản trị chuyển khách chưa đăng nhập tới form đăng nhập (302, giữ đường dẫn quay lại). Tài khoản chỉ có vai trò `User` nhận 403. POST yêu cầu antiforgery token. Dữ liệu sai trả 400, mã không tồn tại hoặc suất sai sự kiện trả 404, xung đột trạng thái hoặc slug trả 409. Công bố yêu cầu ít nhất một suất. Mỗi suất chưa đóng bán và có 1–300 ghế hợp lệ. Published và SalesPaused cho sửa tên, slug, thể loại, mô tả và hạn mức `SeatLimit` (2, 4, 6 hoặc 8, mặc định 4). Khóa giờ, địa điểm, ghế và giá. Lưu trữ trả 409 nếu còn ghế đang giữ hoặc có vé thuộc suất chưa qua mốc bắt đầu + 4 giờ. Archived ẩn khỏi danh mục, khóa sửa và không công bố lại.

Admin lấy hình học ghế bằng `GET /admin/events/{eventId}/showtimes/venue-seats?venueId=...`. Mỗi phần tử gồm `label`, `row` và `column`. Trình tạo ghế gửi `SeatsJson` khi lưu. Máy chủ kiểm tra lại tọa độ, mã, giá, giới hạn 300 ghế và trạng thái nháp.

## Sơ đồ và giữ ghế

| Phương thức và đường dẫn | Quyền | Kết quả |
|---|---|---|
| GET /api/showtimes/{id}/seats | Công khai | 200 với `serverNow` UTC, `salesPaused` (boolean), `seatLimit` (hạn mức của sự kiện), `purchased` (số vé đã mua của tài khoản hiện tại cho suất này, bằng 0 với khách chưa đăng nhập) và `seats[id,label,row,column,price,status]`. Suất không tồn tại, đã đóng bán hoặc thuộc sự kiện Draft/Archived trả 404. |
| GET /api/holds/current?showtimeId=... | User | 200 với mảng các hold còn hiệu lực, chưa có Order, của tài khoản tại suất đó. Mảng rỗng khi không có hold, suất đã đóng bán hoặc sự kiện đã lưu trữ. |
| POST /api/holds | User + CSRF | JSON `{showtimeId,seatIds}` và header `Idempotency-Key` dạng UUID. 201 với `holdId`, `items[seatId,label,price]`, `total`, `expiresAt` và `serverNow`. |

`seats[].id` và ID gửi trong `seatIds` đều là `ShowtimeSeat.Id`. Mã ghế, tọa độ và giá VND lấy từ inventory của suất. Danh sách sắp theo hàng rồi cột. Sơ đồ dùng cùng thời điểm PostgreSQL cho `serverNow`, kiểm tra đóng bán và hạn giữ. Ghế có Ticket hiện `Booked`, sau đó xét `Held` và `Available`. Yêu cầu giữ mới có ghế `Booked` trả `409 SEAT_UNAVAILABLE`. Các phản hồi sơ đồ và giữ ghế dùng `Cache-Control: no-store`.

POST nhận 1–8 ID phân biệt cùng suất. Máy chủ lấy chủ hold từ cookie đăng nhập và chụp giá từ inventory. Cả nhóm thành công hoặc giao dịch rollback. Hạn giữ là mốc sớm hơn giữa 10 phút sau khi lấy đủ khóa và giờ đóng bán. Gửi lại cùng key và cùng nhóm ghế, kể cả đổi thứ tự, trả `201` với cùng hold, giá và expiry, cùng `serverNow` mới. Sau expiry, replay vẫn trả hold cũ. Để giữ lại cần yêu cầu mới với key mới.

Gửi header `RequestVerificationToken` từ biểu mẫu Razor và cookie cùng origin. Lỗi giữ ghế trả `application/problem+json` với `code` và `traceId`.

| HTTP | Mã lỗi |
|---|---|
| 400 | `VALIDATION_ERROR`, `CSRF_INVALID` |
| 401 | `AUTH_REQUIRED` |
| 403 | `USER_ROLE_REQUIRED` |
| 404 | `SHOWTIME_NOT_FOUND` |
| 429 | `HOLD_RATE_LIMIT` khi vượt 30 yêu cầu tạo lượt giữ mỗi phút trên một tài khoản trong một tiến trình. Xem `Retry-After`. |
| 409 | `HOLD_LIMIT_EXCEEDED` nếu tổng vé đã mua, ghế còn hạn và ghế yêu cầu thêm của tài khoản trên suất vượt `seatLimit`, `SEAT_UNAVAILABLE` (kèm `seatIds`), `SALES_CLOSED`, `SALES_PAUSED` khi tạo lượt mới, `IDEMPOTENCY_PAYLOAD_MISMATCH` |
| 503 | `DATABASE_UNAVAILABLE`. Gửi lại với cùng idempotency key. |

Mỗi phần tử từ `current` có cùng cấu trúc với phản hồi POST. Trang chi tiết đọc lại `current` để khôi phục `holdId` hợp lệ trong URL. Khi URL thiếu ID hoặc hold không còn hiệu lực, người dùng chọn trong danh sách hold còn hạn của tài khoản. Đọc lại trạng thái và đổi tab giữ nguyên expiry.

Khi SalesPaused, khách vẫn đọc được sơ đồ và User vẫn xem, hủy hoặc xác nhận lượt giữ còn hạn. Việc tạm ngừng không gia hạn lượt giữ.

### Hủy giữ ghế

`DELETE /api/holds/{id}` yêu cầu vai trò User và header `RequestVerificationToken`. Chủ lượt giữ nhận `204` khi thao tác hoàn tất. API trả `404 HOLD_NOT_FOUND` nếu sai chủ hoặc sai ID và `409 HOLD_ALREADY_CONFIRMED` khi đã có đơn. Thao tác này không hủy vé đã phát hành.

## Checkout giả lập

| Phương thức và đường dẫn | Quyền | Payload / phản hồi |
|---|---|---|
| POST /api/holds/{id}/confirm | User sở hữu hold + CSRF | Gửi POST rỗng với `Idempotency-Key` là UUID và `RequestVerificationToken`. Trả `201` khi tạo đơn mới và `200` khi replay. |
| GET /orders/{id} | Owner/Admin | HTML chi tiết, giá giả lập |

Hai phản hồi thành công có cùng cấu trúc `{orderId,total,confirmedAt,ticketCount}`. `total` tính bằng VND từ HoldItems, `confirmedAt` là UTC tại thời điểm quyết định dưới khóa. `201` có header `Location` trỏ tới chi tiết đơn. Chủ hold gửi lại cùng key hoặc dùng key mới cho hold đã có đơn sẽ nhận cùng kết quả, kể cả sau expiry hoặc archive. Key mới được lưu trỏ về đơn đã có. API scope key theo tài khoản và operation.

| HTTP | Mã lỗi |
|---|---|
| 400 | `VALIDATION_ERROR` khi key không hợp lệ hoặc có body, `CSRF_INVALID` khi thiếu hoặc sai antiforgery token |
| 401 / 403 | `AUTH_REQUIRED` / `USER_ROLE_REQUIRED` |
| 404 | `HOLD_NOT_FOUND` khi hold không tồn tại hoặc thuộc người khác |
| 409 | `IDEMPOTENCY_PAYLOAD_MISMATCH` khi dùng lại key cho hold khác của mình. Với hold chưa có đơn, xét `HOLD_EXPIRED`, `SALES_CLOSED`, rồi `HOLD_INVALID` theo thứ tự. `HOLD_INVALID` bao gồm archive, sai pointer hoặc inventory không còn hợp lệ. |
| 503 | `DATABASE_UNAVAILABLE`. Gửi lại cùng key. |

Chi tiết đơn yêu cầu cookie đăng nhập. Khách được chuyển tới form đăng nhập, tài khoản khác nhận `404`. Owner/Admin đọc được đơn sau khi đóng bán hoặc archive. Phản hồi chi tiết dùng `Cache-Control: no-store`.

## Lịch sử vé và mã QR

| Phương thức và đường dẫn | Quyền | Kết quả |
|---|---|---|
| GET /my-tickets?page=1 | User | HTML lịch sử vé của tài khoản, theo đơn mới nhất. Tối đa 12 đơn mỗi trang. Page ngoài 1–10.000 trả 400. |
| GET /tickets/{id} | Owner/Admin | HTML chi tiết vé và QR PNG. Vé không tồn tại hoặc của tài khoản khác trả 404. |

`GET /tickets/{id}/qr-payload` trả chuỗi có chữ ký dạng `text/plain` cho chủ vé hoặc Admin khi nhấn nút sao chép. Trả `404` nếu không tìm thấy vé phù hợp hoặc `503` nếu không tạo được mã. Phân biệt chuỗi này với ảnh PNG đã có trên trang vé.

Khách được chuyển đến đăng nhập. Tài khoản thiếu role User nhận `403` ở lịch sử vé. Hai trang dùng `Cache-Control: no-store` và đọc được vé đã phát hành sau khi suất đóng bán hoặc sự kiện archive. QR được ký từ TicketId theo [ADR-003](adr/003-ticketing-qr.md). Khi cấu hình khóa hoặc bộ render gặp lỗi, trang chi tiết vẫn trả `200`, hiện vé và nút tải lại QR.

## Quản trị đơn và dashboard

| Phương thức và đường dẫn | Quyền | Kết quả |
|---|---|---|
| GET /admin/orders | Admin | Danh sách HTML của đơn Confirmed, 20 đơn mỗi trang, theo giờ xác nhận và mã đơn giảm dần. Liên kết tới `/orders/{id}`. |
| GET /admin/dashboard | Admin | HTML hiển thị số đơn Confirmed, số vé thuộc các đơn đó và tổng doanh thu giả lập bằng VND. |

Danh sách và dashboard nhận bộ lọc tùy chọn `eventId` và `showtimeId` (UUID), `from` và `to` (ngày `YYYY-MM-DD`). Các điều kiện được áp dụng đồng thời. Khoảng ngày xác nhận tính theo giờ Việt Nam (UTC+7), gồm đầu ngày `from` và kết thúc trước đầu ngày sau `to`. Khi bỏ trống một ngày, giới hạn ở phía đó được bỏ qua. Các đơn đã xác nhận vẫn xuất hiện sau khi sự kiện được lưu trữ. Danh sách nhận thêm `page` (mặc định 1, tối đa 10.000).

Bộ lọc sai định dạng, khoảng ngày đảo ngược hoặc số trang ngoài phạm vi trả `400`. Khách được chuyển đến đăng nhập, tài khoản thiếu role Admin nhận `403`. Hai trang dùng `Cache-Control: no-store`. Dashboard trả ba số 0 khi bộ lọc không khớp đơn nào.

Dashboard đọc các nhóm số liệu trong một giao dịch Repeatable Read. Mỗi đơn chỉ đóng góp một lần vào doanh thu. Biểu đồ nhóm theo ngày xác nhận UTC+7 có đơn. Số vé đã quét trong kỳ tính trên vé của các đơn đó. Bộ lọc sự kiện và suất áp dụng cả cho sức chứa, vé đã bán và đã quét, bao gồm lịch sử lưu trữ và loại nháp. Bộ lọc ngày không làm thay đổi mẫu số lấp đầy hoặc check-in.

## Xuất đơn, kiểm soát vé và thử tranh chấp

Các đường dẫn sau yêu cầu Admin. Các biểu mẫu POST dùng token chống giả mạo của Razor.

| Phương thức và đường dẫn | Đầu vào | Kết quả |
|---|---|---|
| `GET /admin/orders/export` | Bộ lọc sự kiện, suất và ngày như danh sách đơn | Tệp CSV UTF-8, tối đa 5.000 đơn, tên `eventseat-orders-YYYYMMDD.csv` |
| `GET /admin/checkin` | `showtimeId` tùy chọn | Chọn suất của sự kiện Published hoặc SalesPaused, hiển thị bộ đếm và 5 lượt gần nhất của suất đó |
| `POST /admin/checkin` | `showtimeId`, `code`, `demo` tùy chọn | HTML có `data-status` theo [kết quả quét](adr/003-ticketing-qr.md). Thiếu suất trả 400, suất của Draft hoặc Archived trả 404, bật demo ngoài Development trả 403. |
| `GET /admin/stress-lab` | Không có | Danh sách sự kiện và suất mở bán. Sơ đồ được tải theo suất từ API ghế. |
| `POST /admin/stress-lab` | Biểu mẫu có token, `seatId`, `runId` (GUID tùy chọn cho Live Monitor), `requestCount` thuộc 10, 25, 50, 100 (mặc định 50) | JSON gồm `label` và `report`. Trả 400 khi tham số sai, 409 nếu ghế không khả dụng hoặc có lượt thử khác đang chạy, 503 nếu không thể hoàn tất. |

Các trạng thái check-in là kết quả nghiệp vụ trên trang HTML. Hai lần gửi mã có thể cùng nhận HTTP 200 nhưng chỉ một lần được phép vào cửa. Cả camera và nhập thủ công đều gửi trường `code`.

### Báo cáo Stress Lab

| Trường trong `report` | Ý nghĩa |
|---|---|
| `total`, `workers`, `peak` | Số yêu cầu, số kết nối dành cho bài thử và số giao dịch mở đồng thời cao nhất. |
| `won`, `conflicts`, `errors` | Số lượt giữ thành công, số xung đột do ghế không khả dụng và số lỗi khác. |
| `active`, `cleaned`, `passed` | Số lượt giữ thử hợp lệ trước khi dọn, kết quả dọn và kết luận kiểm thử. Đạt khi chỉ có một lượt thắng và còn hiệu lực, mọi lượt khác đều xung đột, không có lỗi và đã dọn xong. |
| `setupMs`, `wallMs` | Thời gian chuẩn bị kết nối và thời gian chạy nhóm yêu cầu, tính bằng mili giây. |
| `minMs`, `avgMs`, `maxMs` | Thống kê thời gian xử lý từng yêu cầu. |
| `attempts`, `errorCode` | Kết quả theo số thứ tự từ 1 và mã lỗi đầu tiên nếu có. |

## SignalR

- `/live/seats` cho phép khách gọi `Watch(showtimeId)` để theo dõi một suất. `SeatsChanged(showtimeId)` yêu cầu tải lại sơ đồ sau giao dịch. Kết nối lại cần gọi lại `Watch`.
- `/live/monitor` yêu cầu quyền Admin. Máy chủ gửi `Progress(runId, { number, status, ms })` cho tài khoản chạy thử. Trạng thái gồm `running`, `won`, `conflict` và `error`. Dùng `report.attempts` từ POST để đối chiếu toàn bộ kết quả sau khi dọn dữ liệu.

Mã nguồn liên quan nằm trong [Controllers](../src/EventSeat.Web/Controllers) và [các mô-đun nghiệp vụ](../src/EventSeat.Web/Modules).
