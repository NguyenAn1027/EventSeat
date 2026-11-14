# 🎟️ EventSeat — Event Ticket Booking System

**Đồ án môn học SE347 — Công nghệ web và ứng dụng**

**Trường Đại học Công nghệ Thông tin — ĐHQG TP.HCM**

## 1. Giới thiệu

**EventSeat** là ứng dụng web đặt vé sự kiện trực tuyến, cho phép người dùng tìm kiếm sự kiện, lựa chọn suất diễn, chọn vị trí ghế ngồi và đặt vé một cách thuận tiện.

Điểm nổi bật của hệ thống là **cơ chế giữ ghế tạm thời và chống đặt trùng ghế**, đảm bảo tính nhất quán dữ liệu khi nhiều người dùng đồng thời đặt cùng một vị trí.

## 2. Mục tiêu dự án

- Xây dựng website đặt vé sự kiện với giao diện trực quan, responsive.
- Áp dụng kiến trúc MVC và mô hình Client–Server.
- Triển khai Authentication, Authorization, CRUD và AJAX.
- Xây dựng sơ đồ ghế tương tác.
- Thiết kế cơ chế giữ ghế trong 5 phút.
- Ngăn chặn đặt trùng ghế bằng transaction và các ràng buộc ở cơ sở dữ liệu.
- Cung cấp vé điện tử với mã QR.
- Xây dựng trang quản trị sự kiện và đơn đặt vé.
- Kiểm thử tính đúng đắn khi nhiều người dùng đặt vé đồng thời.
- Triển khai ứng dụng lên môi trường thực tế.

## 3. Chức năng chính

### Khách hàng (User)

- Đăng ký, đăng nhập và quản lý phiên đăng nhập.
- Xem danh sách và chi tiết sự kiện.
- Tìm kiếm, lọc sự kiện bằng AJAX.
- Lựa chọn suất diễn.
- Xem sơ đồ ghế với các trạng thái:
  - Available — Ghế còn trống.
  - Held — Ghế đang được giữ.
  - Booked — Ghế đã được đặt.
- Chọn ghế và giữ ghế trong 5 phút.
- Theo dõi thời gian giữ ghế còn lại.
- Xác nhận đặt vé thông qua thanh toán giả lập.
- Nhận vé điện tử kèm mã QR.
- Xem lịch sử đặt vé.

### Quản trị viên (Admin)

- Quản lý sự kiện (CRUD).
- Quản lý suất diễn và sơ đồ ghế.
- Quản lý giá vé.
- Theo dõi đơn đặt vé.
- Xem thống kê doanh thu giả lập cơ bản.

### Cơ chế chống đặt trùng ghế

Hệ thống phải đảm bảo:

- Một ghế trong một suất diễn không thể được đặt thành công bởi hai người khác nhau.
- Ghế được giữ tạm thời trong 5 phút.
- Khi hết hạn, ghế có thể được người khác lựa chọn.
- Hệ thống kiểm tra quyền sở hữu và thời hạn giữ ghế trước khi xác nhận.
- Transaction và cơ chế đồng bộ ở database bảo vệ dữ liệu khi có nhiều request đồng thời.
- Giao diện cập nhật trạng thái ghế định kỳ bằng polling.

Dự kiến có **Stress Lab** để kiểm thử tình huống nhiều yêu cầu đồng thời tranh chấp một ghế.

## 4. Công nghệ dự kiến

| Thành phần | Công nghệ |
|---|---|
| Backend | ASP.NET Core MVC (C#) |
| Frontend | HTML5, CSS3, JavaScript, Razor |
| UI Framework | Bootstrap 5 |
| Database | PostgreSQL |
| ORM | Entity Framework Core |
| Authentication | ASP.NET Core Identity |
| AJAX | Fetch API |
| Testing | xUnit, Integration Tests |
| Version Control | Git & GitHub |
| Deployment | Docker / Cloud Hosting |

*Tech stack có thể được điều chỉnh sau khi nhóm hoàn tất bước phân tích và thiết kế.*

## 5. Kiến trúc hệ thống

Dự kiến sử dụng kiến trúc **MVC kết hợp Modular Monolith**, tổ chức thành các thành phần:

- **Presentation Layer:** Giao diện và tương tác người dùng.
- **Controller Layer:** Tiếp nhận và xử lý HTTP requests.
- **Business Logic Layer:** Xử lý sự kiện, giữ ghế và đặt vé.
- **Data Access Layer:** Truy cập và thao tác cơ sở dữ liệu.
- **Database:** Lưu trữ thông tin tài khoản, sự kiện, ghế, đơn hàng và vé.

Thiết kế chi tiết sẽ được bổ sung trong thư mục `docs/`.

## 6. Cấu trúc thư mục dự kiến

```text
EventSeat-SE347/
├── src/                  # Source code
├── tests/                # Automated tests
├── docs/                 # Project documentation
├── .gitignore
└── README.md
```

Cấu trúc có thể thay đổi khi khởi tạo dự án.

## 7. Kế hoạch phát triển

| Giai đoạn | Nội dung |
|---|---|
| Phase 0 | Phân tích yêu cầu, lựa chọn công nghệ, thiết kế hệ thống |
| Phase 1 | Khởi tạo dự án, Database, Authentication, Event CRUD |
| Phase 2 | Sơ đồ ghế, giữ ghế 5 phút, chống đặt trùng |
| Phase 3 | Đặt vé, QR Ticket, Admin Dashboard |
| Phase 4 | Testing, Stress Lab, tối ưu, triển khai |
| Phase 5 | Hoàn thiện báo cáo, demo và bảo vệ đồ án |

Cần được xem xét về điều chỉnh thêm nếu cần.

## 8. Phân chia công việc dự kiến

**Member A — Backend & Database**
- Thiết kế cơ sở dữ liệu.
- Authentication và Authorization.
- Xây dựng nghiệp vụ giữ ghế và đặt vé.
- Xử lý concurrency và transaction.
- Ticket QR và kiểm thử backend.

**Member B — Frontend & Administration**
- Thiết kế giao diện website.
- Trang danh sách và chi tiết sự kiện.
- Giao diện chọn ghế, countdown và AJAX.
- Trang quản trị.
- Responsive UI và kiểm thử giao diện.

**Cả hai thành viên** cùng chịu trách nhiệm tích hợp, kiểm thử, code review, triển khai và chuẩn bị báo cáo.

Phân công sẽ được điều chỉnh dựa trên khối lượng công việc thực tế.

## 9. Quy trình GitHub

**Quy tắc làm việc:**

1. `main` là branch chứa phiên bản ổn định.
2. Mỗi tính năng được phát triển trên một feature branch riêng.
3. Tạo Pull Request để review và tích hợp.
4. Không commit thông tin nhạy cảm như password, API key hay database credentials.
5. Commit message cần mô tả rõ thay đổi.

## 10. Trạng thái dự án

**Phase 0** đã có MVC, ASP.NET Core Identity với giao diện mặc định, catalog đọc PostgreSQL, hai migration và seed demo. Các chức năng giữ ghế, đặt vé và QR ở phần trên thuộc mục tiêu MVP. [Trạng thái bàn giao](docs/PROJECT_STATE.md) · [Kết quả kiểm thử](docs/TEST_RESULTS.md).

**Phase 1** bổ sung đăng ký, đăng nhập, đăng xuất tiếng Việt, phân quyền Admin và quản trị sự kiện. Admin có thể tạo bản nháp, thêm suất và ghế, rồi công bố hoặc lưu trữ sự kiện. Danh mục công khai chỉ hiển thị lịch và giá của suất còn mở bán. [Kiểm thử Phase 1](docs/PHASE1_QA.md) · [Tài khoản và phân quyền](docs/PHASE1_AUTH.md).

**Mốc checkout Phase 3** dùng lượt giữ ghế của Phase 2 để xác nhận giả lập, phát một vé mỗi ghế và mở trang chi tiết đơn. Gửi lại yêu cầu xác nhận trả về cùng đơn. [Hợp đồng API](docs/API.md).

**Mốc vé Phase 3** thêm **Vé của tôi**, chi tiết vé và mã QR có chữ ký. Vé đã phát hành vẫn mở được sau khi sự kiện archive. [Định danh QR](docs/adr/003-ticketing-qr.md).

## 11. Chạy ứng dụng

Dùng .NET SDK 10 và PostgreSQL 17 cho CLI, hoặc Docker Engine/Desktop với Compose. HTTP smoke và Stress Lab dùng Python 3.10 trở lên và thư viện chuẩn. Chạy các lệnh tại thư mục chứa `EventSeat.slnx`.

### Docker Compose

1. Sao chép `.env.example` thành `.env` và đặt `POSTGRES_PASSWORD`. Để tạo admin demo, điền cả `SEED_ADMIN_EMAIL` và `SEED_ADMIN_PASSWORD` với mật khẩu ít nhất 10 ký tự, gồm chữ hoa, chữ thường, số và ký tự đặc biệt.
2. Khởi động môi trường Development.

   ```sh
   docker compose config --quiet
   docker compose up --build --detach
   docker compose ps --all
   ```

3. Khi `init` thoát với mã 0, mở `http://127.0.0.1:8080/health/ready` để kiểm tra trạng thái `ready`, rồi mở `http://127.0.0.1:8080`. Nếu init lỗi, xem `docker compose logs db init`.

Compose đợi PostgreSQL sẵn sàng, chạy migration và seed qua `init`, rồi mở web ở cổng loopback 8080. `docker compose down` dừng môi trường và giữ dữ liệu trong volume `postgres_data`. Đặt giá trị `.env` trong dấu nháy đơn nếu cần giữ nguyên dấu `$` trong mật khẩu.

### .NET CLI với PostgreSQL local

Tạo database `eventseat_dev` trên PostgreSQL 17, với user có quyền tạo schema. Thay các giá trị mẫu bằng thông tin kết nối local.

```sh
dotnet restore EventSeat.slnx
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=127.0.0.1;Port=5432;Database=eventseat_dev;Username=YOUR_LOCAL_USER;Password=YOUR_LOCAL_PASSWORD" --project src/EventSeat.Web
```

Để tạo admin demo, cấu hình cả `Seed:AdminEmail` và `Seed:AdminPassword` bằng `dotnet user-secrets set` cho cùng project.

PowerShell trên Windows

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project src/EventSeat.Web --no-launch-profile -- --initialize-database
dotnet run --project src/EventSeat.Web --no-launch-profile -- --urls http://127.0.0.1:5080
```

Bash

```bash
export ASPNETCORE_ENVIRONMENT=Development
dotnet run --project src/EventSeat.Web --no-launch-profile -- --initialize-database
dotnet run --project src/EventSeat.Web --no-launch-profile -- --urls http://127.0.0.1:5080
```

Lệnh `--initialize-database` chạy migration và seed trong Development hoặc Testing. Khi nâng cấp database Phase 0 ban đầu, chạy lại lệnh trên database hiện có để `EnforceInventoryVenue` điền `VenueId` và áp dụng hai khóa ngoại ghép. Migration `ProvisionAccountRoles` tạo các role `User`, `Admin` và gán `User` cho tài khoản chưa có role. Tài khoản đã đăng nhập có thể đăng nhập lại để nhận role mới. Nếu migration báo dữ liệu cũ lệch địa điểm, kiểm tra dữ liệu đã rollback và sửa dữ liệu trước khi thử lại. [Rà soát Phase 0](docs/PHASE0_REVIEW.md).

### Cấu hình mã QR vé

Giữ cùng mã khóa và khóa bí mật qua các lần restart. Tạo khóa một lần cho môi trường đang chạy. Với .NET CLI ở Development, lưu trong User Secrets.

```powershell
$ticketSigningKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
dotnet user-secrets set "TicketQr:KeyId" "local-v1" --project src/EventSeat.Web
dotnet user-secrets set "TicketQr:SigningKey" "$ticketSigningKey" --project src/EventSeat.Web
Remove-Variable ticketSigningKey
```

Với Compose, đặt `TICKET_QR_KEY_ID` và `TICKET_QR_SIGNING_KEY` trong `.env` local. Với cấu hình qua biến môi trường của app, dùng `TicketQr__KeyId` và `TicketQr__SigningKey`. Khi chưa cấu hình khóa hợp lệ, trang chi tiết vé hiển thị thông tin vé và nút tải lại mã QR.

### Demo quản trị Phase 1

1. Đăng nhập bằng admin demo và tạo sự kiện **Nháp** trong **Quản trị sự kiện**.
2. Thêm suất diễn với thời gian Việt Nam, địa điểm và sơ đồ ghế JSON. Ví dụ `[{"label":"A1","row":1,"column":1,"price":175000}]`. Mã và tọa độ ghế phải khớp sơ đồ gốc nếu chọn địa điểm có sẵn.
3. Chọn **Công bố**. Mỗi suất cần 1–300 ghế hợp lệ và giờ đóng bán còn ở tương lai. Khi đã công bố, admin vẫn sửa được thông tin sự kiện. Lịch, địa điểm, ghế và giá đã khóa.
4. Đăng xuất, tìm sự kiện theo tên hoặc thể loại rồi mở chi tiết. Bản nháp và sự kiện đã lưu trữ được ẩn khỏi danh mục.

### HTTP smoke

Chạy khi app đã báo `ready` trên database demo. Mỗi lần chạy tạo một user demo và in kết quả JSON. Dùng cổng 8080 với Compose hoặc 5080 với CLI.

```sh
python tests/smoke_http.py http://127.0.0.1:8080
```

Smoke kiểm tra health, trang chủ và CSS, catalog và tìm kiếm, detail của sự kiện Published, Draft trả 404, đăng ký/đăng xuất/đăng nhập qua cookie và logout thiếu antiforgery trả 400. [Kịch bản demo trên trình duyệt](docs/DEMO_SCRIPT.md).

Để kiểm tra quản trị sự kiện, giữ ghế, checkout, đọc vé và dashboard, đặt `EVENTSEAT_SMOKE_ADMIN_EMAIL` và `EVENTSEAT_SMOKE_ADMIN_PASSWORD` bằng thông tin admin demo trong môi trường local rồi chạy lệnh sau. Dùng `--require-qr` khi đã cấu hình khóa và muốn kiểm tra ảnh QR.

```sh
python tests/smoke_phase1_http.py http://127.0.0.1:8080
```

### Release và xUnit

Mở terminal riêng và dùng PostgreSQL kiểm thử có quyền `CREATEDB`. Ứng dụng đọc `ConnectionStrings__DefaultConnection` lúc khởi động. Fixture đọc `EVENTSEAT_TEST_ADMIN_CONNECTION` để tạo database `eventseat_test_<random>`, áp dụng migration, seed và dọn database đó khi hoàn tất.

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=127.0.0.1;Port=5432;Database=postgres;Username=YOUR_TEST_USER;Password=YOUR_TEST_PASSWORD"
$env:EVENTSEAT_TEST_ADMIN_CONNECTION = $env:ConnectionStrings__DefaultConnection
dotnet restore EventSeat.slnx
dotnet build EventSeat.slnx --no-restore -c Release
dotnet test tests/EventSeat.Tests --no-build -c Release --logger trx --results-directory TestResults
```

Trong Bash, đặt hai biến với `export ConnectionStrings__DefaultConnection='...'` và `export EVENTSEAT_TEST_ADMIN_CONNECTION="$ConnectionStrings__DefaultConnection"`, rồi chạy cùng các lệnh `dotnet`. Giữ thông tin kết nối dev/test trong môi trường local hoặc user secrets.

Workflow EventSeat CI chạy khi push lên `main` hoặc nhánh bàn giao Phase 0, và khi có pull request vào `main`. Job xUnit dùng PostgreSQL 17 với locale `C` và xuất TRX. Job Docker chạy hai bộ HTTP smoke và xuất JSON. Mỗi job sinh mật khẩu PostgreSQL lúc chạy. [Workflow](.github/workflows/ci.yml) · [Các lần chạy](https://github.com/NguyenAn1027/EventSeat/actions/workflows/ci.yml).

### Kiểm chứng Phase 4

Dùng cluster PostgreSQL test riêng ở loopback với locale `C` và UTF-8. Fixture xUnit dùng role có quyền `CREATEDB`. Dành database riêng cho hai bộ HTTP smoke, Stress Lab và trình duyệt. Cấp mật khẩu và khóa QR qua cấu hình tiến trình hoặc kho bí mật ngoài clone. Giữ khóa QR và `KeyId` khi khởi động lại. [Chạy Stress Lab](docs/TEST_PLAN.md#stress-lab) · [Kịch bản Chrome](docs/DEMO_SCRIPT.md) · [Kết quả Phase 4](docs/TEST_RESULTS.md#kết-quả-phase-4).

Để đối chiếu persistence trên bản Release local hoặc Compose, chạy smoke mở rộng với `--require-qr --record-persistence` và lưu JSON. Sau khi tạo lại web và PostgreSQL với cùng volume và khóa QR, chạy `--verify-persistence` với tệp JSON đó trên cùng origin. JSON chỉ lưu ID đơn/vé thử và SHA-256 của ảnh QR. CI còn đối chiếu ID tài khoản, đơn và vé bằng SQL qua `docker compose down` rồi `up`.

### Smoke trên staging HTTPS

Chọn một origin HTTPS đã được duyệt với DB PostgreSQL 17 riêng, persistent storage và dữ liệu tổng hợp. Ghi digest image Release đã thử, tạo snapshot DB, cấp thông tin kết nối qua secret store và tách quyền migration khỏi tiến trình web. Từ đúng nguồn ứng viên, tạo và rà soát script trước khi áp dụng trên DB staging bằng role migration.

```powershell
dotnet tool restore --tool-manifest dotnet-tools.json
dotnet ef migrations script --idempotent --project src/EventSeat.Web --startup-project src/EventSeat.Web --output $eventSeatMigrationSql
psql -X -w -v ON_ERROR_STOP=1 -f $eventSeatMigrationSql
```

Khởi tạo catalog và Admin demo trên DB staging tổng hợp bằng lần chạy rõ ràng `--initialize-database` với môi trường `Testing`. Cấp cấu hình seed riêng cho tiến trình init. Chạy web `Production` trên mạng riêng của ingress và cấu hình signing key ổn định. Nếu ingress kết thúc TLS, đặt `ReverseProxy__KnownAddress` bằng IP của proxy trực tiếp và để ingress ghi lại `X-Forwarded-Proto` theo scheme đã nhận. Kiểm tra chứng chỉ, chuyển hướng HTTP sang HTTPS, HSTS, cookie `Secure`/`HttpOnly` và `/health/ready` từ ngoài ingress trước khi chạy smoke giao dịch.

```powershell
$env:EVENTSEAT_SMOKE_STAGING_ORIGIN = $eventSeatApprovedHttpsOrigin
python tests/smoke_http.py $eventSeatApprovedHttpsOrigin --staging
python tests/smoke_phase1_http.py $eventSeatApprovedHttpsOrigin --staging --require-qr --record-persistence
```

Cấp `EVENTSEAT_SMOKE_ADMIN_EMAIL` và `EVENTSEAT_SMOKE_ADMIN_PASSWORD` trong môi trường của smoke. Lưu kết quả theo SHA/digest và URL. Chạy lại kiểm tra persistence sau khi tạo lại web. Nếu rollout lỗi, quay về image trước với schema tương thích hoặc phục hồi snapshot staging, rồi xác minh lại readiness và smoke.

---

**SE347 — Web Development and Application**

*EventSeat | Academic Project*
