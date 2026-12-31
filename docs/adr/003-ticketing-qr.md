# ADR-003 · Mã vé và kiểm soát vào cửa

**Quyết định đã áp dụng.** Mỗi vé có một ID riêng. Ứng dụng tạo QR từ ID của vé đã phát hành và ghi lần sử dụng đầu tiên vào `Tickets.CheckedInAt`. Tính hợp lệ của mã và trạng thái sử dụng vé là hai bước kiểm tra riêng.

## Từ vé đến mã QR

Sau khi kiểm tra quyền chủ vé hoặc Admin, [TicketsController](../../src/EventSeat.Web/Controllers/TicketsController.cs) yêu cầu [TicketQrService](../../src/EventSeat.Web/Modules/Booking/TicketQrService.cs) tạo ảnh PNG. Trang vé nhúng ảnh dưới dạng dữ liệu Base64. Nút **Sao chép mã check-in** lấy chuỗi văn bản theo yêu cầu từ `GET /tickets/{id}/qr-payload`.

Định dạng hiện tại là `eventseat:ticket:v1:{keyId}:{ticketId}:{signature}`. Phần chữ ký dùng HMAC-SHA256 trên nội dung đứng trước chữ ký và mã hóa Base64URL. Mã chứa định danh vé, không chứa email hay mật khẩu.

Máy chủ dùng một cặp cấu hình `TicketQr:KeyId` và `TicketQr:SigningKey`. Nếu thiếu khóa, trang vẫn hiển thị thông tin vé cùng lựa chọn tải lại. Khi thay khóa, mã đã sao chép trước đó có thể không còn được chấp nhận. Giữ nguyên cấu hình khi thử khởi động lại.

## Nhận mã tại cửa

Admin chọn một suất đã công bố, sau đó có thể nhập mã thủ công hoặc bật camera trên localhost hay HTTPS. Sau khi được cấp quyền, trình duyệt ưu tiên camera sau và dùng jsQR đọc vùng trong khung. Hình ảnh được xử lý trên thiết bị. Khi nhận dạng chuỗi vé EventSeat, trình duyệt dừng camera và gửi trường `code` và `showtimeId` cùng token chống giả mạo tới `POST /admin/checkin`.

Cả hai cách nhập dùng chung quy trình xác thực. Việc đọc được QR chưa đủ để cho khách vào. Chỉ chấp nhận kết quả `ok` từ máy chủ. Nếu mất phản hồi sau khi gửi, kiểm tra lịch sử trước khi thử lại.

## Ghi nhận lần sử dụng đầu tiên

[AdminCheckInController](../../src/EventSeat.Web/Controllers/AdminCheckInController.cs) kiểm tra chữ ký trước khi chạy một lệnh cập nhật có điều kiện qua EF Core. Lệnh chỉ ghi thời điểm PostgreSQL khi vé chưa dùng, ghế thuộc suất đã chọn, sự kiện ở trạng thái Published hoặc SalesPaused và giờ hiện tại thuộc khoảng từ 2 giờ trước đến trước 4 giờ sau giờ diễn. Phiên bản Development cho phép Admin bật `demo=true` để bỏ qua riêng điều kiện thời gian. Lượt quét thành công vẫn sử dụng vé.

| Điều kiện | Kết quả |
|---|---|
| Không xác minh được mã | `invalid` |
| Mã hợp lệ nhưng thiếu vé trong database | `not_found` |
| Khác sự kiện hoặc khác suất trong cùng sự kiện | `wrong_event` hoặc `wrong_showtime` |
| Chưa mở cổng hoặc đã đóng cổng | `too_early` hoặc `closed` |
| Cập nhật được đúng một dòng | `ok`, hiển thị thông tin ghế và giờ vào cửa |
| Vé đã có giờ sử dụng | `already_used`, giữ nguyên thời điểm đầu tiên |

Hai nhân viên cùng gửi một mã sẽ cùng kiểm tra điều kiện trên một dòng. Chỉ giao dịch đầu tiên ghi được thời gian khi ô đó còn trống. Vì người có bản sao QR có thể trình mã trước chủ vé, hãy dùng dữ liệu thử và tránh đưa mã vé còn hiệu lực vào ảnh minh họa công khai.
