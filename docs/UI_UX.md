# Luồng giao diện

Ảnh chụp trên Chrome với dữ liệu mẫu. Danh mục và sơ đồ ghế hiển thị ở phiên khách. Check-in và Stress Lab yêu cầu tài khoản Admin.

![Trang chủ EventSeat](images/home.png)

## Khám phá sự kiện

Từ trang chủ, chọn **Khám phá sự kiện** để tới danh mục. Người dùng có thể nhập tên, chọn thể loại, khoảng giá, ngày diễn và thứ tự sắp xếp. Mỗi thẻ cho biết tình trạng mở bán, lịch và mức giá khởi điểm.

![Danh mục với bộ lọc và ba thẻ sự kiện mẫu](images/events.png)

[events.js](../src/EventSeat.Web/wwwroot/js/events.js) yêu cầu HTML từ `/Events/Search` và cập nhật vùng kết quả. [EventsController](../src/EventSeat.Web/Controllers/EventsController.cs) dùng cùng dịch vụ truy vấn cho cả trang và danh sách trả về qua Fetch.

## Xem suất và chọn ghế

Trang chi tiết đặt lịch diễn, địa điểm và mức giá cạnh phần mô tả. Sân khấu nằm phía trên sơ đồ để người dùng định hướng. Màu viền chia các hàng theo giá. Trỏ chuột hoặc dùng phím Tab để xem thông tin ghế. Khi chọn B3, bảng bên cạnh hiện giá, số ghế và tổng tiền.

![Sự kiện Đêm nhạc dưới ánh đèn với sáu hàng ghế và ba mức giá](images/seats.png)

| Chú thích trên sơ đồ | Ý nghĩa |
|---|---|
| Trống | Có thể chọn. Máy chủ sẽ kiểm tra lại ở bước giữ ghế. |
| Đang chọn | Lựa chọn tạm trong trình duyệt. Người khác vẫn có thể giữ trước. |
| Tôi đang giữ | Tài khoản hiện tại có lượt giữ còn hiệu lực. |
| Người khác giữ | Ghế đang thuộc lượt giữ của một tài khoản khác. |
| Đã đặt | Vé đã được phát hành cho ghế này. |

Khách chưa đăng nhập có thể xem sơ đồ. Để đặt vé, đăng nhập tài khoản User, xem số vé đã mua và ghế đang giữ, chọn trong hạn mức còn lại (mặc định 4 ghế mỗi tài khoản cho một suất) và nhấn **Giữ ghế**. Kiểm tra tổng tiền cùng thời gian còn lại. Chọn **Hủy giữ ghế** nếu muốn trả ghế.

[seat-map.js](../src/EventSeat.Web/wwwroot/js/seat-map.js) nhận thông báo SignalR khi ghế được giữ, trả hoặc đặt. Trình duyệt vẫn đối chiếu trạng thái mỗi 4 giây để nhận biết lượt giữ hết hạn hoặc bù khi mất kết nối và cập nhật đồng hồ mỗi giây. Nếu mất phản hồi khi xác nhận, dùng **Gửi lại xác nhận** để kiểm tra kết quả. Khi tải lại trang, chọn lượt giữ còn hạn trong mục **Ghế bạn đang giữ**.

## Thiết kế sơ đồ trong trang quản trị

1. Mở sự kiện nháp, chọn **Thêm suất diễn** và nhập lịch giờ Việt Nam.
2. Chọn địa điểm mới, nhập tên và địa chỉ. Chọn Mini, Standard, Premium, Large hoặc tùy chỉnh hàng và cột. Điền giá cơ sở rồi bấm **Tạo sơ đồ mới**. Tổng số ghế tối đa là 300.
3. Chọn hàng đầu và cuối, bấm **Chọn vùng**, nhập giá và bấm **Áp giá**. Có thể chọn riêng từng ghế. Màu và chú thích thể hiện các mức giá.
4. **Ẩn ghế** loại ghế khỏi suất. Chọn lại ghế gạch ngang để khôi phục trước khi lưu. Có thể hoàn tác tối đa 20 thao tác và làm lại. Bấm **Xem như khách** để xem sơ đồ sau khi bỏ ghế ẩn. Khi tạo địa điểm mới, chỉ ghế còn hiển thị được tạo trong cơ sở dữ liệu.
5. Bấm **Lưu suất diễn**. Với địa điểm có sẵn, sơ đồ gốc cố định. Người quản trị có thể chọn một phần ghế và đặt giá khác nhau theo suất. Dữ liệu JSON nâng cao vẫn có thể nhập thủ công.

Ghế đang chọn có nền xanh chanh, ghế bị ẩn có nền xám và gạch ngang. Các mức giá dùng chung bảng màu với giao diện khách. Khi có thay đổi, trang hỏi trước khi tạo lại sơ đồ hoặc rời trang.

![Thiết kế các vùng giá theo hàng](images/builder.png)

## Nhận vé và vào cửa

Sau khi xác nhận, mở chi tiết đơn hoặc **Vé của tôi**. Chọn vé theo ghế. Trong phiên Admin, mở **Check-in → chọn suất → Bật camera** trên localhost hoặc HTTPS rồi đưa QR vào khung. Trình duyệt đọc QR ngay trên thiết bị và gửi chuỗi mã để check-in tự động. Camera tắt sau khi đọc. Chọn **Quét vé tiếp theo** để tiếp tục. Khi không dùng camera, chọn **Sao chép mã check-in** trên vé và dán vào biểu mẫu. Mã có chữ ký khác với ID vé hiển thị trên trang.

![Màn hình Check-in trước khi bật camera, với ô nhập mã và lịch sử vào cửa](images/checkin.png)

Cổng mở từ 2 giờ trước đến 4 giờ sau giờ diễn. Trong Development, **Thử ngoài giờ** cho phép kiểm tra vé tương lai và vẫn ghi nhận vé đã dùng. Nhân viên đối chiếu tên sự kiện, giờ diễn, ghế và kết quả. Nếu vé đã dùng, trang hiển thị thời điểm sử dụng đầu tiên. Xem [các trạng thái trả về](adr/003-ticketing-qr.md).

Màn hình hiển thị tối đa 5 vé vào cửa gần nhất của suất đang chọn. Bộ đếm và lịch sử cập nhật khi tải trang hoặc gửi mã. Nếu trình duyệt từ chối camera, ô nhập thủ công vẫn dùng được.

## Quản trị

- **Sự kiện** cho phép chuẩn bị suất và sơ đồ khi còn nháp. Sau khi công bố, thông tin mô tả vẫn chỉnh được nhưng cấu trúc chỗ ngồi được khóa.
- **Đơn hàng** và **Dashboard** dùng bộ lọc ngày xác nhận theo giờ Việt Nam. Muốn đối chiếu doanh thu, đặt cùng điều kiện trên hai trang và lưu ý CSV xuất tối đa 5.000 đơn.

## Stress Lab

**Stress Lab** mô phỏng nhiều giao dịch tranh cùng ghế trong một phiên Admin. **Live Monitor** hiển thị từng yêu cầu. Chọn một ô để xem kết quả và độ trễ. Mở lịch sử để so sánh 8 lượt gần nhất trong tab và xuất CSV.

![Lưới 100 yêu cầu và bảng so sánh bốn mức tải](images/stress-lab.png)

Ô xanh sáng là giao dịch thắng, xanh đậm là xung đột, đỏ là lỗi. Lịch sử lưu trong `sessionStorage` của tab khi trình duyệt cho phép. Tải CSV trước khi đóng tab nếu cần giữ kết quả.

[Kế hoạch kiểm thử](TEST_PLAN.md) mô tả cách thử với nhiều phiên độc lập.

## Kiểm tra trước khi lưu trữ

Mở chi tiết sự kiện và chọn **Lưu trữ**. Nếu còn lượt giữ hoặc suất có vé chưa đóng cổng, chọn **Tạm ngừng bán** để giữ quyền lợi khách đã đặt. Tải lại số liệu bằng **Kiểm tra lại** trước khi xác nhận lưu trữ.

## Đọc Dashboard

![Dashboard trên dữ liệu kiểm thử](images/dashboard.png)

Chọn khoảng ngày rồi đối chiếu doanh thu giả lập với danh sách đơn. Bảng theo sự kiện dùng số ghế đã bán chia cho sức chứa và số vé đã quét chia cho số vé đã phát hành. Cả hai tỷ lệ hiển thị 0% nếu mẫu số bằng 0. Ghế trống là sức chứa trừ ghế đã bán và ghế đang giữ, kể cả ở suất đã hết hạn bán.
