# Endpoint contract

## Đã triển khai qua Phase 1

| Method / route | Quyền | Kết quả |
|---|---|---|
| GET / | Public | Home Razor |
| GET /Events?q=&category=&page=1 | Public | HTML, tối đa 12 cards, Published only |
| GET /Events/Search | Public | Cùng query, partial HTML Razor cho Fetch |
| GET /Events/Details/{id} | Public | Chi tiết Published; Draft, Archived và mã không tồn tại trả 404 |
| GET /health/live | Public | Process liveness; không khẳng định DB chạy |
| GET /health/ready | Public | 200 khi đã áp dụng đủ migration, đọc được bảng Events và có các role User/Admin; 503 nếu một điều kiện chưa đạt |
| GET, POST /Identity/Account/Register và /Login | Public | Biểu mẫu tiếng Việt; đăng ký gán `User`; POST yêu cầu CSRF; chỉ chuyển hướng nội bộ |
| POST /Identity/Account/Logout | Phiên web | Yêu cầu CSRF, xóa cookie đăng nhập |
| GET /admin/events, /admin/events/{id}, /admin/events/create, /admin/events/{id}/edit | Admin | Danh sách, chi tiết quản trị và biểu mẫu sự kiện |
| POST /admin/events/create, /admin/events/{id}/edit | Admin | Tạo Draft hoặc sửa thông tin sự kiện Draft/Published |
| POST /admin/events/{id}/publish, /archive, /delete | Admin | Công bố, lưu trữ hoặc xóa nháp chưa có suất |
| GET /admin/events/{eventId}/showtimes/create, /showtimes/{id}/edit | Admin | Chỉ mở biểu mẫu suất cho sự kiện Draft; suất phải thuộc sự kiện |
| POST /admin/events/{eventId}/showtimes/save | Admin | Lưu suất, sơ đồ và giá trong một giao dịch, chỉ khi sự kiện Draft |

Search nhận `q` tối đa 100 ký tự, `category` tối đa 60 ký tự và `page` từ 1 đến 10.000. Dữ liệu sai trả 400. Bộ lọc thể loại lấy từ các sự kiện Published. Tìm theo tên chuẩn hóa Unicode NFC và không phân biệt hoa thường cho tiếng Việt trên PostgreSQL 17 UTF-8, kể cả với locale `C`.

Trang chi tiết, ngày trên thẻ và giá thấp nhất chỉ dùng các suất có `SalesCloseAt` sau thời điểm UTC của máy chủ. Sự kiện Published vẫn xuất hiện trong kết quả khi hết suất mở bán, với trạng thái tương ứng.

Các trang Identity mặc định về reset, quản lý và tự xóa tài khoản không được mở trong bản demo.

Trang quản trị chuyển khách chưa đăng nhập tới form đăng nhập (302, giữ đường dẫn quay lại); `User` đã đăng nhập nhận 403. POST yêu cầu antiforgery token. Dữ liệu sai trả 400, mã không tồn tại hoặc suất sai sự kiện trả 404, xung đột trạng thái hoặc slug trả 409. Công bố yêu cầu ít nhất một suất; mỗi suất chưa đóng bán và có 1–300 ghế hợp lệ. Published cho sửa tên, slug, thể loại, mô tả; khóa giờ, địa điểm, ghế và giá. Archived ẩn khỏi danh mục, khóa sửa và không công bố lại.

## Sơ đồ và giữ ghế

| Method / route | Quyền | Kết quả |
|---|---|---|
| GET /api/showtimes/{id}/seats | Public | 200 với `serverNow` UTC và `seats[id,label,row,column,price,status]`. Suất không tồn tại, đã đóng bán hoặc thuộc sự kiện Draft/Archived trả 404. |
| GET /api/holds/current?showtimeId=... | User | 200 với mảng các hold còn hiệu lực, chưa có Order, của tài khoản tại suất đó. Mảng rỗng khi không có hold, suất đã đóng bán hoặc sự kiện đã lưu trữ. |
| POST /api/holds | User + CSRF | JSON `{showtimeId,seatIds}` và header `Idempotency-Key` dạng UUID. 201 với `holdId`, `items[seatId,label,price]`, `total`, `expiresAt` và `serverNow`. |

`seats[].id` và ID gửi trong `seatIds` đều là `ShowtimeSeat.Id`. Mã ghế, tọa độ và giá VND lấy từ inventory của suất. Danh sách sắp theo hàng rồi cột. Sơ đồ dùng cùng thời điểm PostgreSQL cho `serverNow`, kiểm tra đóng bán và hạn giữ. Ghế có Ticket hiện `Booked`, sau đó xét `Held` và `Available`. Yêu cầu giữ mới có ghế `Booked` trả `409 SEAT_UNAVAILABLE`. Các phản hồi sơ đồ và giữ ghế dùng `Cache-Control: no-store`.

POST nhận 1–8 ID phân biệt cùng suất. Máy chủ lấy chủ hold từ cookie đăng nhập và chụp giá từ inventory. Cả nhóm thành công hoặc giao dịch rollback. Hạn giữ là mốc sớm hơn giữa 5 phút sau khi lấy đủ khóa và giờ đóng bán. Gửi lại cùng key và cùng nhóm ghế, kể cả đổi thứ tự, trả `201` với cùng hold, giá và expiry, cùng `serverNow` mới. Sau expiry, replay vẫn trả hold cũ. Để giữ lại cần yêu cầu mới với key mới.

Gửi header `RequestVerificationToken` từ biểu mẫu Razor và cookie cùng origin. Lỗi giữ ghế trả `application/problem+json` với `code` và `traceId`.

| HTTP | Mã lỗi |
|---|---|
| 400 | `VALIDATION_ERROR`, `CSRF_INVALID` |
| 401 | `AUTH_REQUIRED` |
| 403 | `USER_ROLE_REQUIRED` |
| 404 | `SHOWTIME_NOT_FOUND` |
| 409 | `SEAT_UNAVAILABLE` (kèm `seatIds`), `SALES_CLOSED`, `IDEMPOTENCY_PAYLOAD_MISMATCH` |
| 503 | `DATABASE_UNAVAILABLE`. Gửi lại với cùng idempotency key. |

Mỗi phần tử từ `current` có cùng cấu trúc với phản hồi POST. Trang chi tiết đọc lại `current` để khôi phục `holdId` hợp lệ trong URL. Khi URL thiếu ID hoặc hold không còn hiệu lực, người dùng chọn trong danh sách hold còn hạn của tài khoản. Đọc lại trạng thái và đổi tab giữ nguyên expiry.

## Checkout giả lập ở Phase 3

| Method / route | Quyền | Payload / phản hồi |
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

## Lịch sử vé và mã QR ở Phase 3

| Method / route | Quyền | Kết quả |
|---|---|---|
| GET /my-tickets?page=1 | User | HTML lịch sử vé của tài khoản, theo đơn mới nhất. Tối đa 12 đơn mỗi trang. Page ngoài 1–10.000 trả 400. |
| GET /tickets/{id} | Owner/Admin | HTML chi tiết vé và QR PNG. Vé không tồn tại hoặc của tài khoản khác trả 404. |

Khách được chuyển đến đăng nhập. Tài khoản thiếu role User nhận `403` ở lịch sử vé. Hai trang dùng `Cache-Control: no-store` và đọc được vé đã phát hành sau khi suất đóng bán hoặc sự kiện archive. QR được ký từ TicketId theo [ADR-003](adr/003-ticketing-qr.md). Khi cấu hình khóa hoặc bộ render gặp lỗi, trang chi tiết vẫn trả `200`, hiện vé và nút tải lại QR.

## Quản trị đơn và dashboard ở Phase 3

| Method / route | Quyền | Kết quả |
|---|---|---|
| GET /admin/orders | Admin | Danh sách HTML của đơn Confirmed, 20 đơn mỗi trang, theo giờ xác nhận và mã đơn giảm dần. Liên kết tới `/orders/{id}`. |
| GET /admin/dashboard | Admin | HTML hiển thị số đơn Confirmed, số vé thuộc các đơn đó và tổng doanh thu giả lập bằng VND. |

Cả hai trang nhận bộ lọc tùy chọn `eventId` và `showtimeId` (UUID), `from` và `to` (ngày `YYYY-MM-DD`). Các điều kiện được áp dụng đồng thời. Khoảng ngày xác nhận tính theo giờ Việt Nam (UTC+7), gồm đầu ngày `from` và kết thúc trước đầu ngày sau `to`. Khi bỏ trống một ngày, giới hạn ở phía đó được bỏ qua. Các đơn đã xác nhận vẫn xuất hiện sau khi sự kiện được lưu trữ. Danh sách nhận thêm `page` (mặc định 1, tối đa 10.000).

Bộ lọc sai định dạng, khoảng ngày đảo ngược hoặc số trang ngoài phạm vi trả `400`. Khách được chuyển đến đăng nhập, tài khoản thiếu role Admin nhận `403`. Hai trang dùng `Cache-Control: no-store`. Dashboard trả ba số 0 khi bộ lọc không khớp đơn nào.

Dashboard lấy ba chỉ số trong cùng một câu lệnh PostgreSQL. Mỗi đơn đóng góp một lần vào số đơn và tổng tiền. Số vé được tính từ các vé thuộc những đơn đã lọc.
