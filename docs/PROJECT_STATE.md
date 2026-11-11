# Trạng thái bàn giao EventSeat

Cập nhật 11/11/2026. [Bản mô tả đồ án của nhóm](Mo_ta_do_an_SE347_EventSeat.docx), [PRD](PRD.md) và [ma trận yêu cầu](REQUIREMENTS.md).

## Nền tảng trong gói Phase 0

- MVC/Razor với Home, danh sách và chi tiết sự kiện đã Published, tìm kiếm bằng Fetch và catalog đọc PostgreSQL.
- ASP.NET Core Identity với UI mặc định, migrations `InitialCatalogAndIdentity` và `EnforceInventoryVenue`, seed dữ liệu demo. Migration thứ hai bổ sung ràng buộc cùng địa điểm cho inventory và nâng cấp dữ liệu hiện có.
- Bộ test xUnit, HTTP smoke, Dockerfile/Compose và workflow GitHub Actions có hướng dẫn tái chạy trong [README](../README.md).

| Môi trường | Kết quả |
|---|---|
| Rà soát ZIP ngày 11/11/2026 | Build Debug thành công với 0 warning và 0 error. 23/23 test xUnit đạt trên PostgreSQL 17. HTTP smoke đạt và publish Release thành công |
| Mốc đợt 2 | Build Release với 0 cảnh báo, 0 lỗi và 23/23 xUnit trên PostgreSQL 17.11. [Commit e35733c](https://github.com/NguyenAn1027/EventSeat/commit/e35733cc1d9224ca5ff3afa816aa683a5c9aa6ab) |
| Đợt 3 | [Bằng chứng local và cách xem kết quả Docker/CI](TEST_RESULTS.md) |
| Kiểm chứng tiếp theo | Browser desktop/mobile và triển khai trên môi trường đích |

Bộ test đã chạy bao phủ foundation, catalog, cấu hình, bảo mật cơ bản, thời gian và nâng cấp migration. Kiểm thử đồng thời cho booking thuộc giai đoạn sau.

## Các đợt bàn giao GitHub

Các đợt nối tiếp trên `feat/phase0-foundation`, bắt đầu từ main. [Commit gốc `6cb4df5`](https://github.com/NguyenAn1027/EventSeat/commit/6cb4df5c83719770010529fb103f63b6a60ee042).

| Đợt | Nội dung |
|---|---|
| 1 | README, phạm vi, yêu cầu, kiến trúc, kế hoạch và sổ đóng góp |
| 2 | Nền tảng MVC, Identity, catalog, hai migrations và seed. Đưa project xUnit cùng solution vì `EventSeat.slnx` tham chiếu project này |
| 3 | Smoke test HTTP, Docker/CI, hướng dẫn chạy, báo cáo rà soát và bằng chứng kiểm thử. Đưa bộ hướng dẫn demo/vấn đáp cùng tài liệu chạy |

Review đợt 3 theo draft PR Phase 0 dành cho thành viên B. Ghi nhận review thực tế trong [sổ đóng góp](TEAM_CONTRIBUTIONS.md).

## Bàn giao Phase 1

Phase 1 có form tài khoản tiếng Việt, phân quyền User/Admin và luồng quản trị từ bản nháp đến công bố và lưu trữ. Catalog công khai lọc lịch và giá theo giờ đóng bán. Tìm kiếm tiếng Việt không phân biệt hoa thường trên PostgreSQL 17 dùng locale `C`.

Bản Phase 1 đạt 42/42 xUnit và 11/11 nhóm HTTP smoke trong lần chạy local với PostgreSQL và Kestrel. Workflow CI chạy thêm smoke quản trị qua Docker Compose. [Kết quả và cách kiểm tra lại](PHASE1_QA.md).

## Phạm vi tiếp theo

- Phase 2 dự kiến bổ sung schema booking, khóa inventory, giữ ghế tối đa 5 phút, sơ đồ ghế và polling 4 giây.
- Phase 3 dự kiến xác nhận đặt vé giả lập, idempotency, QR và lịch sử vé. Stress Lab và kiểm chứng triển khai nằm trong kế hoạch các phase sau.
- Nền tảng và thiết kế booking. [ADR-001](adr/001-stack-and-architecture.md) và [ADR-002](adr/002-seat-concurrency.md).
