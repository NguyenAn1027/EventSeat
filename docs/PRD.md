# EventSeat — Phạm vi MVP

Đây là phạm vi đích của MVP. Gói Phase 0 đã có nền tảng khám phá sự kiện và tài khoản. Giữ ghế, xác nhận đặt vé, QR và Stress Lab thuộc các phase sau. Ước tính ban đầu là 120 giờ công trong 6 tuần cho nhóm hai người. [Trạng thái bàn giao](PROJECT_STATE.md).

## Người dùng và hành trình

- Khách: tìm sự kiện phù hợp theo từ khóa, xem thông tin và suất diễn, đăng nhập trước khi giữ ghế.
- Người mua: chọn ghế trên điện thoại/laptop, biết giá và thời gian giữ, xác nhận một lần, mở lại vé sau khi mất mạng hoặc refresh.
- Admin: chuẩn bị sự kiện và sơ đồ ghế từ JSON, xem đơn và doanh thu **giả lập**; không thay đổi cấu trúc đã bán vé.

Journey chính: Home → danh sách → chi tiết → đăng nhập → chọn suất/ghế → hold 5 phút → checkout giả lập → vé QR → My Tickets. Xung đột trả về sơ đồ mới cùng thông báo cụ thể; hết hạn cho phép chọn lại, không tự gia hạn.

## User stories và acceptance criteria

| ID | Story / phạm vi | Điều kiện chấp nhận |
|---|---|---|
| US01 | Khách tìm sự kiện | Chỉ thấy Published; lọc từ khóa + loại; Fetch cập nhật kết quả; có loading, empty, error; query tối đa 100 ký tự, phân trang có giới hạn |
| US02 | Khách xem sự kiện | Hiển thị mô tả, địa điểm, giờ Việt Nam, các suất còn mở bán và giá từ DB; không lộ sự kiện Draft |
| US03 | User dùng tài khoản | Đăng ký/đăng nhập/đăng xuất; Identity hash; role User/Admin do server quyết định; POST cần CSRF; redirect chỉ local |
| US04 | User chọn ghế | Sơ đồ có mã/giá/chú giải, keyboard focus; selected chỉ là trạng thái UI; ghế đang giữ bởi mình phân biệt rõ; mobile có vùng cuộn/zoom phù hợp |
| US05 | User giữ ghế | 1–8 ghế cùng suất (giới hạn nhóm đề xuất); giữ tất cả ghế đã chọn trong một giao dịch hoặc rollback toàn bộ, tối đa 5 phút theo giờ DB và kết thúc sớm nếu suất đóng bán. Trả 409 khi có ghế không khả dụng, kèm `expiresAt` và `serverNow` khi giữ thành công |
| US06 | User phục hồi phiên | Refresh/multi-tab lấy hold theo người dùng từ server; polling 4 giây; không gia hạn do GET/poll/refresh; lỗi mạng không báo đã giữ thành công |
| US07 | User checkout | Đúng chủ, còn hạn tại thời điểm kiểm tra sau khi khóa, đúng inventory; tiền tính từ DB/snapshot hold; atomic order+tickets+inventory; retry trả cùng đơn |
| US08 | User đọc vé | Lịch sử chỉ của mình; mã QR định danh ngẫu nhiên, không chứa mật khẩu/PII; quyền đọc vé được kiểm tra phía server; 1 ghế/suất tối đa 1 vé |
| US09 | Admin quản lý | CRUD event có server validation; JSON seat map kiểm tra mã/định dạng/số ghế; giá không âm; Draft mới sửa cấu trúc; Published bị khóa cấu trúc; xóa dùng RESTRICT khi có tham chiếu |
| US10 | Admin xem kết quả | Đơn/vé có trạng thái, bộ lọc cơ bản; tổng doanh thu chỉ cộng đơn Confirmed giả lập; không đếm trùng |
| US11 | Nhóm chứng minh concurrency | 50 HTTP request xác thực độc lập tranh 1 ghế: chuẩn 1 thành công, 49 conflict; không 5xx; truy vấn DB xác minh; lưu commit, môi trường, log |
| US12 | Nhóm bàn giao | Hai người tự setup và chạy test; hướng dẫn và sơ đồ khớp code; demo deploy được kiểm tra URL trước khi ghi hoàn thành |

## Phi chức năng

- Database là nguồn trạng thái; server không nhận giá/trạng thái ghế hay user ID từ client làm sự thật.
- UTC/timestamptz lưu trữ; UI hiển thị Asia/Ho_Chi_Minh; API ISO 8601 có Z.
- Cookie HttpOnly, HTTPS khi deploy; CSRF mọi mutation; encode HTML; SQL tham số hóa; kiểm tra ownership chống IDOR.
- Không gọi dịch vụ bên ngoài khi đang giữ row lock; transaction ngắn, timeout hữu hạn, lỗi hạ tầng phân biệt với conflict nghiệp vụ.
- Test PostgreSQL thật; không thay concurrency test bằng EF InMemory/SQLite. P95 latency là số đo cần thu thập, chưa có SLA chứng minh.
- Responsive ở 375px và desktop, focus nhìn thấy được, label/form errors rõ ràng, màu kèm chữ cho trạng thái.
- Logging có request/trace ID, không log QR token, mật khẩu hay connection string.

## Giới hạn để giữ tiến độ

Một tiền tệ VND, giá đơn giản theo ghế/khu; tối đa 8 ghế/hold; sơ đồ tối đa 300 ghế/suất (giả định nhóm); một order chỉ một showtime. Không hủy/hoàn tiền/chuyển vé trong MVP. Không gia hạn/chỉnh hold; muốn đổi ghế phải tạo lựa chọn mới sau khi bỏ hold theo API có ownership hoặc chờ hết hạn (release thủ công là P1).

Thanh toán chỉ nút xác nhận giả lập, không gateway/sandbox integration. Cắt thanh toán thật, camera QR, kéo-thả sơ đồ, WebSocket, microservices, recommendation, native mobile, marketplace, voucher, seat pricing động, email và upload ảnh tùy ý. Dùng ảnh mẫu/static path kiểm soát. Không thêm các mục này trước khi core booking đạt DoD.

## Use cases

```mermaid
flowchart TD
  Guest[Khách] --> Browse[Tra cứu sự kiện]
  Guest --> Auth[Đăng ký và đăng nhập]
  User[User] --> Hold[Giữ ghế]
  User --> Confirm[Xác nhận giả lập]
  User --> Tickets[Xem vé của mình]
  Admin[Admin] --> Catalog[Quản lý sự kiện và suất]
  Admin --> Reports[Xem đơn và thống kê]
  Tester[Nhóm phát triển] --> Lab[Stress Lab cách ly]
```

Đây là biểu diễn actor/use case bằng flowchart; không tuyên bố là sơ đồ UML use case đầy đủ.
