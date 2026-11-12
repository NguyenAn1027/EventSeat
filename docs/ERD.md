# Mô hình dữ liệu

## Schema có trong gói Phase 0

Identity tables chuẩn; Events; Venues; Seats; Showtimes; ShowtimeSeats. ShowtimeSeats có mã ghế, tọa độ và giá snapshot, chưa có ActiveHoldId. Không có SeatHolds/Orders/Tickets trong Phase 0. Schema EF là PascalCase; tên bảng dưới đây dùng cùng cách đặt tên đó.

## Schema booking qua mốc checkout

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
  HoldItems ||--o| Tickets : fulfills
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
| SeatHolds | UUID PK, user/showtime FK, expires/created UTC | Index(user,showtime,expires), index expires; immutable owner/expiry/items |
| HoldItems | Composite PK(hold,inventory), price snapshot | Hai FK ghép bảo đảm hold và inventory cùng showtime |
| Orders | UUID PK, user/hold FK, total numeric(13,0), confirmedAt UTC, status | UNIQUE hold; total >= 0; index(user,confirmedAt); CHECK status = Confirmed |
| Tickets | UUID ngẫu nhiên, inventory/order/hold FK | UNIQUE inventory; FK ghép (order,hold) tới Orders và (hold,inventory) tới HoldItems; index(order,hold) |
| IdempotencyRecords | PK(user,operation,key UUID), requestHash/resultId | `CreateHold` trỏ tới hold, `ConfirmHold` trỏ tới order; result cùng transaction |

Mỗi FK nghiệp vụ mặc định RESTRICT, không cascade xóa vé khi xóa sự kiện. Archive thay vì xóa khi đã có dữ liệu phụ thuộc. Không hard delete User đã có đơn; chính sách ẩn danh/xóa tài khoản cần xem xét trước khi cho self-delete.

Migration `EnforceInventoryVenue` thêm ShowtimeSeats.VenueId và hai FK ghép (ShowtimeId,VenueId) → Showtimes(Id,VenueId), (SeatId,VenueId) → Seats(Id,VenueId). Migration backfill từ showtime cho dữ liệu cũ. Dữ liệu lệch địa điểm làm migration rollback. VenueId tham gia alternate key của Seat và Showtime. Nếu chọn nhầm địa điểm ở Draft, tạo lại suất/ghế và inventory. Ngày/giờ và các thông tin khác của Draft vẫn chỉnh được theo quy tắc Admin. `AddSeatHolds` thêm ràng buộc cùng suất cho HoldItems và ActiveHoldId. `AddOrdersAndTickets` thêm hai bảng đơn và vé trên schema đó. [Định danh QR](adr/003-ticketing-qr.md) dùng TicketId.

## Trạng thái ghế · Phase 2–3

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
