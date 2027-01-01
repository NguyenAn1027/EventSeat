# Kiến trúc và cách chạy cục bộ

EventSeat chạy trong một tiến trình ASP.NET Core MVC. Cùng một ứng dụng phục vụ HTML Razor, API JSON và các trang quản trị. PostgreSQL lưu trạng thái dùng chung giữa các phiên trình duyệt.

```mermaid
flowchart LR
  Browser[Trình duyệt] -->|HTML và biểu mẫu| MVC[ASP.NET Core MVC]
  Browser -->|Fetch| MVC
  MVC -->|SignalR| Browser
  MVC --> Identity[Identity]
  MVC --> Catalog[Catalog]
  MVC --> Booking[Booking]
  MVC --> Admin[Administration]
  Identity --> DB[(PostgreSQL 17)]
  Catalog --> DB
  Booking --> DB
  Admin --> DB
```

Xem [ca sử dụng và bốn sơ đồ tuần tự](DIAGRAMS.md) để theo dõi đường đi của yêu cầu qua các thành phần.

## Tìm mã nguồn theo nghiệp vụ

| Điểm bắt đầu | Trách nhiệm |
|---|---|
| [Program.cs](../src/EventSeat.Web/Program.cs) | Đăng ký dịch vụ, cấu hình cookie, chính sách Admin, chống giả mạo yêu cầu, khởi tạo dữ liệu và kiểm tra sức khỏe. |
| [Controllers](../src/EventSeat.Web/Controllers) | Đọc tham số, kiểm tra quyền, trả Razor, JSON hoặc CSV. Check-in cập nhật vé có điều kiện. Stress Lab gọi [StressLabService](../src/EventSeat.Web/Modules/Administration/StressLabService.cs) để thử tranh ghế và dọn dữ liệu. |
| [Catalog](../src/EventSeat.Web/Modules/Catalog) | Truy vấn sự kiện công khai, lịch diễn, giá và chuyển đổi thời gian Việt Nam. |
| [Booking](../src/EventSeat.Web/Modules/Booking) | Tạo và hủy lượt giữ, xác nhận đơn, xử lý yêu cầu gửi lại, phát vé và tạo QR. |
| [Administration](../src/EventSeat.Web/Modules/Administration) | Quản lý sự kiện, suất diễn, xem đơn, xuất dữ liệu và tính số liệu dashboard. |
| [Data](../src/EventSeat.Web/Data) | Mô hình EF Core, migration và dữ liệu mẫu. |
| [Views](../src/EventSeat.Web/Views) và [JavaScript](../src/EventSeat.Web/wwwroot/js) | Kết xuất phía máy chủ, cập nhật danh mục và sơ đồ ghế bằng Fetch. |

## Tài khoản và phân quyền

ASP.NET Core Identity dùng cookie đăng nhập. Đăng ký cấp vai trò `User`. Tài khoản `Admin` có thể được tạo khi chạy khởi tạo với email và mật khẩu riêng. Hai vai trò phục vụ hai luồng khác nhau. Dùng một tài khoản khách hàng riêng để thử mua vé.

Ứng dụng yêu cầu email duy nhất và mật khẩu từ 10 ký tự. Người dùng có thể xem hồ sơ, đổi mật khẩu và đăng xuất. Đăng nhập sai có thể kích hoạt khóa tài khoản. Bản demo cho phép đăng nhập sau đăng ký mà không cần xác nhận email.

MVC kiểm tra token chống giả mạo trên các yêu cầu thay đổi dữ liệu. Trình duyệt gửi cookie cùng token từ biểu mẫu. Với API giữ ghế, máy chủ xác định người dùng từ phiên đăng nhập. Trang chi tiết đơn và vé kiểm tra chủ sở hữu hoặc quyền Admin trước khi trả dữ liệu.

## Từ tìm kiếm đến check-in

1. `EventsController.Search` trả partial view `_EventCards`. Trình duyệt thay danh sách kết quả mà vẫn giữ biểu mẫu tìm kiếm.
2. Trình duyệt lấy JSON sơ đồ theo suất. `HoldService` khóa ghế, xác định hạn theo giờ cơ sở dữ liệu rồi ghi giá tại lúc giữ.
3. `ConfirmService` kiểm tra lại lượt giữ, ghi đơn và vé trong cùng giao dịch. [ADR-002](adr/002-seat-concurrency.md) mô tả thứ tự khóa và xử lý khi gửi lại.
4. Khi mở trang vé, `TicketQrService` tạo QR từ ID vé đã phát hành. [ADR-003](adr/003-ticketing-qr.md) mô tả điều kiện ghi nhận vào cửa.

## Cập nhật thời gian thực

[LiveUpdates.cs](../src/EventSeat.Web/Modules/Booking/LiveUpdates.cs) định nghĩa hai hub. [realtime.js](../src/EventSeat.Web/wwwroot/js/realtime.js) quản lý kết nối, trạng thái hiển thị và việc kết nối lại.

| Luồng | Máy chủ | Trình duyệt |
|---|---|---|
| Sơ đồ ghế | Sau khi giao dịch giữ, trả hoặc đặt hoàn tất, `SeatNotifier` gửi ID suất tới nhóm đang xem suất đó. | Đăng ký lại nhóm khi đổi suất hoặc kết nối lại. Tải sơ đồ và lượt giữ của chính tài khoản qua Fetch. Việc tải lại mỗi 4 giây xử lý cả trường hợp hết hạn. |
| Live Monitor | `StressLabService` đưa tiến độ vào hàng đợi để gửi cho tài khoản Admin đang chạy thử. Giao dịch không phải chờ gửi SignalR. | Lọc theo `runId`. Khi POST hoàn tất, lấy toàn bộ kết quả từ `report.attempts` để bù thông báo bị lỡ. |

Giới hạn 30 POST tạo lượt giữ mỗi phút cho một tài khoản áp dụng trong từng tiến trình web. Hạn mức mỗi tài khoản trên một suất (mặc định 4 ghế, gồm vé đã mua và ghế còn hạn) dùng khóa PostgreSQL giữa các tiến trình. Cấu hình hiện tại chạy một tiến trình web. Nhóm SignalR và giới hạn một lượt Stress Lab cùng lúc có phạm vi trong tiến trình đó. Khi triển khai nhiều tiến trình, cần bổ sung cơ chế phân phối thông báo và điều phối lượt thử giữa các máy. Khóa ghế và ràng buộc phát vé vẫn do PostgreSQL thực thi.

## Thư viện trình duyệt

Ứng dụng phục vụ trực tiếp [SignalR JS 10.0.0](../src/EventSeat.Web/wwwroot/lib/signalr/LICENSE.txt) và [jsQR 1.4.0](../src/EventSeat.Web/wwwroot/lib/jsqr/LICENSE) từ `wwwroot/lib` cùng giấy phép tương ứng. Hai thư viện này không yêu cầu chạy npm khi khởi động. [check-in.js](../src/EventSeat.Web/wwwroot/js/check-in.js) đọc QR trong trình duyệt và gửi mã về MVC để xác thực.

## Chạy bằng .NET CLI

Cần .NET SDK 10 và PostgreSQL 17. Tạo database phát triển `eventseat_dev` với tài khoản có quyền tạo bảng. Chạy trong PowerShell ở thư mục gốc, thay thông tin kết nối mẫu bằng giá trị trên máy.

```powershell
$web = 'src/EventSeat.Web'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet restore EventSeat.slnx
dotnet user-secrets set 'ConnectionStrings:DefaultConnection' 'Host=127.0.0.1;Port=5432;Database=eventseat_dev;Username=YOUR_USER;Password=YOUR_PASSWORD' --project $web
```

Muốn thử Admin và QR, đặt bốn giá trị dưới đây trước khi khởi tạo. Dùng giá trị riêng cho máy theo [hướng dẫn cấu hình](../README.md). .NET CLI đọc User Secrets ở Development. Compose đọc `.env`.

```powershell
dotnet user-secrets set 'Seed:AdminEmail' 'admin@example.test' --project $web
dotnet user-secrets set 'Seed:AdminPassword' 'YOUR_DEMO_PASSWORD' --project $web
dotnet user-secrets set 'TicketQr:KeyId' 'local-v1' --project $web
dotnet user-secrets set 'TicketQr:SigningKey' 'YOUR_BASE64_KEY' --project $web
```

```powershell
dotnet run --project $web --no-launch-profile -- --initialize-database
dotnet run --project $web --no-launch-profile -- --urls http://127.0.0.1:8080
```

Tiến trình đầu áp dụng migration và tạo dữ liệu mẫu rồi thoát. Chế độ này chỉ chạy trong Development hoặc Testing. Tiến trình thứ hai phục vụ web. Nếu cổng 8080 đã được dùng, đổi cổng ở lệnh thứ hai và trong các URL kiểm tra.

## Kiểm tra khi khởi động

- `/health/live` phản ánh tiến trình web đang trả lời.
- `/health/ready` trả 200 khi không còn migration chờ áp dụng, có hai vai trò và truy vấn được bảng sự kiện. Nếu nhận 503, kiểm tra kết nối, log khởi tạo và tình trạng migration.
- Trên Docker, volume `postgres_data` giữ dữ liệu qua lần dừng. Chạy lại khởi tạo sẽ bỏ qua sự kiện mẫu đã có cùng ID. Lịch cũ trong volume có thể khác lịch của bản cài mới. Các suất công khai mới được xếp sau ngày khởi tạo tại Việt Nam 7, 14, 21, 30 và 45 ngày.

## Vòng đời và thống kê

[AdminCatalogService](../src/EventSeat.Web/Modules/Administration/AdminCatalogService.cs) xử lý [chuyển trạng thái](diagrams/event-lifecycle.svg). Hộp thoại hiển thị số liệu lúc tải trang. Khi nhận POST, máy chủ kiểm tra lại dưới khóa để xử lý thay đổi từ phiên khác. [Quy tắc khóa](adr/002-seat-concurrency.md) áp dụng cho cả luồng giữ và xác nhận. Trình duyệt nhận cờ salesPaused trong lần đọc lại sơ đồ.

[AdminOrdersService](../src/EventSeat.Web/Modules/Administration/AdminOrdersService.cs) tổng hợp theo sự kiện và ngày xác nhận, đọc sức chứa từng suất trong cùng giao dịch Repeatable Read. Chỉ tính ghế đang giữ khi thời hạn chưa qua theo đồng hồ PostgreSQL. Dashboard dùng GET và Razor. JavaScript dùng Fetch để thay vùng báo cáo, lưu URL bộ lọc và xử lý nút quay lại của trình duyệt.
