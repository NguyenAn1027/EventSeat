# ADR-003 — Định danh QR của vé

Phase 3 chọn payload có chữ ký gắn với UUID ngẫu nhiên của Ticket, theo phương án trong [ADR-002](002-seat-concurrency.md). Migration xác nhận lưu TicketId ngay khi phát vé. Ticket dùng được cho lịch sử và sơ đồ ghế ngay sau commit.

## Payload và khóa

Payload có dạng `eventseat:ticket:v1:{kid}:{ticketId}:{signature}`. Dữ liệu ký là phần UTF-8 trước dấu phân cách cuối cùng. TicketId dùng UUID chữ thường ở định dạng `D`. Chữ ký HMAC-SHA-256 dùng Base64URL. Payload chỉ mang định danh ngẫu nhiên và thông tin kỹ thuật của chữ ký.

`TicketQr:SigningKey` là Base64 của ít nhất 32 byte ngẫu nhiên từ cấu hình bí mật của môi trường chạy. `TicketQr:KeyId` là mã khóa dài 1–32 ký tự ASCII gồm chữ, số, gạch dưới hoặc gạch ngang. Các tiến trình phục vụ cùng môi trường dùng chung hai giá trị qua restart. Cùng TicketId, mã khóa và khóa cho ra cùng payload. Khi xoay khóa, đổi cả mã khóa và giá trị bí mật. Lần render tiếp theo ký bằng khóa mới. Chính sách giữ khóa cũ để xác minh ảnh đã phát hành thuộc phạm vi soát vé nếu tính năng đó được bổ sung.

## Hiển thị

Trang chi tiết vé render PNG sau khi đọc vé đã commit và kiểm tra quyền Owner/Admin. Ảnh được nhúng trong trang `no-store`. Khi cấu hình thiếu hoặc render lỗi, trang vẫn hiện thông tin vé và nút tải lại. Log ghi mã lỗi và trace ID. Phạm vi MVP là mở lại và hiển thị vé điện tử như trong [PRD](../PRD.md).
