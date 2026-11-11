# Đối chiếu nguồn SE347

Bản rà soát ngày 10/11/2026 trong gói bàn giao tổng hợp ba PDF (15 trang), bảng rubric seminar dạng ảnh và bản mô tả EventSeat của nhóm. Các dẫn chiếu dưới đây dùng số trang PDF của lần rà soát đó.

## Nguồn chính thức được cung cấp

**S1 — Đề cương SE347.pdf**, 7 trang, ngày 09/08/2023:

- Trang 1: 4 tín chỉ; 45 tiết lý thuyết, 30 tiết thực hành, 90 tiết tự học; môn trước gồm lập trình, OOP, nhập môn CSDL. Nội dung gồm nền tảng web, ngôn ngữ thiết kế, xử lý client, server và nâng cao.
- Trang 2: G3.1 mô hình/quy trình và xử lý client/server; G3.2 vận dụng kiến thức để xây dựng giải pháp; G4.1 thiết kế và triển khai ứng dụng; G5.1 hợp tác, phân công theo kế hoạch, nhóm 2–5 sinh viên.
- Trang 3–4: HTML/CSS, ngôn ngữ kịch bản client, mô hình đối tượng client, xử lý server, giao tiếp client/server, HTML5/CSS3/thư viện JavaScript; 6 buổi thực hành và các buổi chủ đề nâng cao.
- Trang 5: A1 quá trình/seminar 30%; A2 giữa kỳ 0%; A3 thực hành 20%; A4 cuối kỳ/vấn đáp đồ án 50%. Rubric A3 đánh giá vận dụng kiến thức client/server, làm việc nhóm, tự tìm hiểu công nghệ.
- Trang 6: rubric A4 đánh giá hiểu mô hình/quy trình/client/server, vận dụng giải pháp, thiết kế sản phẩm, phân công hợp lý. Mức khá có nhắc đáp ứng 75% yêu cầu; trung bình 60%, nhưng tài liệu không có danh sách yêu cầu chức năng riêng của EventSeat và không có trọng số cho từng hàng rubric. Không được suy ra một tỷ lệ tính năng là đủ đạt điểm. Quy định chống gian lận áp dụng cho bài tập/bài thi.
- Trang 7: sách, tài liệu tham khảo, công cụ ví dụ Visual Studio 2019 và liên kết ASP.NET Core 7.0. Đây là tham khảo trong đề cương 2023, không phải ràng buộc phải dùng phiên bản này.

**S2 — Chủ đề seminar SE347.pdf**, 2 trang:

- Trang 1: seminar nhóm **5–8 người**, không đăng ký trùng chủ đề; được đề xuất chủ đề khác trong phạm vi môn học.
- Bảng đánh giá dạng ảnh: slide 5%; kỹ năng thuyết trình 30%; làm việc nhóm 5%; tính mới/thực tiễn/sáng tạo 10%; sản phẩm demo 30%; vấn đáp 20%. Đây là tỷ trọng **bên trong seminar**, không phải rubric đồ án cuối kỳ.
- Trang 1–2: gợi ý từ HTML/CSS/JS, UI, Figma, React, Bootstrap đến ASP.NET MVC/Core, Docker, AJAX, JSON, hosting, deployment... Việc xuất hiện trong danh sách không bắt buộc đồ án dùng mọi công nghệ.

## Nguồn đề xuất và quyết định nhóm

**S3 — Top 5 đề tài đồ án SE347 thông tin chi tiết.pdf**, 6 trang, cập nhật 29/10/2026:

- Trang 1: bảng xếp hạng chủ quan V + 2C + Đ + R; EventSeat 23/25. Không phải điểm chấm môn học.
- Trang 2: đề xuất EventSeat, giữ 5 phút, polling 3–5 giây, QR, Stress Lab 50 request, phân việc A/B và phần cắt giảm.
- Trang 3–5: bốn hướng thay thế (đặt sân, đăng ký học phần, đặt phòng, Bento). Chỉ tham khảo trade-off; không đưa các tính năng này vào EventSeat.
- Trang 5–6: khuyến nghị auth/CRUD/validation/MVC, deploy có link, README, Git và hiểu toàn hệ thống. Không gán các chi tiết này thành quy định giảng viên khi S1 không nói rõ.
- Phương án UNIQUE riêng trong holds/tickets ở trang 2 chưa đủ đồng bộ chuyển tiếp hai bảng. ADR-002 bổ sung một inventory row chung để khóa.

**S4 — [Mo_ta_do_an_SE347_EventSeat.docx](Mo_ta_do_an_SE347_EventSeat.docx)**: bản mô tả nhóm, stack và kiến trúc sơ bộ, timeline 6 tuần là giả định; đã cảnh báo về hai UNIQUE độc lập.

**S5 — Yêu cầu sản phẩm ghi nhận trong bàn giao ngày 10/11/2026**. Phạm vi MVP, kiểm thử trên PostgreSQL, yêu cầu chống đặt trùng, tài liệu và khởi tạo Phase 0. Đây là cơ sở chốt phạm vi khi đề xuất S3 hoặc S4 khác với yêu cầu bàn giao.

## Điều cần xác minh

1. Đề cương 2023 có còn áp dụng nguyên vẹn cho lớp hiện tại không; rubric/đề bài cập nhật trên LMS.
2. Hạn nộp, ngày seminar/vấn đáp, quy cách báo cáo/video và quy định sử dụng công cụ hỗ trợ.
3. Nhóm 2 người đã được đăng ký cho đồ án chưa; seminar có nhóm riêng theo quy định 5–8 người.
4. Cả hai dùng IDE/SDK nào; có thể dành 10 giờ/tuần/người không.
5. Hosting, ngân sách, yêu cầu link công khai của lớp. Chưa chọn nhà cung cấp, chưa tạo tài nguyên trả phí.

## Bằng chứng nên mang vào vấn đáp

Một thao tác Fetch → Controller → Service → PostgreSQL; phân biệt validation/authorization; giải thích MVC và client-server; chứng minh transaction với dữ liệu trước/sau; test cạnh tranh và hết hạn; mỗi người chạy và giải thích phần của người kia. Tập trung hiểu code và kết quả thật, không dựa vào số lượng công nghệ.
