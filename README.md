# 🎟️ EventSeat — Event Ticket Booking System

**Đồ án môn học SE347 — Công nghệ web và ứng dụng**

**Trường Đại học Công nghệ Thông tin — ĐHQG TP.HCM**

EventSeat là đồ án của nhóm hai sinh viên. Mục tiêu MVP là cho khách tìm sự kiện, chọn suất diễn, giữ ghế và nhận vé điện tử sau khi xác nhận thanh toán giả lập. Cơ chế chống đặt trùng là yêu cầu của MVP.

## Trạng thái Phase 0

| Phạm vi | Trạng thái |
|---|---|
| Đợt 1 trên GitHub | Tài liệu phạm vi, yêu cầu, thiết kế và kế hoạch bàn giao |
| Nền tảng trong ZIP rà soát | ASP.NET Core MVC/Razor, giao diện ASP.NET Core Identity mặc định, catalog đọc PostgreSQL với tìm kiếm Fetch, hai EF Core migrations và seed. Mã nguồn được bàn giao ở đợt 2 |
| Kiểm chứng gói ZIP ngày 11/11/2026 | 23/23 test xUnit đạt trên PostgreSQL 17 và publish Release thành công trong môi trường rà soát. Kết quả GitHub Actions được theo dõi riêng |
| Phase 1 trở đi | Hoàn thiện phân quyền và Admin CRUD, sau đó làm sơ đồ ghế, giữ ghế, xác nhận đặt vé, QR và Stress Lab |

Đích MVP gồm giữ ghế tối đa 5 phút, polling mỗi 4 giây, xác nhận giả lập, vé QR và lịch sử vé. [ADR-002](docs/adr/002-seat-concurrency.md) mô tả giao thức khóa dự kiến. Stress Lab sẽ kiểm tra 50 yêu cầu tranh cùng một ghế khi luồng giữ ghế đã có mã nguồn.

## Tài liệu

- Phạm vi và yêu cầu. [Mô tả đồ án của nhóm](docs/Mo_ta_do_an_SE347_EventSeat.docx), [đối chiếu nguồn](docs/SOURCE_REVIEW.md), [ma trận yêu cầu](docs/REQUIREMENTS.md) và [PRD](docs/PRD.md).
- Thiết kế. [Giao diện](docs/UI_UX.md), [kiến trúc](docs/ARCHITECTURE.md), [mô hình dữ liệu](docs/ERD.md), [API](docs/API.md) và [quyết định về stack](docs/adr/001-stack-and-architecture.md).
- Theo dõi dự án. [Kế hoạch phát triển](docs/PROJECT_PLAN.md), [phân công và bằng chứng đóng góp](docs/TEAM_CONTRIBUTIONS.md) và [trạng thái bàn giao](docs/PROJECT_STATE.md).

## Bàn giao và review

Đợt 2 đưa nền tảng chạy được lên nhánh `feat/phase0-foundation`. Đợt 3 bổ sung Docker, CI, hướng dẫn chạy và bằng chứng kiểm thử. Khi đủ ba đợt, nhóm dùng một PR từ nhánh này về `main` để review chéo. Giữ `main` làm nhánh ổn định và lưu cấu hình nhạy cảm ngoài Git.
