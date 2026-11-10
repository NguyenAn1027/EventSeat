# Kế hoạch và backlog

Giả định để lập kế hoạch: 6 tuần, 10 giờ/người/tuần = 120 giờ công. Đây không phải deadline môn học. 104 giờ cho phạm vi chính + 16 giờ dự phòng. Nếu spike concurrency và kỹ năng framework cho thấy vượt ngân sách, thu gọn mức trau chuốt UI/report/dashboard, không cắt invariant hoặc bỏ test thật; điều chỉnh thời gian với nhóm.

## Mốc bàn giao

| Phase / tuần | Deliverables và owner | Dependency | Acceptance/test và DoD | Rủi ro / xử lý |
|---|---|---|---|---|
| 0 / W1 | A: schema/ADR/runtime; B: PRD/UI/API; cả hai review | PDF, repo, IDE | Source review, RTM, build, migration fresh DB, seed x2, trang đọc DB; DoD khi hai máy tự chạy | SDK/IDE → CLI hoặc cập nhật; ghi phần chưa test |
| 1 / W2 | A: auth/policies; B: discovery + Admin CRUD | 0 | Đăng ký/login/logout, 401/403/CSRF/IDOR; Published only; CRUD validation; DoD flow event từ admin đến public | UI framework auth còn route không dùng → giới hạn trước deploy |
| 2 / W3 | A: hold/transaction; B: seat map/poll/countdown | 1, ADR-002, schema booking | TC01–06,08,10–12; 50 hold request thật; DoD DB invariant đúng và UX conflict rõ | Race/deadlock → spike nhỏ trước; không thêm tính năng khi chưa pass |
| 3 / W4 | A: confirm/idempotency; B: QR/My Tickets/dashboard | 2 | TC07–10, quyền đọc vé, tổng doanh thu; DoD luồng đầu-cuối, replay cùng order | A quá tải → B làm ticket rendering/service + test owner; A review |
| 4 / W5 | A: integration/load/security; B: browser/mobile; cùng deploy thử | 3 | Full regression + stress logs + SQL, không lỗi nghiêm trọng; DoD URL smoke hoặc ghi blocker thực | Host/cost → thử container sớm; không mua tài nguyên tự động |
| 5 / W6 | A+B: README/report/diagrams/slide/demo/viva | 4 | Hai người tự setup, demo happy/conflict/expiry, giải thích phần chéo; DoD báo cáo khớp code, test evidence, link hoạt động | Chạy nước rút → giữ 16 giờ dự phòng, khóa scope |

## Backlog có thể chuyển thành GitHub Issues

Số giờ ước tính bao gồm code, test và review. Các hạng mục trong bảng thuộc P0. Release hold thủ công thuộc P1 và chưa có ước tính. [Phân công và bằng chứng đóng góp](TEAM_CONTRIBUTIONS.md).

| ID | Công việc | A giờ | B giờ | Phụ thuộc | Tiêu chí đóng |
|---|---|---:|---:|---|---|
| ES01 | Source review, PRD, RTM, ADR, API, wireframes | 3 | 3 | — | Nguồn/giả định rõ, hai người review |
| ES02 | Skeleton, DB/migration/seed, setup, CI | 5 | 2 | ES01 | Build/test fresh DB, seed x2 |
| ES03 | Identity auth/policy/validation | 4 | 1 | ES02 | Auth browser flow + role/CSRF cases |
| ES04 | Discovery, detail, AJAX | 1 | 4 | ES02 | US01/02 |
| ES05 | Admin event/showtime/JSON/prices | 2 | 7 | ES03 | US09 + cấu trúc Published khóa |
| ES06 | Booking schema, lock protocol, hold API | 8 | 2 | ES03,05 | TC01–06,08,11,12 |
| ES07 | Seat map, expiry, polling, recovery | 2 | 7 | ES06 | US04–06, mobile + multi-tab |
| ES08 | Confirm, idempotency, rollback | 6 | 2 | ES06 | TC07–10, cùng order replay |
| ES09 | QR, My Tickets, ownership tests | 2 | 4 | ES08 | US08, không lộ PII |
| ES10 | Order admin, revenue summary | 1 | 3 | ES08 | US10 đối chiếu SQL |
| ES11 | Stress Lab thật, integration/security | 5 | 3 | ES06,08 | 1+49 và SQL, không 5xx |
| ES12 | E2E/mobile/error handling | 2 | 4 | ES07,09,10 | Happy/expired/conflict/IDOR |
| ES13 | Deploy, HTTPS, secrets, smoke | 3 | 3 | ES11,12 | URL kiểm tra thật, không seed tự động prod |
| ES14 | Tài liệu/demo/viva/bàn giao | 6 | 4 | ES13 | Cả hai diễn tập đổi vai |
| Tổng scope |  | 50 | 49 | | 99 giờ |
| Tích hợp/review chung bổ sung |  | 2 | 3 | Xuyên suốt | 5 giờ |
| Dự phòng |  | 8 | 8 | Khi có blocker | 16 giờ |
| Tổng |  | 60 | 60 | | 120 giờ |

Member B thực hiện cả backend quản trị và ticket query/rendering; không chỉ HTML. Member A review frontend Fetch/validation; B review core transaction bằng test và giải thích interleaving. Mỗi tuần 30 phút demo chéo nằm trong giờ review.

## Bàn giao Phase 0 trên GitHub

Ba đợt trên `feat/phase0-foundation` lần lượt bao gồm tài liệu, nền tảng có thể build và các phần kiểm chứng/chạy ứng dụng. Giữ project test trong cùng đợt với solution để build đầy đủ. [Phạm vi từng đợt](PROJECT_STATE.md).

Khi đủ ba đợt, mở một PR Phase 0 về `main` để thành viên B review. Ghi kết quả GitHub Actions riêng với kết quả của gói bàn giao và cập nhật bằng chứng đóng góp theo commit, PR và review thực tế.

## Rủi ro cần theo dõi

| Rủi ro | Trigger | Owner / cách giảm |
|---|---|---|
| 120 giờ không đủ | ES06 quá 10 giờ hoặc auth kéo dài | A+B: đo lại sau W1/W3; tăng thời gian hoặc giảm polishing |
| Sai deadline/rubric | LMS khác PDF 2023 | A xác minh giảng viên, cập nhật RTM |
| Race condition | stress có 5xx/trùng/partial | A: giữ blocker, không công bố pass; B tái hiện độc lập |
| Chỉ một người hiểu core | B không giải thích được test expiry | Pair review và đổi vai demo |
| Thiếu host/budget | Không có DB persistent/HTTPS | A+B: lựa chọn host sau xác nhận điều kiện; demo local dự phòng |
| Migration phá dữ liệu | Đã có ticket mà sửa structure | Draft-only schema; RESTRICT; migration review/backup |
| Seed hết hạn | Qua tháng 01/2027 | Cập nhật lịch demo có chủ đích, không tự thay lịch vé đã phát hành |
