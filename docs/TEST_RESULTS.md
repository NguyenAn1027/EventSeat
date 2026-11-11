# Kết quả kiểm thử Phase 0 đợt 3

Kiểm thử local ngày 11/11/2026 trên Windows với .NET SDK 10.0.403, PostgreSQL 17.11 và app Release chạy bằng Kestrel. Checkout bắt đầu từ mốc đợt 2 [`e35733c`](https://github.com/NguyenAn1027/EventSeat/commit/e35733cc1d9224ca5ff3afa816aa683a5c9aa6ab).

| Kiểm tra | Kết quả local |
|---|---|
| Restore và build Release | Thành công, 0 cảnh báo, 0 lỗi |
| Publish Release | Thành công |
| xUnit trên PostgreSQL | 23/23 đạt, 0 lỗi, 0 bỏ qua. Có ca nâng cấp migration, rollback, ràng buộc cùng địa điểm và seed chạy lại |
| Khởi tạo database demo mới | Migration và seed chạy thành công hai lần |
| HTTP smoke qua Kestrel | 5/5 nhóm kiểm tra đạt. Health, CSS và catalog, detail Published và Draft 404, đăng ký/đăng xuất/đăng nhập, logout thiếu antiforgery 400 |

Bản JSON lấy số đếm xUnit từ TRX và kết quả HTTP từ chính script smoke. [Bằng chứng local](evidence/phase0-batch3-local.json).

## Docker Compose và GitHub Actions

Máy Windows dùng để kiểm thử local thiếu Docker CLI/engine. Hai tệp YAML đã được phân tích cú pháp local và đối chiếu các biến PostgreSQL, điều kiện khởi động cùng volume.

Trên GitHub Actions, job **Release build and PostgreSQL tests** lưu TRX trong artifact `xunit-results`. Job **Docker Compose and HTTP smoke** kiểm tra cấu hình, build image, khởi động PostgreSQL, chạy init và kiểm tra web bằng cùng script smoke. Job tạo lại containers rồi đối chiếu ID tài khoản smoke trong PostgreSQL để kiểm tra volume. Artifact `docker-results` chứa JSON smoke và kết quả kiểm tra volume, cùng log Compose khi thất bại. Xem đúng SHA của commit bàn giao trên tab Actions hoặc Checks của draft PR. [Phase 0 CI](https://github.com/NguyenAn1027/EventSeat/actions/workflows/ci.yml).

## Tái chạy

Làm theo [README](../README.md#11-chạy-phase-0) với database riêng cho demo và PostgreSQL kiểm thử có quyền `CREATEDB`. Dùng [kịch bản demo](DEMO_SCRIPT.md) để kiểm tra giao diện desktop/mobile và JavaScript Fetch. Các kịch bản booking và Stress Lab nằm trong [test plan](TEST_PLAN.md) cho các phase sau.
