# Các hạng mục đã tích hợp

Bảng dưới đây tổng hợp các thay đổi đã hợp nhất vào [nhánh main](https://github.com/NguyenAn1027/EventSeat/commits/main/) đến commit `4cdefec`. Mỗi liên kết dẫn tới phần thay đổi mã nguồn, lịch sử commit và trao đổi của pull request.

| Hạng mục | Phần việc | Pull request |
|---|---|---|
| Nền tảng | Khởi tạo solution, PostgreSQL, kiểm thử và Docker | [#1](https://github.com/NguyenAn1027/EventSeat/pull/1) |
| Tài khoản và danh mục | Identity, phân quyền, quản trị sự kiện và tìm kiếm tiếng Việt | [#2](https://github.com/NguyenAn1027/EventSeat/pull/2), [#4](https://github.com/NguyenAn1027/EventSeat/pull/4), [#5](https://github.com/NguyenAn1027/EventSeat/pull/5) |
| Sơ đồ và giữ ghế | Hiển thị trạng thái theo suất, khóa ghế, kiểm soát thời hạn | [#6](https://github.com/NguyenAn1027/EventSeat/pull/6), [#7](https://github.com/NguyenAn1027/EventSeat/pull/7) |
| Đơn và vé | Xác nhận đơn, phát vé, lịch sử vé và QR có chữ ký | [#8](https://github.com/NguyenAn1027/EventSeat/pull/8), [#9](https://github.com/NguyenAn1027/EventSeat/pull/9) |
| Báo cáo | Danh sách đơn và dashboard doanh thu | [#10](https://github.com/NguyenAn1027/EventSeat/pull/10) |
| Kiểm thử | Kiểm thử PostgreSQL, tranh chấp qua HTTP và kiểm tra trình duyệt | [#11](https://github.com/NguyenAn1027/EventSeat/pull/11) |
| Giao diện và vận hành | Bộ lọc, hồ sơ, hủy giữ, xuất CSV, check-in và Stress Lab trên web | [#12](https://github.com/NguyenAn1027/EventSeat/pull/12) |

## Các thay đổi sau mốc 4cdefec

Trình tạo sơ đồ, phân vùng giá, giới hạn giữ ghế, lịch mẫu động, đồng bộ SignalR, Live Monitor và soát vé QR theo suất được bổ sung sau các PR trong bảng. Xem [luồng giao diện](UI_UX.md) và [kết quả kiểm thử](TEST_RESULTS.md) để đối chiếu phạm vi hiện tại.

## Phạm vi ghi nhận

Các PR trên được hợp nhất từ các nhánh thuộc `NguyenAn1027`. Tài liệu và bộ khung ban đầu có sử dụng hỗ trợ trong quá trình chuẩn bị. Lịch sử Git xác nhận các thay đổi đã đưa vào kho mã. Việc thiết kế, kiểm thử thủ công và phối hợp ngoài Git chưa có đủ dữ liệu để phân bổ theo từng thành viên hoặc tính tỷ lệ đóng góp.

Có thể đối chiếu các thay đổi về quản trị, thiết kế ghế, soát vé và báo cáo với [đặc tả nghiệp vụ](USE_CASES.md). Xem thêm [kết quả kiểm thử](TEST_RESULTS.md).
