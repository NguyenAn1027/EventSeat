# Luồng giao diện

Các ảnh dưới đây chụp từ EventSeat chạy trên Chrome với dữ liệu mẫu, ở trạng thái chưa đăng nhập.

## Khám phá sự kiện

Từ trang chủ, chọn **Khám phá sự kiện** để tới danh mục. Người dùng có thể nhập tên, chọn thể loại, khoảng giá, ngày diễn và thứ tự sắp xếp. Mỗi thẻ cho biết tình trạng mở bán, lịch và mức giá khởi điểm.

![Danh mục với bộ lọc và ba thẻ sự kiện mẫu](images/events.png)

[events.js](../src/EventSeat.Web/wwwroot/js/events.js) yêu cầu HTML từ `/Events/Search` và cập nhật vùng kết quả. [EventsController](../src/EventSeat.Web/Controllers/EventsController.cs) dùng cùng dịch vụ truy vấn cho cả trang và danh sách trả về qua Fetch.

## Xem suất và chọn ghế

Trang chi tiết đặt lịch diễn, địa điểm và mức giá cạnh phần mô tả. Sân khấu nằm phía trên sơ đồ để người dùng định hướng. Mỗi ghế có mã, giá và trạng thái bằng chữ.

![Sự kiện Đêm nhạc dưới ánh đèn với sáu hàng ghế và ba mức giá](images/seats.png)

| Chú thích trên sơ đồ | Ý nghĩa |
|---|---|
| Trống | Có thể chọn. Máy chủ sẽ kiểm tra lại ở bước giữ ghế. |
| Đang chọn | Lựa chọn tạm trong trình duyệt. Người khác vẫn có thể giữ trước. |
| Tôi đang giữ | Tài khoản hiện tại có lượt giữ còn hiệu lực. |
| Người khác giữ | Ghế đang thuộc lượt giữ của một tài khoản khác. |
| Đã đặt | Vé đã được phát hành cho ghế này. |

Khách chưa đăng nhập có thể xem sơ đồ. Để đặt vé, đăng nhập tài khoản User, chọn tối đa 8 ghế và nhấn **Giữ ghế**. Kiểm tra tổng tiền cùng thời gian còn lại. Chọn **Hủy giữ ghế** nếu muốn trả ghế.

[seat-map.js](../src/EventSeat.Web/wwwroot/js/seat-map.js) lên lịch tải lại trạng thái mỗi 4 giây và cập nhật đồng hồ mỗi giây. Nếu mất phản hồi khi xác nhận, dùng **Gửi lại xác nhận** để kiểm tra kết quả. Khi tải lại trang, chọn lượt giữ còn hạn trong mục **Ghế bạn đang giữ**.

## Nhận vé và vào cửa

Sau khi xác nhận, mở chi tiết đơn hoặc **Vé của tôi**. Chọn vé theo ghế, dùng **Sao chép mã check-in** và dán vào biểu mẫu Check-in trong phiên Admin. Mã có chữ ký khác với ID vé hiển thị trên trang.

Nhân viên đối chiếu tên sự kiện, giờ diễn, ghế và kết quả. Nếu vé đã dùng, trang hiển thị thời điểm sử dụng đầu tiên. Xem [các trạng thái trả về](adr/003-ticketing-qr.md).

## Quản trị

- **Sự kiện** cho phép chuẩn bị suất và sơ đồ khi còn nháp. Sau khi công bố, thông tin mô tả vẫn chỉnh được nhưng cấu trúc chỗ ngồi được khóa.
- **Đơn hàng** và **Dashboard** dùng bộ lọc ngày xác nhận theo giờ Việt Nam. Muốn đối chiếu doanh thu, đặt cùng điều kiện trên hai trang và lưu ý CSV xuất tối đa 5.000 đơn.
- **Stress Lab** mô phỏng nhiều giao dịch tranh cùng ghế trong một phiên Admin. [Kế hoạch kiểm thử](TEST_PLAN.md) mô tả cách thử với nhiều phiên độc lập.
