# 🎟️ EventSeat — Event Ticket Booking System

**Đồ án môn học SE347 — Công nghệ Web và Ứng dụng**

**Trường Đại học Công nghệ Thông tin — ĐHQG TP.HCM**

## 1. Giới thiệu

**EventSeat** là ứng dụng web đặt vé sự kiện trực tuyến, cho phép người dùng tìm kiếm sự kiện, lựa chọn suất diễn, chọn vị trí ghế ngồi và đặt vé một cách thuận tiện.

Điểm nổi bật của hệ thống là **cơ chế giữ ghế tạm thời và chống đặt trùng ghế**, đảm bảo tính nhất quán dữ liệu khi nhiều người dùng đồng thời đặt cùng một vị trí.

Dự án được phát triển bởi nhóm 2 sinh viên trong khuôn khổ môn học SE347 — Công nghệ Web và Ứng dụng.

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

Dự kiến có **Stress Lab** để kiểm thử tình huống 50 yêu cầu đồng thời tranh chấp một ghế.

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

Nhóm sử dụng GitHub để quản lý source code và tiến độ phát triển.

**Quy tắc làm việc:**

1. `main` là branch chứa phiên bản ổn định.
2. Mỗi tính năng được phát triển trên một feature branch riêng.
3. Tạo Pull Request để review và tích hợp.
4. Không commit thông tin nhạy cảm như password, API key hay database credentials.
5. Commit message cần mô tả rõ thay đổi.

Ví dụ:

```bash
git checkout -b feature/seat-booking
git add .
git commit -m "feat: implement seat hold mechanism"
git push origin feature/seat-booking
```

## 10. Trạng thái dự án

**Current Status: Planning / Initial Setup**

Dự án đang trong giai đoạn phân tích yêu cầu và thiết lập môi trường phát triển.

Các chức năng được liệt kê trong README là **mục tiêu triển khai**, chưa phải những chức năng đã hoàn thành.

Hướng dẫn cài đặt, chạy ứng dụng và đường dẫn demo sẽ được cập nhật sau khi có phiên bản chạy được.

---

**SE347 — Web Development and Application**

*EventSeat | Academic Project | 2-Member Team*