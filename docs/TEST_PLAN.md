# Test plan

## Phase 0 hiện thực

xUnit kiểm tra timezone rollover; integration với PostgreSQL thật tạo database tên random, migrate từ rỗng, seed rồi drop đúng DB đó. Kiểm tra Published-only/search/detail, query validation, seed lặp, UNIQUE inventory, CHECK price, CSRF logout và các route chính. Dùng `ConnectionStrings__DefaultConnection` cho ứng dụng và `EVENTSEAT_TEST_ADMIN_CONNECTION` cho fixture có quyền `CREATEDB` trên server test cách ly. [Kết quả thực tế](TEST_RESULTS.md).

HTTP smoke chạy trên Kestrel với dữ liệu demo để kiểm tra catalog và luồng Identity qua cookie/antiforgery. Job Docker kiểm tra Compose khởi động và dữ liệu PostgreSQL còn sau khi tạo lại containers.

## Kiểm thử giữ ghế Phase 2 và kịch bản xác nhận Phase 3

Phase 2 dùng HoldIntegrationTests cho tranh ghế qua HTTP với 2 và 50 phiên, hết hạn hoặc đóng bán khi chờ khóa, rollback nhóm, replay key, quyền User, CSRF, archive và FK cùng suất. HTTP smoke kiểm tra thêm luồng giữ ghế và đọc lại hold trên Kestrel. Các ca cần Order, Ticket hoặc QR thuộc Phase 3.

| ID | Kịch bản | Kỳ vọng |
|---|---|---|
| TC01 | 50 user/session, 50 HTTP hold cùng 1 ghế trống, barrier chung | 1x201, 49x409, 0x5xx; đúng 1 pointer, 1 hold còn hạn và 1 kết quả idempotency |
| TC02 | Hold hết hạn rồi 2 user reclaim | Đúng một hold mới; owner/expiry/pointer mới nhất |
| TC03 | Confirm đối đầu reclaim sát expiry, cả hai thứ tự khóa | Tối đa một bên thắng, không ticket+live hold cùng ghế |
| TC04 | Owner confirm trước/bằng/sau expiry | Chỉ > tDecision hợp lệ; đúng boundary; clock đọc sau khóa |
| TC05 | User khác đọc current ở cùng suất hoặc confirm hold theo ID | Current chỉ trả hold của tài khoản đó hoặc mảng rỗng. Confirm của Phase 3 trả 404. DB không thay đổi. |
| TC06 | Sửa đồng hồ browser, payload giá, refresh/multi-tab/offline | Không gia hạn, tiền từ server, phục hồi đúng hold |
| TC07 | 2 confirm cùng hold, cùng và khác key | Một order, mỗi ghế một ticket; replay cùng order |
| TC08 | Nhiều ghế trong đó một ghế bận/sai suất/trùng ID | Toàn bộ rollback; invalid 400 hoặc conflict 409 theo contract |
| TC09 | Cùng key khác payload; mất response sau commit | 409 mismatch; retry trả đúng kết quả đã commit |
| TC10 | Inject failure sau Order, giữa Tickets, trước commit | Không partial order/ticket; pointer giữ nguyên; retry thành công khi hợp lệ |
| TC11 | Hold ghế đã có ticket | 409; không active hold trên ghế đã bán |
| TC12 | Admin sửa/xóa Published đang có hold/ticket | Từ chối mutation cấu trúc, không mất lịch sử |
| TC13 | Anonymous/role thường gọi admin; CSRF; IDOR vé | 401/403/404/400 đúng contract, không thay đổi DB |
| TC14 | XSS payload, SQL payload, request validation | Encode/parameterize, không thực thi; lỗi rõ ràng |
| TC15 | QR token guess/đơn tăng dần, truy cập ticket khác | Không đọc được thông tin vé; token không trong log |
| TC16 | DB mất kết nối/lock timeout/deadlock | Không giả 409 nghiệp vụ cho mọi lỗi; rollback và retry bounded |
| TC17 | UTC/server timezone khác nhau, seed x2, mobile 375px | Hiển thị UTC+7 đúng ngày; không duplicate; thao tác được |

Test biên expiry không dùng sleep 5 phút: fixture đặt expiry quá khứ/tương lai dưới kiểm soát; riêng ca chờ khóa phải tạo transaction giữ lock rồi release qua barrier, verify request dùng thời gian sau chờ. Cấm chỉnh production DB để test.

## Kiểm thử quản trị đơn Phase 3

- PostgreSQL qua xUnit kiểm tra hai đơn có ba vé và tổng 600.000 ₫ sau khi archive, đối chiếu với SQL đếm đơn, đếm vé và cộng tiền riêng. Fixture có đơn ở đúng đầu ngày Việt Nam, ngay trước đầu ngày và đúng đầu ngày kế tiếp. Kiểm tra thêm sự kiện khác, hai suất cùng sự kiện, kết quả rỗng, phân trang khi trùng thời điểm xác nhận và quyền truy cập.
- HTTP smoke trên Kestrel xác nhận một đơn, archive sự kiện, rồi kiểm tra quyền và cả hai trang với bộ lọc khớp. Giá trị mong đợi là 1 đơn, 1 vé và 175.000 ₫. Lượt giữ ghế chưa xác nhận không được tính.
- Trên trình duyệt, đăng nhập Admin, chọn sự kiện và suất, đặt khoảng ngày, mở dashboard từ danh sách và kiểm tra bộ lọc đi theo liên kết. Mở chi tiết đơn rồi quay lại, xóa bộ lọc và kiểm tra ở chiều rộng 375 px.

## Stress Lab

Chỉ Development/Testing, có allow flag tắt mặc định và kiểm soát truy cập. 50 user thật/test auth sessions khác nhau, CSRF hợp lệ, HTTP tới chính app, một DB test thật. Chuẩn bị 1 showtime mở bán/1 ghế trống, dùng async barrier bắt đầu; không dùng cùng idempotency key cho mọi user, không gọi service tuần tự rồi vẽ chart.

Lưu version/commit, .NET/PG, cấu hình pool, số request, status counts, latency p50/p95/max, duration, exception type và truy vấn DB. Một lần chạy đạt không chứng minh mọi interleaving; TC02/03/07/08/10 vẫn cần riêng. Chưa có số liệu thì để Not run.

Chạy bản Release đã publish trên Kestrel `127.0.0.1` với database mới có tên `eventseat_stress_<id>`, môi trường `Testing` và giá trị `Maximum Pool Size` đã ghi nhận. Dùng `--initialize-database` để chuẩn bị Admin demo và catalog. Trong shell của runner, đặt cùng `ASPNETCORE_ENVIRONMENT`, `PGPORT`, `PGDATABASE` và `PGUSER` cho đúng database. Cấp mật khẩu psql qua cấu hình tiến trình hoặc `PGPASSFILE`. Cấp `EVENTSEAT_SMOKE_ADMIN_EMAIL` và `EVENTSEAT_SMOKE_ADMIN_PASSWORD` để runner tạo suất Published và chuẩn bị 50 phiên User.

```powershell
python tests/stress_holds_http.py http://127.0.0.1:5080 --allow-stress --psql $eventSeatPsql --revision $eventSeatRevision --dotnet $eventSeatDotnetVersion --pool-size 60
```

Giá trị `--pool-size` ghi cấu hình thực của Kestrel. Runner đo từ lúc gửi POST tới khi đọc xong phản hồi, lấy percentile theo thứ hạng `ceil(p × n)` và xuất JSON riêng với SQL kỳ vọng/thực tế. Audit đọc owner, hold còn hạn, HoldItem, pointer và đúng một key thắng trước confirm. Sau đó phiên thắng confirm và replay với cùng key, rồi SQL kiểm tra Order, Ticket, pointer đã xóa và kết quả idempotency. Dùng database mới cho lượt đo kế tiếp.

SQL kiểm tra sau khi Phase 3 có bảng Orders và Tickets:

```sql
-- Không có ghế bán hai lần; expected 0 rows.
SELECT "ShowtimeSeatId", count(*) FROM "Tickets"
GROUP BY "ShowtimeSeatId" HAVING count(*) > 1;
-- Inventory đã bán phải xóa pointer hold; expected 0 rows.
SELECT i."Id" FROM "ShowtimeSeats" i
JOIN "Tickets" t ON t."ShowtimeSeatId"=i."Id"
WHERE i."ActiveHoldId" IS NOT NULL;
-- Cùng hold không được tạo nhiều order; expected 0 rows.
SELECT "HoldId", count(*) FROM "Orders"
GROUP BY "HoldId" HAVING count(*) > 1;
```

Các query này là thiết kế, không chạy được với initial migration chưa có bảng booking. Ngoài zero-duplicate phải kiểm tra đúng số hold/items/tickets/order và owner của ghế test, tránh pass rỗng khi mọi request lỗi.

## Definition of Done chung

Acceptance criteria đạt, test liên quan pass trên PostgreSQL, review người còn lại, không secret, error path rõ, docs khớp code. Booking yêu cầu cả API status và DB invariant. Deploy yêu cầu URL thật kiểm tra lại, không chỉ build image. Không gán build/catalog pass thành concurrency pass.
