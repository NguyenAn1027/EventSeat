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

## Kết quả Phase 4

Đợt local ngày 13/11/2026 dùng bản sao có thay đổi Phase 4 từ `ad40046a745a495ff0d1e4ec86c9a86e72bf23d3`. Máy Windows 11 chạy SDK .NET 10.0.403, runtime 10.0.14 và PostgreSQL 17.11 locale `C`, UTF-8. TRX, JSON và ảnh được bàn giao ngoài clone.

| Kiểm tra | Kết quả | Bằng chứng |
|---|---|---|
| Release | Restore từ cache NuGet, build 0 cảnh báo và 0 lỗi, publish thành công | `restore.log`, `build.log`, `publish.log` |
| xUnit / PostgreSQL | **84/84 đạt**, 0 lỗi, 0 bỏ qua. Có thêm ca hai User reclaim cùng hold hết hạn và tìm kiếm/hiển thị dấu nháy, dấu góc | `phase4-xunit.trx` |
| HTTP Kestrel | **16/16 nhóm đạt**, gồm QR. Đơn, vé và SHA-256 PNG khớp sau khi khởi động lại web | `phase4-http-foundation.json`, `phase4-http-booking.json`, `phase4-http-persistence.json` |
| Stress Lab Kestrel | 50 User, 1 HTTP 201, 49 HTTP 409 `SEAT_UNAVAILABLE`, 0 HTTP 5xx, 0 lỗi vận chuyển. Pool 60, PostgreSQL tối đa 100 kết nối. Đợt gửi mất 4.002,60 ms. p50 3.233,51 ms, p95 3.915,43 ms, max 3.992,67 ms. SQL trước và sau confirm đều khớp, replay trả cùng đơn và ba truy vấn invariant trả 0 dòng | `phase4-stress.json` |
| Chrome headless | Chrome 156.0.8078.82 đạt ở **1280 px và 375 px**. Kiểm tra khôi phục hold, tranh ghế, expiry, retry khi có mạng lại, quyền đọc đơn/vé và QR trùng sau restart. SQL sau archive khớp **2 đơn, 3 vé, 600.000 ₫** ở cả hai viewport | `phase4-chrome.json` và ảnh vùng giữ ghế, dashboard |
| Migration và health | 5 migration, hai lượt seed còn đúng 3 sự kiện và 96 ghế theo suất. Liveness 200 suốt ca kiểm thử. Readiness 503 trước migration và khi DB dừng, 200 sau migration và sau khôi phục DB | `phase4-health-migrations.json` |
| Diễn tập HTTPS loopback | Kestrel `Production` sau proxy tin cậy, xác minh chứng chỉ thử, HTTP 308, HSTS và cookie Secure/HttpOnly. Script EF idempotent áp dụng hai lần trên DB mới. Trước seed có 2 role và 0 sự kiện. Cả 16 nhóm smoke và persistence sau restart đều đạt | `phase4-https-local.json`, `phase4-migrations.sql` |

**Còn chờ kiểm chứng trên hạ tầng.** YAML workflow và Compose đã được parse, 12 khối lệnh workflow đã qua `bash -n`. Chạy Compose và GitHub Actions cần Docker Engine/Compose hoặc runner trên đúng SHA. Smoke staging qua URL thật cần origin HTTPS, quyền truy cập, PostgreSQL persistent và secret store được duyệt.
