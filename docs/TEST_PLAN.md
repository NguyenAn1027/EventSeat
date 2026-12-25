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

[Workflow CI](../.github/workflows/ci.yml) còn lưu định danh đơn, vé và thông tin kiểm tra QR, dừng Compose rồi khởi động lại với cùng volume và khóa để đối chiếu dữ liệu.

## 3. Các trường hợp cần kiểm tra trên giao diện

Bảng này mô tả kết quả kỳ vọng. Xem [kết quả chạy thực tế](TEST_RESULTS.md) để biết phạm vi đã xác minh.

| Yêu cầu | Thao tác | Kết quả kỳ vọng |
|---|---|---|
| F01 | Lọc theo tên tiếng Việt, đổi thể loại, ngày và giá, xóa bộ lọc | Thẻ sự kiện thay đổi tại chỗ, bản nháp không xuất hiện. |
| F02 | Đăng ký, đổi mật khẩu rồi đăng nhập lại. Mở trang Admin bằng User. | Mật khẩu mới có hiệu lực, trang Admin trả 403 cho User. |
| F03 | Tạo nháp, thêm suất và ghế, công bố rồi lưu trữ | Danh mục chỉ hiển thị sự kiện trong thời gian công bố. |
| F04–F05 | Hai tài khoản mở cùng suất. A giữ A1, B thử giữ A1 cùng A2. | Nếu yêu cầu B tới server khi A1 đang được giữ, B nhận 409. A2 không bị giữ riêng. |
| F05 | Tải lại khi đang giữ, thử hủy và thử chờ hết hạn ở hai lượt khác nhau | Hạn giữ không kéo dài khi tải lại. Người khác có thể giữ lại ghế sau khi hủy hoặc hết hạn. |
| F06 | Xác nhận 2 ghế và gửi lại yêu cầu | Một đơn, đúng 2 vé và tổng tiền khớp giá lúc giữ. |
| F07 | Mở vé bằng chủ vé, Admin rồi một User khác | Hai phiên đầu đọc được vé. User khác nhận 404 khi lấy chi tiết hoặc mã check-in. |
| F08 | Lọc dashboard và xuất CSV cùng khoảng ngày | Số liệu khớp với các đơn tương ứng. File giới hạn 5.000 đơn. |
| F09 | Dán mã hợp lệ hai lần rồi thử mã sai | Lần đầu thành công, lần sau báo đã dùng và giữ nguyên giờ vào. Mã sai không làm tăng bộ đếm. |
| F10 | Chọn ghế trống trên database thử, chạy Stress Lab với 50 giao dịch | Một giao dịch giữ thành công, các giao dịch còn lại báo xung đột. Kiểm tra ghế được trả sau khi thử. |

## 4. Hai cách kiểm tra tranh chấp

**Trang Admin.** [AdminStressLabController](../src/EventSeat.Web/Controllers/AdminStressLabController.cs) tạo nhiều tác vụ dưới cùng tài khoản Admin, mỗi tác vụ dùng giao dịch riêng. Sau khi đối chiếu, controller dọn các lượt giữ mô phỏng. Đây là phép thử khóa trong cơ sở dữ liệu. Các mã kết quả trên trang do controller thống kê nội bộ.

**50 phiên HTTP.** [Script Python](../tests/stress_holds_http.py) tạo 50 User độc lập và gọi API thật. Chạy Kestrel trên `127.0.0.1` với một database mới có tên dạng `eventseat_stress_demo`, `Maximum Pool Size=60` và tài khoản Admin thử. Khởi tạo như [hướng dẫn CLI](ARCHITECTURE.md) nhưng thay database và cổng tương ứng. Trong terminal chạy script, đặt hai biến Admin ở mục 2, thêm `psql` vào PATH và cấu hình xác thực PostgreSQL cho database đó.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:PGDATABASE = 'eventseat_stress_demo'
$env:PGPORT = '5432'
$env:PGUSER = 'TEST_USER'
python tests/stress_holds_http.py http://127.0.0.1:8080 --allow-stress --revision (git rev-parse --short HEAD) --dotnet (dotnet --version) --pool-size 60
```

Kỳ vọng 1 phản hồi 201, 49 phản hồi 409 và 0 lỗi máy chủ. Kiểm tra kết quả sau xác nhận bằng [các truy vấn SQL](../tests/stress_holds_audit.sql). Ghi lại phiên bản, cấu hình kết nối và độ trễ khi so sánh các lần chạy.
