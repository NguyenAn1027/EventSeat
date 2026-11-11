# Kiểm thử Phase 1 — 11/11/2026

Workspace chính: `feat/phase1-admin-catalog` của EventSeat. Kết quả dưới đây thuộc working tree Phase 1, chạy trên Windows với .NET SDK 10.0.403 và cụm PostgreSQL 17.11 riêng, mã hóa UTF-8 và locale `C`. HTTP và trình duyệt dùng cùng bản publish Release trên Kestrel loopback trong môi trường Testing.

| Kiểm tra | Kết quả |
|---|---|
| Baseline từ snapshot `cbe6991` và các thay đổi có sẵn | Build Release đạt; 2/11 xUnit qua. 9 ca PostgreSQL dừng khi khởi tạo vì snapshot EF chưa khớp mô hình đã sửa. |
| Build và publish Release cuối | Đạt, 0 cảnh báo build, 0 lỗi. Khởi tạo database demo hai lần trước khi smoke. |
| xUnit cùng lượt QA trình duyệt | **39/39**, gồm 23 ca hồi quy Phase 0 và 16 ca Phase 1. |
| HTTP smoke trên Kestrel | **6/6 nhóm Phase 1**, **5/5 nhóm hồi quy Phase 0**. |
| Trình duyệt trong Codex | **12/12 desktop 1440×900**, **12/12 mobile 375×812**. Không tràn ngang ở các màn hình đã đo. Mobile là kiểm tra theo kích thước viewport. |

Bản tích hợp đạt **40/40 xUnit** sau khi thêm ca kiểm tra chính sách `AdminOnly`. Xem phạm vi và kết quả riêng trong [tài liệu tài khoản và phân quyền](PHASE1_AUTH.md).

Admin tạo Nháp, không thể công bố khi chưa có suất, và khách không tìm thấy Nháp trong danh mục hay Fetch; mở chi tiết trực tiếp trả 404. Sơ đồ ghế sai bị từ chối trước khi ghi; sơ đồ đúng lưu suất, ghế và giá trong một giao dịch. Sau công bố, khách lọc được theo tên/thể loại, mở chi tiết và đọc địa điểm, giờ UTC+7 và giá từ database. Admin sửa được thông tin sự kiện, còn lịch diễn, địa điểm, ghế, giá và xóa sự kiện bị chặn. Lưu trữ ẩn sự kiện, giữ dữ liệu suất và ghế.

Khách vào quản trị được chuyển tới trang đăng nhập tiếng Việt. Tài khoản đăng ký công khai chỉ có role User; đã đăng nhập vẫn nhận 403 ở trang quản trị. Admin đăng nhập, quay lại trang yêu cầu ban đầu và có thể thao tác với token CSRF hợp lệ. Kiểm tra cả đăng xuất, đăng nhập lại, nhập lại mật khẩu sai và redirect ra ngoài bị bỏ qua. Seed không nâng quyền tài khoản User có sẵn.

Hai ca phát hiện khi kiểm tra: lỗi mật khẩu yếu do Identity trả về không hiện trong form, và tìm tên có chữ “Đ/đ” sai khi PostgreSQL dùng locale `C`. Đã sửa và chạy lại toàn bộ; tìm `ĐÊM NHẠC` hoặc `đêm nhạc` cho cùng kết quả nhờ [collation Unicode có sẵn của PostgreSQL 17](https://www.postgresql.org/docs/17/collation.html#COLLATION-PREDEFINED). Các ca migration của Phase 0 cũng chạy lại, gồm giữ đủ 96 dòng tồn ghế khi nâng cấp từ schema đầu và rollback nếu dữ liệu cũ sai địa điểm.

Bằng chứng cục bộ, không đưa vào Git:

- `.local/phase1-qa/`: `baseline-build.log`, `baseline.trx`, `release-build.log`.
- `.local/phase1-qa/run-98ef6f06/`: `phase1-xunit.trx`, `phase1-http-smoke.json`, `phase0-http-smoke.json`, `phase1-browser.json` và ảnh từng bước ở desktop/mobile.
- DOCX của nhóm giữ nguyên SHA-256: `9D78E29CB2D346A48657671CD4BA3CE586D10A23A67D31C4876D7BDBFDAE04F9`.

Chạy lại theo hướng dẫn cấu hình trong [README](../README.md), với database test riêng. Chạy `dotnet build EventSeat.slnx -c Release` và `dotnet test tests/EventSeat.Tests -c Release --no-build --logger trx`. Với ứng dụng demo đang chạy local và đã seed admin, chạy `python tests/smoke_http.py <origin>` trên dữ liệu seed mới, sau đó đặt hai biến admin demo rồi chạy `python tests/smoke_phase1_http.py <origin>`. Để QA trình duyệt, lặp lại luồng [Demo Phase 1](../README.md#demo-phase-1) ở 1440 và 375 px, thử lưu suất có giá âm và tìm bằng tên viết hoa sau công bố.

## Rà soát trước Phase 2

Bản đã sửa đạt **42/42 xUnit** trên PostgreSQL 17.11 và **11/11 nhóm HTTP smoke** trên Kestrel. Hai ca mới kiểm tra trang danh mục, Fetch và chi tiết khi sự kiện có cả suất mở bán lẫn suất đã đóng, hoặc đã đóng toàn bộ suất. Hai ca tìm theo `ĐÊM NHẠC` và `đêm nhạc` tiếp tục đạt trên database dùng locale `C`.

Workflow GitHub Actions chạy xUnit với locale `C` và cả hai bộ HTTP smoke qua Docker Compose. Smoke Phase 1 đăng nhập bằng admin riêng của lần chạy, kiểm tra công bố sự kiện và lưu trữ dữ liệu thử. Giữ ghế, đặt vé, QR và đối chiếu rubric LMS thuộc các bước sau.
