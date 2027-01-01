# Yêu cầu và tiêu chí nghiệm thu

EventSeat quản lý vòng đời của một chỗ ngồi từ lúc mở bán đến khi người có vé vào cửa. Đơn vị bán là **một ghế của một suất diễn**. Cùng ghế tại cùng địa điểm có thể bán cho các suất khác nhau.

## Chức năng

| Mã | Người thực hiện | Tiêu chí quan sát được |
|---|---|---|
| F01 | Khách truy cập | Xem sự kiện đã công bố. Tìm theo tên, lọc thể loại, ngày, giá và sắp xếp mà không phải tải lại toàn trang. |
| F02 | Người dùng | Đăng ký, đăng nhập, xem hồ sơ, đổi mật khẩu và đăng xuất. Tài khoản khách hàng không truy cập được trang Admin. |
| F03 | Admin | Tạo nháp, thêm suất, tạo 1–300 ghế theo hàng và cột, áp giá từng ghế hoặc từng vùng, ẩn và khôi phục ghế trước khi công bố. Tạm ngừng bán giữ nguyên quyền xác nhận lượt còn hạn và soát vé. Chặn lưu trữ khi còn lượt giữ hợp lệ hoặc suất có vé chưa đóng cổng. Sự kiện đã lưu trữ biến mất khỏi danh mục công khai. |
| F04 | Khách truy cập | Xem sơ đồ theo vùng giá. Nhận thay đổi khi phiên khác giữ, trả hoặc đặt ghế cùng suất qua SignalR. Nếu mất kết nối, sơ đồ vẫn cập nhật định kỳ. Ghế đang chọn chỉ tồn tại trên giao diện cho đến khi máy chủ nhận giữ thành công. |
| F05 | User | Áp dụng hạn mức mỗi tài khoản và suất (mặc định 4, Admin chọn 2/4/6/8 theo sự kiện) cho tổng vé đã mua và ghế đang giữ, kể cả khi gửi đồng thời nhiều yêu cầu, khôi phục lượt giữ khi tải lại và hủy trước khi xác nhận. |
| F06 | User | Xác nhận giả lập tạo một đơn theo giá lúc giữ và một vé cho mỗi ghế. Gửi lại yêu cầu cho cùng lượt giữ đã xác nhận trả về đơn cũ. |
| F07 | Chủ vé, Admin | Mở chi tiết vé đã phát hành kể cả khi sự kiện được lưu trữ. Nếu có khóa hợp lệ, xem QR và sao chép mã check-in. |
| F08 | Admin | Lọc đơn theo sự kiện, suất và khoảng ngày, xuất CSV, đối chiếu số đơn, số vé và tổng doanh thu. Xem doanh thu từng ngày, tỷ lệ lấp đầy và check-in theo sự kiện. |
| F09 | Admin | Quét QR bằng camera hoặc nhập mã thủ công. Đối chiếu chữ ký, sự kiện, suất và giờ vào cửa. Chỉ ghi giờ sử dụng lần đầu. Xem bộ đếm và lịch sử theo suất. |
| F10 | Admin | Chọn sự kiện, suất và ghế trống trong Stress Lab. Chạy 10, 25, 50 hoặc 100 lượt, theo dõi từng yêu cầu trên Live Monitor, kiểm tra số giao dịch đồng thời và trạng thái sau khi dọn. So sánh lịch sử và xuất CSV. |

## Quy tắc cần giữ đúng

- **Thời gian.** Hạn giữ là mốc sớm hơn giữa 10 phút từ lúc quyết định giữ và giờ đóng bán. Đồng hồ trên trình duyệt chỉ giúp người dùng theo dõi.
- **Toàn vẹn.** Nếu một ghế không khả dụng, cả nhóm bị từ chối. Một ghế của suất chỉ có tối đa một vé. Một lượt giữ chỉ chuyển thành tối đa một đơn.
- **Quyền truy cập.** Người dùng khác không được đọc đơn hoặc vé ngoài phạm vi của mình. Máy chủ xác định giá và tài khoản thực hiện giao dịch.
- **Tiền và ngày giờ.** Giá tính bằng VND. Thời điểm giao dịch lưu theo UTC. Bộ lọc ngày trên dashboard tính theo giờ Việt Nam.
- **Khả năng phục hồi.** Khi mất phản hồi, giao diện có thể gửi lại cùng khóa yêu cầu. Khởi động lại với cùng dữ liệu và khóa QR phải giữ được đơn và vé.

## Giới hạn

Dự án mô phỏng thanh toán, chưa tích hợp cổng thu tiền, hoàn tiền hoặc bán lại vé. Hủy giữ chỉ áp dụng trước khi có đơn. Khung giờ check-in mặc định dùng chung cho các suất, từ 2 giờ trước đến 4 giờ sau khi bắt đầu. Hệ thống chưa phân công nhân viên theo từng cổng vật lý.

Xem [đặc tả ca sử dụng](USE_CASES.md), [kế hoạch kiểm thử](TEST_PLAN.md), [kết quả theo phiên bản](TEST_RESULTS.md) và [hợp đồng HTTP](API.md).
