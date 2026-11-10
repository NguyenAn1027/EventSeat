# UI và wireframe MVP

Personas/journeys: PRD.md. Thiết kế ưu tiên đọc rõ, chọn ghế chính xác, phục hồi lỗi. Gói Phase 0 có Home, danh sách, chi tiết và giao diện Identity mặc định. Bảng dưới đây mô tả bố cục đích, gồm các màn hình dự kiến cho những phase sau.

| Trang | Bố cục desktop | Mobile / trạng thái |
|---|---|---|
| Home | Nav → hero/trải nghiệm → CTA khám phá → giới thiệu | Một cột, CTA rõ, không nút đặt vé giả khi chưa có booking |
| Listing | Heading → search/category → cards → pagination | Form dọc, cards một cột; loading/empty/error có live region |
| Detail | Nội dung bên trái, suất/giá bên phải | Nội dung rồi suất; chưa mở bán thì hiển thị thông báo |
| Seat selection | Thông tin suất → stage → lưới ghế; sidebar giỏ/giá/countdown/giữ | Lưới trong vùng cuộn riêng, summary cố định không che ghế; mã ghế và màu trạng thái |
| Checkout | Order summary + expiresAt; xác nhận giả lập | Một CTA, ngăn double-click để UX, idempotency ở server mới bảo vệ dữ liệu |
| My Tickets | Danh sách vé theo đơn; mở QR chi tiết | QR đủ tương phản/kích thước, quyền owner, empty/error rõ |
| Login/Register | Form label, validation summary | Keyboard, autocomplete thích hợp; không tự tạo Admin |
| Admin | Nav → metric cards → table + filters → edit form | Table cuộn có nhãn; doanh thu luôn ghi giả lập |

## Design tokens

Paper #F7F7F0, ink #18352E, lime #D9F877; body Arial/system sans; spacing 8/16/24/32; card radius 16; primary CTA nền tối hoặc lime với chữ tối. Không dùng màu làm tín hiệu duy nhất. Available: viền + mã ghế; Selected: nền đậm + dấu chọn; Held: màu hổ phách + khóa; Booked: xám + không khả dụng; HeldByMe: nhãn của bạn.

Seat buttons dùng aria-label gồm mã, giá, trạng thái; focus rõ và keyboard thao tác được. Thông báo conflict phải nêu mã ghế; cập nhật polling không giật focus. Countdown tính từ offset serverNow/expiresAt, đồng bộ lại khi tab visible; 0 chỉ tắt nút phía UI, server vẫn là nơi quyết định.

## Wireframe luồng ghế bằng vùng chức năng

| Vùng | Nội dung | Tương tác / lỗi |
|---|---|---|
| Header | Sự kiện, suất, địa điểm | Đổi suất làm rõ giỏ hiện tại |
| Legend | Trống / đang giữ / đã đặt / đã chọn | Luôn hiển thị trên mobile |
| Stage + grid | Row/column từ snapshot | Click/keyboard chọn; max 8; không gửi tọa độ thay inventory ID |
| Summary | Ghế, đơn giá, tổng | Giữ tất cả hoặc không; giá sau hold là giá server |
| Timer | Còn mm:ss + trạng thái kết nối | Mất mạng báo chưa đồng bộ, không khẳng định còn ghế |
| CTA | Giữ ghế / sang checkout | Loading rõ, 409 cập nhật sơ đồ, hết hạn chọn lại |

Đây là wireframe cấu trúc, chưa phải mockup tất cả trang. Không xây toàn bộ UI trước khi API hold/confirm và acceptance tests thống nhất.
