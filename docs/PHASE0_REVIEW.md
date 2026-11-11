# Rà soát Phase 0 — 11/11/2026

Kết luận: nền tảng MVC/catalog/Identity có thể tiếp tục sang Phase 1 sau kiểm tra môi trường của nhóm. Đã sửa các lỗi dữ liệu và cấu hình dưới đây; đây chưa phải hệ thống đặt vé hoàn chỉnh.

| Phát hiện | Thay đổi | Cách kiểm chứng |
|---|---|---|
| Inventory có thể trỏ ghế khác venue với showtime | VenueId chung + hai composite FK trong migration mới | Chặn cả hai phía FK; upgrade bảo toàn 96 rows; invalid legacy rollback |
| Readiness báo sẵn sàng dù chưa áp dụng migration mới | Kiểm tra pending migrations trước query catalog | Schema cũ 503, mới 200 |
| Format giờ âm thầm coi Local/Unspecified là UTC | Chỉ nhận UTC; format theo invariant culture | UTC rollover + reject 2 loại ambiguous timestamps |
| Compose nối password trực tiếp vào connection string | Truyền fields riêng; NpgsqlConnectionStringBuilder | Password chứa `;`, quote không đổi Host hoặc mất dữ liệu |
| Chỉ cấu hình một trường admin seed bị bỏ qua im lặng | Yêu cầu cặp email/password đầy đủ | Hai ca thiếu trường trả lỗi rõ ràng |
| Test context khác Identity model thực tế | Dùng application service provider và PG17 options; kiểm tra snapshot | Model không pending; migration tests đạt |
| Trang lỗi/privacy còn nội dung template | Nội dung tiếng Việt phù hợp bản demo | Rà soát source; chưa browser QA |
| Thiết kế booking thiếu khóa publication status | Event → Showtime → Hold → inventory; DB ORDER BY UUID; quy tắc archive | Rà soát ADR-002; chưa test concurrency vì chưa có booking |

## Tính tương thích dữ liệu

Initial migration được giữ nguyên. Migration mới backfill từ Showtime, sau đó áp dụng FK trong transaction. Không xóa/reseed dữ liệu cũ để làm upgrade qua. Nếu có dữ liệu sai venue, xử lý nghiệp vụ trước khi chạy lại. VenueId là một phần alternate key; trong Admin coi venue của ghế/suất đã tạo là bất biến, tạo lại Draft khi chọn nhầm venue.

Các trường Database:* phục vụ Compose; connection string cấu hình thủ công vẫn được ưu tiên. Seed không tự thay lịch demo đã tồn tại và không chạy tự động khi web boot.

## Kết quả và giới hạn

Kết quả Release, xUnit và HTTP smoke của đợt 3 nằm trong [báo cáo kiểm thử](TEST_RESULTS.md). Báo cáo cũng dẫn đến kết quả Docker Compose và CI theo từng lần chạy. Browser/mobile và Stress Lab là các bước kiểm chứng riêng.

## Bước tiếp theo

1. Cả hai thành viên chạy README trên máy mình; kiểm tra giao diện desktop/mobile, search Fetch, Docker Compose và persistence sau restart.
2. Thành viên B xem draft PR Phase 0 và kết quả workflow cho commit bàn giao.
3. Phase 1: Identity UI tiếng Việt, role policies, Admin CRUD và publish validation; chặn chỉnh cấu trúc sau Published; test anonymous/User/Admin, CSRF và ownership.
4. Phase 2: booking migrations + service theo ADR-002, test interleaving/expiry/idempotency và 50 request trước khi tuyên bố chống đặt trùng.

Không cần làm lại từ template hoặc thay stack. Ưu tiên hoàn thiện một luồng Admin → Published → Hold → Confirm → Ticket có test và bằng chứng, trước khi mở rộng tính năng.
