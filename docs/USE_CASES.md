# Ca sử dụng EventSeat

![Ba tác nhân và 18 ca sử dụng](diagrams/use-case.svg)

Khách truy cập dùng các trang công khai. User là khách hàng đã đăng nhập. Admin quản lý danh mục, báo cáo và soát vé. Quyền Admin không tự cấp quyền giữ ghế của User.

| Mã | Ca sử dụng | Tác nhân chính | Kết quả |
|---|---|---|---|
| UC01 | Đăng ký | Khách | Tạo tài khoản khách hàng và nhận vai trò User. |
| UC02 | Đăng nhập | Khách, User, Admin | Xác thực tài khoản, chuyển về trang yêu cầu. |
| UC03 | Tìm sự kiện | Khách | Lọc tên và thể loại, phân trang kết quả công khai. |
| UC04 | Xem chi tiết | Khách | Đọc thông tin sự kiện và các suất còn hạn bán. |
| UC05 | Xem sơ đồ ghế | Khách | Xem giá và trạng thái ghế của suất đã chọn. |
| UC06 | Giữ ghế | User | Giữ trọn nhóm ghế với giá do máy chủ xác định. |
| UC07 | Nhả ghế | User | Giải phóng lượt giữ của mình trước khi xác nhận. |
| UC08 | Xác nhận đơn | User | Nhận một đơn và một vé cho mỗi ghế. |
| UC09 | Xem vé và QR | User | Tra cứu lịch sử, mở vé và lấy mã khi đã cấu hình khóa QR. |
| UC10 | Quản lý hồ sơ | User | Xem thông tin cá nhân và đổi mật khẩu. |
| UC11 | Quản lý sự kiện | Admin | Tạo nháp, công bố, tạm ngừng, mở bán lại hoặc lưu trữ. |
| UC12 | Quản lý suất diễn | Admin | Thiết lập giờ diễn, hạn bán và địa điểm khi còn nháp. |
| UC13 | Thiết kế sơ đồ | Admin | Tạo ghế hoặc chọn ghế từ địa điểm có sẵn và áp giá. |
| UC14 | Tra cứu đơn | Admin | Lọc và kiểm tra chi tiết đơn đã xác nhận. |
| UC15 | Check-in vé | Admin | Kiểm tra mã và ghi nhận lần vào cửa đầu tiên. |
| UC16 | Xem Dashboard | Admin | Đối chiếu doanh thu, sức chứa và lượt vào cửa. |
| UC17 | Xuất CSV | Admin | Tải tối đa 5.000 đơn theo bộ lọc. |
| UC18 | Chạy Stress Lab | Admin | Cho nhiều giao dịch tranh một ghế và kiểm tra kết quả. |

Trong luồng đặt vé trên web, UC06 bao gồm UC05. UC13 mở rộng UC12 khi cần chỉnh ghế. UC17 mở rộng UC14 khi Admin chọn xuất dữ liệu.

## UC06 · Giữ ghế

**Điều kiện đầu** — User chọn một suất còn bán của sự kiện Published.

1. Chọn ghế trong hạn mức còn lại trên sơ đồ và bấm giữ. Trình duyệt gửi ID suất, ID ghế và khóa yêu cầu.
2. Máy chủ khóa dữ liệu, kiểm tra trạng thái, hạn mức của sự kiện (mặc định 4 ghế mỗi tài khoản trên suất đó, tính cả vé đã mua và ghế còn hạn) và khả năng giữ cả nhóm.
3. Máy chủ ghi giá từng ghế và đặt hạn sớm hơn giữa giờ đóng bán và 10 phút sau khi lấy đủ khóa.

**Ngoại lệ** — Một ghế đã bị chiếm khiến cả nhóm thất bại. Tạm ngừng bán trả `409 SALES_PAUSED` cho lượt mới. Nếu mất phản hồi, gửi lại cùng khóa và nội dung để lấy kết quả cũ.

## UC08 · Xác nhận đơn

**Điều kiện đầu** — User sở hữu lượt giữ còn hạn. Sự kiện có thể đang tạm ngừng bán.

1. Chọn xác nhận thanh toán giả lập. Máy chủ đối chiếu chủ sở hữu, hạn và từng ghế dưới khóa.
2. Một giao dịch ghi đơn, vé và kết quả xác nhận. Giao diện mở trang đơn hàng.

**Ngoại lệ** — Hết hạn hoặc mất quyền giữ khiến giao dịch bị từ chối. Gửi lại sau khi thành công trả cùng đơn, kể cả với khóa mới. Lỗi ghi vé làm hoàn tác cả giao dịch.

## UC13 · Thiết kế sơ đồ

**Điều kiện đầu** — Admin mở suất của sự kiện nháp.

1. Chọn địa điểm. Với địa điểm mới, tạo theo mẫu hoặc nhập kích thước. Với địa điểm có sẵn, tải mã và vị trí gốc.
2. Chọn ghế, hàng hoặc vùng để áp giá. Ẩn các ghế cần loại, xem trước dưới góc nhìn khách và kiểm tra tổng tiền nếu bán hết.
3. Lưu suất. Máy chủ kiểm tra 1–300 ghế, giá nguyên không âm, mã và tọa độ duy nhất.

**Ngoại lệ** — Sai hình học địa điểm có sẵn hoặc sơ đồ rỗng bị từ chối. Ghế ẩn của địa điểm mới không được tạo. Tại địa điểm có sẵn, ghế ẩn chỉ bị loại khỏi suất này.

## UC15 · Check-in

**Điều kiện đầu** — Admin chọn đúng suất Published hoặc SalesPaused và đã cấu hình khóa QR.

1. Quét bằng camera hoặc nhập mã. Máy chủ xác minh mã, vé, sự kiện và suất.
2. Trong khoảng từ 2 giờ trước đến trước 4 giờ sau khi bắt đầu, ghi giờ sử dụng nếu vé chưa được quét.

**Ngoại lệ** — Mã sai, nhầm suất hoặc ngoài giờ không tiêu thụ vé. Nếu hai cửa cùng quét, chỉ một lần thành công. Development có tùy chọn thử ngoài giờ.

## UC11 · Điều hành bán vé

![Vòng đời sự kiện](diagrams/event-lifecycle.svg)

**Điều kiện đầu** — Admin đã tạo sự kiện nháp.

1. Thêm ít nhất một suất hợp lệ rồi công bố. Cấu trúc suất và giá bị khóa.
2. Tạm ngừng để chặn giữ mới. Mở lại khi còn ít nhất một suất chưa đến hạn đóng bán.
3. Xem số ghế đang giữ và số suất, đơn, vé còn chịu ảnh hưởng. Xác nhận lưu trữ khi đủ điều kiện. Lịch sử đơn và vé vẫn tra cứu được.

**Ngoại lệ** — Máy chủ kiểm tra lại dưới khóa khi lưu trữ. Còn ghế được giữ hợp lệ hoặc có vé của suất chưa đóng cổng sẽ trả 409, kể cả khi tất cả vé đã quét. Có thể lưu trữ nháp hoặc xóa nháp chưa có suất.

Xem [hợp đồng HTTP](API.md), [biểu đồ tuần tự](DIAGRAMS.md) và [các tình huống kiểm thử](TEST_PLAN.md).
