# ADR-002 — Giao thức giữ và xác nhận ghế

Trạng thái thiết kế cho Phase 2–3. Phase 2 triển khai giữ ghế, Phase 3 triển khai xác nhận và phát vé. Gói Phase 0 chưa có booking và chưa chạy Stress Lab. Initial migration Phase 0 chỉ có catalog, inventory và Identity. Quyết định này phải được kiểm chứng bằng PostgreSQL integration tests trước khi xem là hoàn tất.

## Dữ liệu và invariant

Mỗi cặp (ShowtimeId, SeatId) có đúng một ShowtimeSeat được tạo sẵn lúc cấu hình suất. Dòng này không bị xóa khi hold hết hạn và là điểm khóa chung. UNIQUE(ShowtimeId,SeatId) chống tạo inventory trùng. Không khóa một dòng hold chưa tồn tại.

Thiết kế phần bổ sung: SeatHold(Id,UserId,ShowtimeId,ExpiresAt,CreatedAt); HoldItem(HoldId,ShowtimeSeatId,PriceSnapshot); ShowtimeSeat.ActiveHoldId nullable; Order(Id,HoldId UNIQUE,UserId,Total,ConfirmedAt); Ticket(Id,ShowtimeSeatId UNIQUE,OrderId,TokenHash UNIQUE); IdempotencyRecord(UserId,Operation,Key UNIQUE,RequestHash,ResultId). Một hold chỉ một showtime, danh sách HoldItems và giá giữ bất biến. Validate showtime membership trong transaction, bổ sung composite FK nếu mapping cho phép để chặn tham chiếu chéo suất.

Không lưu ba cờ trạng thái độc lập. Trạng thái hiển thị là projection: có Ticket → Booked; chưa có Ticket và ActiveHoldId trỏ tới hold có ExpiresAt > dbNow → Held; còn lại → Available. Selected là UI; HeldByMe là projection quyền, không phải trạng thái DB riêng.

Khi confirm, trong cùng transaction: insert Order, insert Tickets, clear ActiveHoldId của tất cả ghế. Invariant bổ sung: inventory đã có ticket thì ActiveHoldId phải null. Kiểm thử SQL điều này. Unique ticket là chốt chặn chống trùng cuối; việc không đồng thời có live hold/ticket phụ thuộc **mọi đường ghi tuân giao thức khóa**. FK/UNIQUE riêng không chống được một writer tùy ý bỏ qua service. Không cấp API CRUD trực tiếp cho inventory/holds/tickets; tài khoản app dùng quyền tối thiểu. Nếu cần chống cả direct SQL ngoài service, phải bổ sung constraint trigger kiểm tra chéo trong migration và test; không tuyên bố Phase 0 đã có bảo vệ đó.

## Thứ tự khóa và thời gian

Isolation READ COMMITTED, explicit row locks. Mọi mutation booking: (1) khóa Event FOR SHARE để trạng thái Published không đổi giữa kiểm tra và commit; (2) khóa Showtime FOR SHARE để chặn sửa cấu trúc; (3) nếu thao tác hold đã tồn tại, khóa SeatHold FOR UPDATE; (4) khóa inventory bằng SELECT ... ORDER BY Id FOR UPDATE trong PostgreSQL. Không dựa vào thứ tự Guid.CompareTo của C# để giả định trùng thứ tự uuid trong DB. Admin đổi trạng thái hoặc cấu trúc lấy Event FOR UPDATE rồi Showtime FOR UPDATE theo cùng thứ tự; chỉ sửa cấu trúc ở Draft. Archive chặn hold/confirm mới sau khi archive commit; hold chưa confirm trở nên không dùng được, không tạo vé/thu tiền. Những giao dịch đã giữ Event FOR SHARE được quyết định trước archive. Vé đã xác nhận vẫn có thể xem trong MyTickets. Một request chỉ một showtime. Không lồng transaction, không gọi HTTP/QR renderer bên trong transaction.

Sau khi đã lấy đủ khóa, gọi `SELECT clock_timestamp()` một lần thành tDecision. Không dùng CURRENT_TIMESTAMP/now() làm mốc kiểm tra sau chờ khóa vì chúng gắn với đầu transaction. Quy tắc biên: ExpiresAt > tDecision còn hiệu lực; bằng nhau là hết hạn. Confirm được chấp nhận tại điểm kiểm tra dưới khóa, có thể commit vài mili giây sau expiry; đây là ngữ nghĩa đã định nghĩa, không hứa commit xong trước expiry. Set timeout ngắn để không giữ khóa kéo dài.

## Giữ ghế

1. Auth, CSRF, 1–8 unique seat IDs, một showtime, key hợp lệ; lấy user từ claims. Canonical hash payload gồm operation/showtime/sorted seat IDs.
2. Claim idempotency row bằng unique (UserId,Operation,Key) trong transaction. Retry cùng key/hash trả cùng kết quả đã commit, không gia hạn; cùng key khác payload → 409. Request đồng thời cùng key chờ kết quả unique, đọc lại sau khi giao dịch kia commit. Lỗi trước commit rollback cả claim; không để record Pending vĩnh viễn.
3. Khóa event, showtime và inventory như trên; kiểm tra suất Published, sales còn mở; đủ số dòng thuộc suất, chưa có ticket, chưa có hold còn hạn. Nếu một ghế không đạt, rollback toàn bộ, trả 409; không giữ một phần.
4. Tạo hold expiry = min(tDecision + 5 phút, SalesCloseAt), HoldItems bất biến, gắn ActiveHoldId. Hold cũ hết hạn giữ lại lịch sử; không sửa owner cũ, không xóa bừa cả nhóm ghế.
5. Lưu idempotency result và commit; trả 201 + holdId, expiresAt, serverNow và tổng tiền server. QR chưa liên quan bước này.

Không cần cron để tính đúng availability. Cleanup nếu thêm sau phải khóa cùng thứ tự và chỉ clear pointer khi **vẫn đúng holdId cũ**, không clear ghế vừa được người khác giữ.

## Xác nhận

1. Auth/CSRF; claim confirm key, kiểm tra owner trước khi trả thông tin. Khóa event, showtime, hold, tất cả inventory của HoldItems theo thứ tự.
2. Nếu Order với HoldId đã tồn tại và thuộc user → trả lại cùng Order; retry không được tạo đơn mới dù key khác. Nếu khác owner trả 404; không tiết lộ hold.
3. Đọc tDecision sau khóa; hold còn hạn, suất còn mở, tất cả pointer vẫn là hold này, chưa có ticket, tổng tính từ HoldItems. Thiếu một ghế hoặc hết hạn → rollback/409 với mã lỗi ổn định.
4. Insert Order + Ticket cho mỗi item, clear pointers, ghi result idempotency, commit. Tạo ảnh QR sau commit từ token ngẫu nhiên đã được lưu an toàn; QR render thất bại không rollback vé đã bán, có thể render lại.

Token: sinh đủ entropy bằng cryptographic RNG; chỉ hash token trong bảng Ticket. Để hiển thị lại QR cho chủ sở hữu, cần payload được bảo vệ bằng ASP.NET Data Protection (lưu ciphertext) hoặc payload có chữ ký gắn TicketId ngẫu nhiên. Chốt một phương án trong ADR Ticketing trước code; không đặt raw token vào log. QR không thay quyền đọc thông tin vé.

## Vì sao các interleaving được xử lý

| Tranh chấp | Kết quả theo giao thức |
|---|---|
| Hai request giữ một ghế | Request thứ hai chờ cùng inventory; sau commit nhìn thấy hold còn hạn và 409 |
| Confirm và reclaim tại expiry | Cùng inventory tuần tự hóa; confirm kiểm tra lại clock/pointer sau chờ; một bên thành công, bên kia conflict |
| Confirm hai lần | Lock hold + Order.HoldId UNIQUE; trả một order; Ticket inventory UNIQUE bảo vệ phụ |
| Refresh/multi-tab | GET đọc hold server; không mutation/không gia hạn; tab cũ confirm bị kiểm tra lại |
| Hai giỏ [A1,A2] và [A2,A1] | Khóa inventory theo cùng thứ tự; hạn chế deadlock; tất cả hoặc không |
| Exception giữa ghi Order và Tickets | Transaction rollback tất cả; retry cùng key an toàn |
| Hold sau khi đã bán | Kiểm tra Ticket dưới inventory lock → 409 |
| Admin sửa sơ đồ khi đang bán | Published không sửa cấu trúc; showtime lock phối hợp với booking; FK RESTRICT |

Deadlock/serialization/lock timeout vẫn có thể xảy ra do DB, admin hoặc thay đổi code. Retry bounded toàn transaction với cùng idempotency key cho lỗi được phân loại; không biến mọi lỗi thành 409. Commit không rõ kết quả do mất mạng → tra key/order bằng kết nối mới, không mù quáng tạo lại.

## Giới hạn

Không booking cancellation/refund/resale trong MVP; vì vậy unique ticket toàn đời theo inventory phù hợp. Khi bổ sung hủy vé phải xem lại uniqueness/status, không lén đổi thành unique riêng hai bảng. Rate limit chống chiếm ghế là backlog chất lượng, không thay transaction. PostgreSQL là điểm đồng bộ duy nhất; nhiều instance app vẫn phải dùng cùng DB. Chưa có số liệu throughput/latency.

Nguồn: https://www.postgresql.org/docs/17/explicit-locking.html ; https://www.postgresql.org/docs/17/functions-datetime.html ; https://www.postgresql.org/docs/17/transaction-iso.html .
