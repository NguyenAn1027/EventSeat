# Endpoint contract

## Endpoint có trong gói Phase 0

| Method / route | Quyền | Kết quả |
|---|---|---|
| GET / | Public | Home Razor |
| GET /Events?q=&category=&page=1 | Public | HTML, tối đa 12 cards, Published only |
| GET /Events/Search | Public | Cùng query, partial HTML Razor cho Fetch |
| GET /Events/Details/{id} | Public | Chi tiết Published; Draft/không tồn tại 404 |
| GET /health/live | Public | Process liveness; không khẳng định DB chạy |
| GET /health/ready | Public | 200 khi đã áp dụng đủ migration và đọc được bảng Events, 503 khi DB/schema chưa sẵn sàng |
| /Identity/Account/* | Identity | UI mặc định từ framework; chưa hoàn thiện policy MVP |

Search q <=100, category<=60, page 1–10000; invalid 400. Categories seed là Âm nhạc/Công nghệ. Default Identity có màn hình quản lý/email/reset cần giới hạn lại trong Phase 1: chưa có mail provider; không cam kết flow reset email đã hoàn thành. Self-delete phải bị tắt trước khi có order.

## Thiết kế Phase 1–3 · Chưa triển khai trong Phase 0

| Method / route | Quyền | Payload / phản hồi |
|---|---|---|
| GET /api/showtimes/{id}/seats | Public | serverNow, inventoryVersion tùy chọn, seats[id,label,row,column,price,status]; không lộ chủ hold |
| GET /api/holds/current?showtimeId=... | User | Array hold còn hạn của mình, items, expiresAt, serverNow; không có thì array rỗng |
| POST /api/holds | User + CSRF | {showtimeId,seatIds}; Idempotency-Key header; 201 hold và price snapshot |
| POST /api/holds/{id}/confirm | Owner + CSRF | Idempotency-Key; 201 order mới / 200 replay |
| GET /orders/{id} | Owner/Admin | HTML chi tiết, giá giả lập |
| GET /my-tickets | User | Chỉ vé của mình |
| GET /tickets/{id} | Owner/Admin | Vé + QR; không public PII |
| /admin/events, /admin/showtimes | Admin | Phase 1 dự kiến, CRUD với mutation POST, CSRF và server validation |
| GET /admin/orders, /admin/dashboard | Admin | Đơn, thống kê giả lập |

Cookie auth cùng origin; Fetch mutation phải gửi antiforgery header do server cấu hình và credentials same-origin. Các JSON endpoints trả 401/403 thay redirect HTML. Lỗi thống nhất ProblemDetails + code + traceId: 400 validation, 401 chưa đăng nhập, 403 thiếu role, 404 không tồn tại/không phải owner, 409 SEAT_UNAVAILABLE/HOLD_EXPIRED/IDEMPOTENCY_PAYLOAD_MISMATCH, 503 lỗi DB có thể thử lại. Không dùng HTTP 200 cho thất bại booking.

Hold cùng key+payload replay trả expiry cũ, không gia hạn. Cùng hold confirm bằng key khác vẫn trả order cũ nếu đúng chủ. Request tiền/owner/status từ client không phải dữ liệu tin cậy. Endpoint current trả **array các hold còn hạn của người dùng**, UI phục hồi theo holdId trong URL; không tự tạo giới hạn một active hold khi chưa triển khai cơ chế khóa. Giới hạn chống abuse là backlog riêng.
