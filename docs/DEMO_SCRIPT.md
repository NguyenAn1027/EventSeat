# Kịch bản demo

## Demo khả dụng ở Phase 0

1. Chạy migration và seed theo README, mở Home.
2. Mở Events: hai sự kiện Published; bản Draft không xuất hiện.
3. Tìm Công nghệ qua Fetch; tìm từ khóa không có để xem empty state.
4. Mở detail: địa điểm, giờ UTC+7, giá từ database.
5. Đăng ký/đăng nhập/đăng xuất bằng Identity; giải thích cookie, hash và CSRF.
6. Chạy xUnit trên DB test riêng, mở TRX và kiểm tra seed x2.

Không demo chọn ghế/checkout giả như thể đã triển khai. Không có URL deploy được xác minh.

## Kịch bản đích MVP, chỉ dùng sau khi test đạt

| Thời gian tham chiếu | Nội dung | Bằng chứng |
|---|---|---|
| 0:00–0:45 | Vấn đề đặt trùng, stack, phân công | Architecture + RTM |
| 0:45–2:00 | User tìm sự kiện, chọn ghế, hold, countdown | Browser và API thật |
| 2:00–3:00 | Hai phiên tranh một ghế, một bên bị từ chối | Response conflict + inventory |
| 3:00–4:00 | Confirm, retry, QR, My Tickets | Một Order, không tăng Ticket khi retry |
| 4:00–5:00 | Stress 50 request trên môi trường demo | Counts + SQL + latency, không số liệu dựng |
| 5:00–6:00 | Admin CRUD, dashboard giả lập, kết luận giới hạn | Role test, sum query |

Chuẩn bị dữ liệu test expiry ngắn bằng fixture riêng để không chờ 5 phút trước lớp; nói rõ fixture dùng cho demo và production policy vẫn 5 phút. Nếu live internet lỗi, dùng container local đã kiểm tra; trình bày đúng tình trạng. Hai thành viên đổi vai demo và giải thích phần code của nhau.
