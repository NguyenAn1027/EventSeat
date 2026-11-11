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

## Đã triển khai ở Phase 2 — sơ đồ ghế chỉ đọc

| Method / route | Quyền | Kết quả |
|---|---|---|
| GET /api/showtimes/{id}/seats | Public | 200 với `serverNow` UTC và `seats[id,label,row,column,price,status]`. Suất không tồn tại, đã đóng bán hoặc thuộc sự kiện Draft/Archived trả 404. |

`seats[].id` là `ShowtimeSeat.Id`. Mã ghế, tọa độ và giá VND lấy từ inventory của suất. Danh sách sắp theo hàng rồi cột. API dùng cùng thời điểm PostgreSQL cho `serverNow` và điều kiện `SalesCloseAt > serverNow`. Phản hồi dùng `Cache-Control: no-store`. Ở mốc chỉ đọc, ghế của suất mở bán có `status: "Available"`.

## Thiết kế các endpoint giữ ghế và đặt vé

| Method / route | Quyền | Payload / phản hồi |
|---|---|---|
| GET /api/holds/current?showtimeId=... | User | Array hold còn hạn của mình, items, expiresAt, serverNow; không có thì array rỗng |
| POST /api/holds | User + CSRF | {showtimeId,seatIds}; Idempotency-Key header; 201 hold và price snapshot |
| POST /api/holds/{id}/confirm | Owner + CSRF | Idempotency-Key; 201 order mới / 200 replay |
| GET /orders/{id} | Owner/Admin | HTML chi tiết, giá giả lập |
| GET /my-tickets | User | Chỉ vé của mình |
| GET /tickets/{id} | Owner/Admin | Vé + QR; không public PII |
| GET /admin/orders, /admin/dashboard | Admin | Đơn, thống kê giả lập |

Khi triển khai giữ ghế, sơ đồ công khai bổ sung trạng thái `Held` mà không lộ chủ hold. `Booked` thuộc Phase 3 khi đã có vé. `inventoryVersion` là trường mở rộng tùy chọn.

Cookie auth cùng origin; Fetch mutation phải gửi antiforgery header do server cấu hình và credentials same-origin. Các JSON endpoints trả 401/403 thay redirect HTML. Lỗi thống nhất ProblemDetails + code + traceId: 400 validation, 401 chưa đăng nhập, 403 thiếu role, 404 không tồn tại/không phải owner, 409 SEAT_UNAVAILABLE/HOLD_EXPIRED/IDEMPOTENCY_PAYLOAD_MISMATCH, 503 lỗi DB có thể thử lại. Không dùng HTTP 200 cho thất bại booking.

Hold cùng key+payload replay trả expiry cũ, không gia hạn. Cùng hold confirm bằng key khác vẫn trả order cũ nếu đúng chủ. Request tiền/owner/status từ client không phải dữ liệu tin cậy. Endpoint current trả **array các hold còn hạn của người dùng**, UI phục hồi theo holdId trong URL; không tự tạo giới hạn một active hold khi chưa triển khai cơ chế khóa. Giới hạn chống abuse là backlog riêng.
