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

## Kiểm chứng Phase 4 trên Chrome

Chạy cùng bản Release ở viewport 1280 px và 375 px với hai phiên User và một phiên Admin độc lập. Dùng suất mới còn bán và DB thử riêng cho mỗi đợt.

1. Chọn ghế rồi bấm **Giữ ghế**. Ghi mã hold, hạn và giá trả về. Refresh và mở cùng URL ở tab thứ hai của chủ hold. Kiểm tra countdown, giá và expiry đã phục hồi.
2. Xác nhận, mở chi tiết đơn, rồi mở lại QR từ **Vé của tôi**. Thử URL của đơn và vé từ phiên User kia để đối chiếu HTTP 404. Khởi động lại Kestrel với cùng DB và cấu hình ký, đăng nhập lại và đối chiếu SHA-256 ảnh PNG.
3. Cho hai phiên chọn cùng ghế trước khi gửi. Ghi HTTP 201 và 409, thông báo của phiên thua và trạng thái ghế sau polling. Với hold thử rút ngắn hạn, refresh rồi kiểm tra nút xác nhận khi hết hạn và giữ lại ghế từ phiên kia. Thử confirm khi mất mạng và gửi lại khi mạng phục hồi.
4. Tạo đơn hai ghế giá 175.000 ₫ và đơn một ghế giá 250.000 ₫ trên suất đích. Đặt thêm đơn kiểm soát ở suất khác, sự kiện khác và các mốc ngay trước và đúng biên ngày Việt Nam. Archive sự kiện, lọc danh sách và dashboard theo sự kiện, suất và khoảng ngày. Mở chi tiết, quay lại bộ lọc và xóa lọc. Đối chiếu SQL độc lập để đạt 2 đơn, 3 vé, 600.000 ₫.
5. Ghi kết quả theo viewport, gồm thao tác bàn phím trên desktop và cuộn sơ đồ/bảng trong vùng ở 375 px. Lưu ảnh màn hình đã che dữ liệu phiên và QR. Ghi kết quả chạy Stress Lab và smoke triển khai bằng artifact riêng.
