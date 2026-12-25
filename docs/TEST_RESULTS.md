# Kết quả kiểm thử ngày 25/12/2026

Mốc mã nguồn [4cdefec](https://github.com/NguyenAn1027/EventSeat/commit/4cdefece7812ec37defb583f0a7bd7890d9bcef8) sau khi hợp nhất [PR #12](https://github.com/NguyenAn1027/EventSeat/pull/12). Các số liệu dưới đây gắn với phiên bản đó.

## Chạy trên máy phát triển

Build Release với .NET SDK 10.0.403 hoàn tất với **0 lỗi và 0 cảnh báo**. Lần chạy xác minh trên PostgreSQL đạt **84/84 test xUnit** trong 59 giây, không có test thất bại hoặc bị bỏ qua.

| Nhóm test trong [EventSeat.Tests](../tests/EventSeat.Tests) | Đạt |
|---|---:|
| AccountMigrationTests | 2 |
| CatalogIntegrationTests | 14 |
| ConfigurationTests | 3 |
| HoldIntegrationTests, gồm xác nhận, vé và quản trị đơn | 31 |
| MigrationIntegrationTests | 3 |
| Phase1IntegrationTests | 22 |
| SeatMapIntegrationTests | 5 |
| TimeTests | 4 |
| **Tổng** | **84** |

## GitHub Actions

[Cả hai job trong lần chạy 51723942354](https://github.com/NguyenAn1027/EventSeat/actions/runs/51723942354) đã thành công.

| Job | Phạm vi |
|---|---|
| Release build and PostgreSQL tests | Restore, biên dịch Release, chạy xUnit với PostgreSQL. |
| Docker Compose and HTTP smoke | Khởi tạo dịch vụ, kiểm tra HTTP và QR, tái khởi động với cùng volume rồi đối chiếu dữ liệu. |

## Kiểm tra giao diện và giới hạn kết quả

Trên Chrome ở máy phát triển, trang chủ và danh mục hiển thị dữ liệu mẫu. Trang chi tiết “Đêm nhạc dưới ánh đèn” tải được sơ đồ 60 ghế. Xem [ảnh giao diện](UI_UX.md). Khi chưa đăng nhập, truy cập Check-in hoặc Stress Lab chuyển đến trang đăng nhập.

Các kiểm tra trên chưa xác nhận toàn bộ luồng tương tác của PR #12. Cần kiểm tra riêng thao tác hủy giữ, đổi mật khẩu, xuất CSV, sao chép mã, check-in lặp và Stress Lab trên trang Admin. Chưa xác minh triển khai HTTPS công khai trên phiên bản này.

[Lần kiểm thử trước PR #12](https://github.com/NguyenAn1027/EventSeat/blob/189f48878f5283b8875faab5d8b823459a85ba46/docs/TEST_RESULTS.md) có số liệu tranh chấp 50 phiên và kiểm tra trình duyệt trên bộ dữ liệu cũ. Để đo lại trên phiên bản hiện tại, dùng [kế hoạch kiểm thử](TEST_PLAN.md).
