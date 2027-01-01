# Cách kiểm thử EventSeat

## 1. Build và xUnit trên PostgreSQL

Dùng .NET SDK 10 và PostgreSQL 17. Chạy tại thư mục gốc trong PowerShell. Dùng một PostgreSQL kiểm thử riêng với quyền `CREATEDB` và thay thông tin kết nối mẫu. Fixture tạo database tên ngẫu nhiên, chạy migration, tạo dữ liệu thử và dọn database sau khi hoàn tất.

```powershell
$env:ConnectionStrings__DefaultConnection = 'Host=127.0.0.1;Port=5432;Database=postgres;Username=TEST_USER;Password=TEST_PASSWORD'
$env:EVENTSEAT_TEST_ADMIN_CONNECTION = $env:ConnectionStrings__DefaultConnection
dotnet restore EventSeat.slnx
dotnet build EventSeat.slnx -c Release --no-restore
dotnet test tests/EventSeat.Tests -c Release --no-build --logger "trx;LogFileName=eventseat.trx" --results-directory TestResults
```

Cả hai biến đều cần thiết. Ứng dụng đọc `ConnectionStrings__DefaultConnection` khi tạo host. [Fixture](../tests/EventSeat.Tests/CatalogIntegrationTests.cs) dùng `EVENTSEAT_TEST_ADMIN_CONNECTION` để quản lý database kiểm thử. Dùng cửa sổ lệnh riêng để các biến này không ghi đè cấu hình web đang chạy.

## 2. Kiểm tra HTTP

Khởi động [ứng dụng demo](../README.md) với Admin và khóa QR. Dùng Python 3.10 trở lên. Với bài kiểm tra thứ hai, đặt `EVENTSEAT_SMOKE_ADMIN_EMAIL` và `EVENTSEAT_SMOKE_ADMIN_PASSWORD` trong môi trường của script theo tài khoản Admin đã tạo. Các script tạo dữ liệu nên chỉ chạy trên môi trường thử.

```sh
python tests/smoke_http.py http://127.0.0.1:8080
python tests/smoke_phase1_http.py http://127.0.0.1:8080 --require-qr
```

[Smoke cơ bản](../tests/smoke_http.py) kiểm tra trang chi tiết theo hai trạng thái của lịch mẫu. Nếu còn mở bán, mỗi nút chọn suất phải trỏ tới đúng API ghế của suất đó. Nếu đã đóng bán, trang phải hiện thông báo hết suất. [Smoke nghiệp vụ](../tests/smoke_phase1_http.py) luôn tạo một suất tương lai nên chỉ chấp nhận sơ đồ đang mở. Cả hai dùng [BookingPage](../tests/smoke_support.py) để đọc HTML mà không phụ thuộc tên lớp CSS.

Smoke cơ bản tìm đủ năm mã sự kiện mẫu qua các trang, cho phép tồn tại sự kiện do lần thử trước tạo. Smoke nghiệp vụ giữ lại sự kiện có vé và xác minh tạm ngừng bán, xác nhận lượt còn hạn, chặn lưu trữ và mở bán lại. Script còn kiểm tra quyền truy cập và các thành phần chính của Live Monitor và Check-in. Khi có QR, script dùng vé vừa tạo để gửi mã hai lần và kiểm tra lần thứ hai bị từ chối. Kiểm tra camera và cập nhật trực tiếp trên trình duyệt được mô tả ở mục 3.

[Workflow CI](../.github/workflows/ci.yml) còn lưu định danh đơn, vé và thông tin kiểm tra QR, dừng Compose rồi khởi động lại với cùng volume và khóa để đối chiếu dữ liệu.

## 3. Các trường hợp cần kiểm tra trên giao diện

Bảng này mô tả kết quả kỳ vọng. Xem [kết quả chạy thực tế](TEST_RESULTS.md) để biết phạm vi đã xác minh.

| Yêu cầu | Thao tác | Kết quả kỳ vọng |
|---|---|---|
| F01 | Lọc theo tên tiếng Việt, đổi thể loại, ngày và giá, xóa bộ lọc | Thẻ sự kiện thay đổi tại chỗ, bản nháp không xuất hiện. |
| F02 | Đăng ký, đổi mật khẩu rồi đăng nhập lại. Mở trang Admin bằng User. | Mật khẩu mới có hiệu lực, trang Admin trả 403 cho User. |
| F03 | Tạo nháp, thêm suất, công bố, tạm ngừng, mở lại và lưu trữ | Chỉ Published và SalesPaused hiện công khai. Chặn lưu trữ khi có ghế đang giữ hoặc suất có vé chưa đóng cổng. |
| F04–F05 | Hai tài khoản mở cùng suất. A giữ A1, B thử giữ A1 cùng A2. | Nếu yêu cầu B tới server khi A1 đang được giữ, B nhận 409. A2 không bị giữ riêng. |
| F05 | Tải lại khi đang giữ, thử hủy và thử chờ hết hạn ở hai lượt khác nhau | Hạn giữ không kéo dài khi tải lại. Người khác có thể giữ lại ghế sau khi hủy hoặc hết hạn. |
| F06 | Xác nhận 2 ghế và gửi lại yêu cầu | Một đơn, đúng 2 vé và tổng tiền khớp giá lúc giữ. |
| F07 | Mở vé bằng chủ vé, Admin rồi một User khác | Hai phiên đầu đọc được vé. User khác nhận 404 khi lấy chi tiết hoặc mã check-in. |
| F08 | Lọc dashboard và xuất CSV cùng khoảng ngày | Số liệu khớp với các đơn tương ứng. File giới hạn 5.000 đơn. |
| F09 | Chọn suất đang mở cổng, dán mã hợp lệ hai lần rồi thử mã sai | Lần đầu thành công, lần sau báo đã dùng và giữ nguyên giờ vào. Mã sai không làm tăng bộ đếm. |
| F10 | Chọn ghế trống trên database thử, chạy Stress Lab với 50 giao dịch | Một giao dịch giữ thành công, các giao dịch còn lại báo xung đột. Kiểm tra ghế được trả sau khi thử. |

### Kiểm tra sơ đồ, hạn mức và cổng

| Tình huống | Kỳ vọng |
|---|---|
| Tạo 6 hàng × 10 ghế, áp giá cho A–B, ẩn và hoàn tác, lưu rồi mở lại | Mã, vị trí và giá khớp. Không cho tạo 31 × 10 ghế. Địa điểm cũ giữ nguyên vị trí. |
| Cùng một tài khoản gửi đồng thời hai yêu cầu, mỗi yêu cầu 3 ghế khác nhau trên cùng suất, hạn mức 4 | Một lượt thành công, lượt còn lại trả 409. Giữ thêm 1 ghế được, ghế thứ 5 bị từ chối. |
| Admin chọn 2, 4, 6 hoặc 8 ghế rồi thử gửi giá trị 5 | Mức hợp lệ được lưu. Giá trị 5 bị từ chối và không thay đổi mức đã lưu. |
| Mua 1 vé rồi giữ thêm ghế cho cùng suất | Vé đã mua và ghế còn hạn cùng tính vào hạn mức. Tài khoản khác có hạn mức riêng. |
| Tạo lượt giữ khi còn hơn 10 phút hoặc chỉ còn 2 phút trước giờ đóng bán | Thời hạn lần lượt là 10 phút và thời gian còn lại đến giờ đóng bán. |
| Gửi yêu cầu tạo giữ thứ 31 trong một phút | Nhận 429 và `Retry-After`. Tài khoản khác vẫn giữ ghế được. |
| Đưa vé sai sự kiện, sai suất, quá sớm hoặc quá muộn | Không cập nhật `CheckedInAt`. Khi hai cổng quét cùng vé đúng giờ, đúng một cổng nhận `ok`. |
| Khởi tạo database mới rồi chạy lại | Năm lịch công khai vào 19 giờ Việt Nam trong tương lai, giữ nguyên khi khởi tạo lại. |

### Kiểm tra khi kết nối hoặc quyền thiết bị thay đổi

| Luồng | Thao tác | Tiêu chí đạt |
|---|---|---|
| F04–F05 · SignalR | Mở cùng suất ở hai phiên, giữ rồi trả ghế và đặt lại. Ngắt WebSocket ở phiên quan sát, chờ kết nối lại và lặp lại. | Phiên quan sát cập nhật đúng ghế mà không tải lại trang. Đổi suất rồi quay lại vẫn nhận trạng thái đúng. |
| F04 · Dự phòng | Chặn riêng `signalr.min.js`, tải lại trang và để tab hiển thị. | Sơ đồ đối chiếu trạng thái qua HTTP sau mỗi 4 giây. |
| F09 · Camera | Chọn đúng suất trên localhost hoặc HTTPS. Thử từ chối quyền, sau đó cấp quyền và quét vé thử hai lần. | Nhập tay được khi từ chối. Camera dừng sau khi đọc. Hai lần gửi trả `ok` rồi `already_used`. Tổng số vé đã vào cửa chỉ tăng một. |
| F10 · Live Monitor | Chọn từng ô, mở lịch sử và xuất CSV sau bốn mức tải trong một tab mới. Chạy thêm một lượt khi chặn SignalR. | Có 185 dòng yêu cầu ngoài tiêu đề CSV. Khi mất SignalR, kết quả cuối vẫn khớp báo cáo POST. |

## 4. Hai cách kiểm tra tranh chấp

**Trang Admin.** Chọn sự kiện, suất và một ghế trống. Chạy lần lượt 10, 25, 50 và 100 lượt. [StressLabService](../src/EventSeat.Web/Modules/Administration/StressLabService.cs) mở kết nối trước khi tính thời gian tranh ghế. Các giao dịch dùng chung một tài khoản Admin và cùng hàm giữ ghế với luồng mua vé. Chỉ lỗi nghiệp vụ `SEAT_UNAVAILABLE` được tính là xung đột. Kiểm tra đúng một lượt giữ hợp lệ, không có lỗi và ghế trở lại trạng thái trống sau khi dọn.

Compose đặt `max_connections=130`. Trong Development, pool mặc định của ứng dụng là 110 nếu chuỗi kết nối chưa đặt giới hạn. Trên PostgreSQL riêng, kiểm tra `SHOW max_connections` và số kết nối còn trống trước khi đo. Nếu thiếu kết nối, một số lượt xếp hàng. Xem số giao dịch mở đồng thời cao nhất trong báo cáo để biết mức song song thực tế. Thời gian chuẩn bị, thời gian tranh ghế và độ trễ từng giao dịch được ghi riêng.

**50 phiên HTTP.** [Script Python](../tests/stress_holds_http.py) tạo 50 User độc lập và gọi API thật. Chạy Kestrel trên `127.0.0.1` với một database mới có tên dạng `eventseat_stress_demo`, `Maximum Pool Size=60` và tài khoản Admin thử. Khởi tạo như [hướng dẫn CLI](ARCHITECTURE.md) nhưng thay database và cổng tương ứng. Trong terminal chạy script, đặt hai biến Admin ở mục 2, thêm `psql` vào PATH và cấu hình xác thực PostgreSQL cho database đó.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:PGDATABASE = 'eventseat_stress_demo'
$env:PGPORT = '5432'
$env:PGUSER = 'TEST_USER'
python tests/stress_holds_http.py http://127.0.0.1:8080 --allow-stress --revision (git rev-parse --short HEAD) --dotnet (dotnet --version) --pool-size 60
```

Kỳ vọng 1 phản hồi 201, 49 phản hồi 409 và 0 lỗi máy chủ. Kiểm tra kết quả sau xác nhận bằng [các truy vấn SQL](../tests/stress_holds_audit.sql). Ghi lại phiên bản, cấu hình kết nối và độ trễ khi so sánh các lần chạy.

## Kiểm tra hồi quy trước khi nộp

| Tình huống | Kết quả cần quan sát |
|---|---|
| Mở Builder mới, chọn lần lượt 4 mẫu | Mặc định 60 ghế. Mini 24, Standard 60, Premium 96, Large 180. Từ chối 301 ghế. |
| Chọn một hàng, cả sơ đồ và một vùng. Áp giá, ẩn một ghế, làm lại rồi hoàn tác | JSON, chú thích và tổng giá cùng thay đổi. Mở xem trước hai lần vẫn đúng số ghế. |
| Tạo lại sau khi sửa hoặc rời trang | Có cảnh báo. Hủy thao tác giữ nguyên sơ đồ. |
| Tạm ngừng từ trang chi tiết khi khách đang giữ ghế | Khách thấy trạng thái mới sau đồng bộ. Giữ mới trả 409. Xác nhận và check-in đúng giờ vẫn thành công. |
| Tranh chấp lưu trữ với giữ hoặc xác nhận | Không có trường hợp sự kiện đã lưu trữ nhưng còn lượt giữ hợp lệ hoặc vé chưa qua giờ đóng cổng. |
| Dashboard, đơn ở hai phía mốc 00 giờ Việt Nam | Đơn được nhóm đúng ngày. Lọc 7 ngày, 30 ngày và quay lại khôi phục URL. Sức chứa không đổi khi chỉ lọc ngày. |
| Mở Dashboard, Builder, trang khách và chi tiết quản trị | Kiểm tra 390, 768, 1366 và 1920 px. Trang không tràn ngang, vùng ghế và bảng có thể cuộn riêng. |
