# ADR-001 · Một ứng dụng MVC và một cơ sở dữ liệu

**Quyết định đã áp dụng.** EventSeat dùng ASP.NET Core MVC 10 cho trang khách hàng, trang quản trị và API. Mọi giao dịch đặt vé sử dụng PostgreSQL 17.

## Vì sao chọn cách này?

Danh mục cần HTML có thể mở trực tiếp bằng URL. Khi người dùng thay bộ lọc, cùng logic truy vấn có thể trả riêng danh sách thẻ sự kiện. Với sơ đồ ghế, trình duyệt cần cập nhật trạng thái từng ghế và đồng hồ nên API trả JSON. Cách kết hợp Razor với Fetch cho phép dùng chung phiên Identity và quy tắc kiểm tra quyền.

Đặt vé có một yêu cầu khác. Hai phiên độc lập phải thống nhất ai được giữ ghế, ngay cả khi mỗi phiên gửi yêu cầu tới một tiến trình web khác nhau. Một giao dịch PostgreSQL có thể khóa ghế và ghi cả đơn lẫn vé. Khóa trong bộ nhớ của một tiến trình chỉ điều phối các luồng trong tiến trình đó.

## Hệ quả

- EF Core quản lý ánh xạ, migration và truy vấn thông thường. Các thao tác phụ thuộc thứ tự khóa và giờ quyết định dùng SQL PostgreSQL trong cùng giao dịch.
- Các bài kiểm thử tích hợp chạy với PostgreSQL thật để kiểm tra khóa dòng, ràng buộc và thời gian. Chạy riêng kiểm thử logic trong bộ nhớ sẽ bỏ qua các hành vi này.
- SignalR báo khi có thay đổi ở suất đang xem. Trình duyệt lấy trạng thái mới qua Fetch và vẫn tải lại định kỳ vì thông báo có thể đến trễ hoặc bị lỡ. Máy chủ kiểm tra lại khi giữ và xác nhận.
- [Compose](../../compose.yaml) tách quá trình khởi tạo khỏi web. PostgreSQL dùng volume riêng, còn tiến trình web nhận cấu hình QR khi chạy.

Xem [kiến trúc](../ARCHITECTURE.md), [phiên bản SDK](../../global.json) và [các gói NuGet](../../src/EventSeat.Web/EventSeat.Web.csproj).
