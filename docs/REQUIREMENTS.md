# Requirements Traceability Matrix

P0 là yêu cầu của MVP, P1 là phần hoàn thiện sau lõi. Bảng mô tả yêu cầu đích và cách kiểm chứng. Gói Phase 0 đã có nền tảng cho F01–F03, N07 và N09. [Định nghĩa nguồn S1–S5](SOURCE_REVIEW.md) và [trạng thái bàn giao](PROJECT_STATE.md).

| ID | Yêu cầu | Nguồn / loại | Ưu tiên | Triển khai / chủ trì | Kiểm chứng |
|---|---|---|---|---|---|
| C01 | Hiểu quy trình, client/server | S1 tr.2,6 G3.1; chính thức | P0 | MVC, Fetch, service; A+B | Trình bày request thật + code |
| C02 | Vận dụng giải pháp vào đồ án | S1 tr.2,6 G3.2; chính thức | P0 | Booking thực; A | TC01–TC12; giải thích invariant |
| C03 | Thiết kế và triển khai web | S1 tr.2,6 G4.1; chính thức | P0 | Razor, DB, deployment; B+A | Setup máy mới, smoke URL |
| C04 | Phân công/cộng tác 2–5 SV | S1 tr.2,6 G5.1; chính thức | P0 | Issue, PR, review; A+B | TEAM_CONTRIBUTIONS + history |
| C05 | HTML/CSS/client script/server script/giao tiếp | S1 tr.3–4; nội dung môn | P0 | HTML5, CSS, JS, MVC, AJAX; B | DevTools + TC14, E2E |
| C06 | Vấn đáp đồ án 50% | S1 tr.5–6; chính thức | P0 | DEMO_SCRIPT, VIVA_QA | Mỗi người giải thích toàn hệ thống |
| S01 | Seminar nhóm 5–8, không trùng chủ đề | S2 tr.1; chính thức seminar | Riêng | Đăng ký nhóm seminar | Xác minh lớp; không áp vào MVP |
| S02 | Seminar slide/demo/thuyết trình/vấn đáp | S2 tr.1 bảng ảnh; chính thức seminar | Riêng | Theo trọng số SOURCE_REVIEW | Không dùng làm rubric cuối kỳ |
| F01 | Home, list, search/filter AJAX | S3 tr.2; S5 §3; nhóm | P0 | US01, Catalog; B | Search có kết quả/empty/error, Draft ẩn |
| F02 | Detail, suất, giá | S3 tr.2; S5 §3; nhóm | P0 | US02, Catalog; B | URL invalid 404, giá từ DB |
| F03 | Authentication/authorization | S3 tr.2,5; S5 §3; nhóm | P0 | US03, Identity; A | TC13, role không từ client |
| F04 | Seat map, multi-seat | S3 tr.2; S5 §3; nhóm | P0 | US04, inventory; B+A | Keyboard/mobile, 1–8 ghế cùng suất |
| F05 | Hold 5 phút, polling 3–5s | S3 tr.2; S5 §3; nhóm | P0 | US05–06, 4s; A+B | TC01–TC06, DB clock |
| F06 | Checkout giả lập, idempotency | S5 §3,5; nhóm | P0 | US07; A | TC07–TC10 |
| F07 | QR và lịch sử vé | S3 tr.2; S5 §3,9; nhóm | P0 | US08; B, A review | Token không đoán; IDOR test |
| F08 | Admin CRUD, showtime/JSON/pricing | S3 tr.2; S5 §3; nhóm | P0 | US09; B | Validation, RESTRICT, Draft-only structure |
| F09 | Đơn và dashboard cơ bản | S3 tr.2; S5 §3; nhóm | P0 | US10; B | Đối chiếu tổng với SQL |
| N01 | Không trùng vé theo ghế/suất | S5 §5; invariant nhóm | P0 | ADR-002, unique Ticket inventory FK; A | TC01, TC07, TC11 + SQL |
| N02 | Không trùng hold hợp lệ | S5 §5; invariant nhóm | P0 | Một inventory pointer, lock; A | TC01–TC03 |
| N03 | Client không quyết định ghế/thời gian/giá | S5 §5,9; nhóm | P0 | DB clock, server snapshot; A | TC04–TC06, sửa payload |
| N04 | Ownership, expiry, state khi confirm | S5 §5; nhóm | P0 | US07; A | TC03–TC07 |
| N05 | Atomic multi-seat và rollback | S5 §5; nhóm | P0 | Một transaction; A | TC08–TC10 |
| N06 | Một nguồn trạng thái nhất quán | S5 §5; nhóm | P0 | ADR-002; A | TC11–TC12, invariant SQL |
| N07 | Security, UTC, logging, seed | S5 §9; nhóm | P0 | Pipeline + services; A+B | TC13–TC17 |
| N08 | Stress 50 HTTP request + PostgreSQL thật | S3 tr.2; S5 §9; nhóm | P0 | US11; A, B kiểm chứng | Test log có actual/expected và SQL |
| N09 | Unit/integration/E2E | S5 §9; nhóm | P0 | xUnit, PostgreSQL, browser; A+B | Kết quả xUnit, CI và kiểm thử trình duyệt |
| N10 | Responsive/loading/error/accessibility | S5 §6; nhóm | P0 | Design system; B | 375/1440px, keyboard, offline |
| D01 | GitHub/CI/docs/deploy/vấn đáp | S3 tr.5–6; S5 §7–10; nhóm | P0 | US12; A+B | README máy mới, URL, PR, viva |
| P01 | Release hold thủ công | Quyết định nhóm | P1 | Ownership + cùng lock protocol; A | Không release ghế đã đổi chủ |

Các dòng C03/D01 khác nhau: năng lực triển khai là chuẩn đầu ra, còn hosting công khai cụ thể do nhóm đề xuất; cần xác minh yêu cầu của lớp. Chưa có bằng chứng đạt điểm hoặc hoàn thành các chuẩn đầu ra chỉ từ bảng này.
