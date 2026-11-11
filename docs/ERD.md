# Mô hình dữ liệu

## Schema có trong gói Phase 0

Identity tables chuẩn; Events; Venues; Seats; Showtimes; ShowtimeSeats. ShowtimeSeats có mã ghế, tọa độ và giá snapshot, chưa có ActiveHoldId. Không có SeatHolds/Orders/Tickets trong Phase 0. Schema EF là PascalCase; tên bảng dưới đây dùng cùng cách đặt tên đó.

## Đích MVP — phần booking sẽ có migration riêng

```mermaid
erDiagram
  Users ||--o{ SeatHolds : owns
  Users ||--o{ Orders : places
  Events ||--o{ Showtimes : schedules
  Venues ||--o{ Seats : contains
  Venues ||--o{ Showtimes : hosts
  Showtimes ||--o{ ShowtimeSeats : inventories
  Seats ||--o{ ShowtimeSeats : snapshots
  Showtimes ||--o{ SeatHolds : scopes
  SeatHolds ||--|{ HoldItems : contains
  ShowtimeSeats ||--o{ HoldItems : history
  SeatHolds o|--o{ ShowtimeSeats : activePointer
  SeatHolds ||--o| Orders : converts
  Orders ||--|{ Tickets : issues
  ShowtimeSeats ||--o| Tickets : sells
  Users ||--o{ IdempotencyRecords : retries
```

| Entity | Khóa / trường quan trọng | Constraint / index |
|---|---|---|
| Users | Identity string PK, email, hash | Identity normalized username unique; RequireUniqueEmail trong service |
| Events | UUID PK, title/slug/category/status | UNIQUE slug; index status/category; giới hạn độ dài |
| Venues | UUID PK, name/address | Delete restricted khi có ghế/suất |
| Seats | UUID PK, VenueId FK, label,row,column | UNIQUE(venue,label), UNIQUE(venue,row,column), tọa độ >0 |
| Showtimes | UUID PK, EventId/VenueId FK, starts/salesClose UTC | Index(event,starts); salesClose <= starts; cấu trúc immutable khi Published |
| ShowtimeSeats | UUID PK, VenueId, ShowtimeId/SeatId FK, label,row,column,price | UNIQUE(showtime,seat), UNIQUE(showtime,label/position); price numeric(12,0)>=0 |
| SeatHolds (planned) | UUID PK, user/showtime FK, expires/created UTC | Index(user,expires), index expires; immutable owner/expiry/items |
| HoldItems (planned) | Composite PK(hold,inventory), price snapshot | FK hold/inventory; cùng showtime bằng validation + composite FK ở migration booking |
| Orders (planned) | UUID PK, user/hold FK, total, confirmedAt | UNIQUE hold; total>=0; index(user,confirmedAt); chỉ confirmed trong MVP |
| Tickets (planned) | UUID PK, inventory/order FK, hash/ciphertext QR | UNIQUE inventory, UNIQUE token hash; index order |
| IdempotencyRecords (planned) | PK hoặc UNIQUE(user,operation,key), requestHash/resultId | Key giới hạn chiều dài; result cùng transaction; retention policy trước cleanup |

Mỗi FK nghiệp vụ mặc định RESTRICT, không cascade xóa vé khi xóa sự kiện. Archive thay vì xóa khi đã có dữ liệu phụ thuộc. Không hard delete User đã có đơn; chính sách ẩn danh/xóa tài khoản cần xem xét trước khi cho self-delete.

Migration thứ hai thêm ShowtimeSeats.VenueId và hai composite FK (ShowtimeId,VenueId) → Showtimes(Id,VenueId), (SeatId,VenueId) → Seats(Id,VenueId). Database chặn ghế khác địa điểm ngay cả khi ghi trực tiếp. Migration backfill từ showtime cho dữ liệu cũ, không xóa/reseed inventory; dữ liệu cũ không nhất quán khiến migration rollback. VenueId tham gia alternate key của Seat và Showtime: coi địa điểm đã gán là bất biến; nếu chọn nhầm địa điểm ở Draft, tạo lại suất/ghế và inventory thay vì đổi khóa trên entity đang được theo dõi. Ngày/giờ và các thông tin khác của Draft vẫn có thể chỉnh theo quy tắc Admin. Cross-showtime constraints cho HoldItems vẫn thuộc migration booking sau này.

## Trạng thái ghế dự kiến · Phase 2–3

```mermaid
stateDiagram-v2
  [*] --> Available
  Available --> Held: Hold dưới inventory lock
  Held --> Available: ExpiresAt nhỏ hơn hoặc bằng dbNow
  Held --> Booked: Confirm hợp lệ và commit
  Available --> Held: Reclaim hold đã hết hạn
  Booked --> [*]
```

Available/Held/Booked là projection; transition hết hạn không cần UPDATE đúng một thời điểm. Booked không quay lại Available trong MVP. DB clock dùng timestamptz/UTC; countdown không làm thay đổi dữ liệu.
