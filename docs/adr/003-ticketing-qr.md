# ADR-003 — Định danh QR của vé

Phase 3 chọn payload có chữ ký gắn với UUID ngẫu nhiên của Ticket, theo phương án trong [ADR-002](002-seat-concurrency.md). Migration xác nhận lưu TicketId ngay khi phát vé. Ticket dùng được cho lịch sử và sơ đồ ghế ngay sau commit.

## Payload và khóa

Mốc QR sẽ tạo payload có phiên bản, mã khóa (`kid`), TicketId và chữ ký HMAC-SHA-256. Dữ liệu ký có tiền tố riêng của EventSeat cho vé và định dạng chuẩn hóa theo phiên bản. Payload chỉ mang định danh ngẫu nhiên và thông tin kỹ thuật của chữ ký.

Dùng khóa bí mật ít nhất 32 byte ngẫu nhiên từ cấu hình bí mật của môi trường chạy. Các tiến trình phục vụ cùng môi trường dùng chung cấu hình và giữ khóa qua restart. Cùng TicketId và khóa cho ra cùng payload. Khi đổi khóa đang dùng, lần render tiếp theo ký bằng khóa mới và ghi `kid` tương ứng. Chính sách giữ khóa cũ để xác minh ảnh đã phát hành thuộc phạm vi soát vé nếu tính năng đó được bổ sung.

## Hiển thị

Mốc QR render ảnh sau commit trên trang chi tiết vé được kiểm tra quyền Owner/Admin. Lỗi render cho phép tải lại từ TicketId đã lưu. Log ghi mã lỗi và trace ID. Phạm vi MVP là mở lại và hiển thị vé điện tử như trong [PRD](../PRD.md).
