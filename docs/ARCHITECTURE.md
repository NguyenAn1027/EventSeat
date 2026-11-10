# Kiến trúc và luồng dữ liệu

Catalog và Identity có trong gói Phase 0. Các đường nét đứt biểu diễn Booking, Ticketing và Administration dự kiến cho các phase sau. [Kiến trúc nền tảng](adr/001-stack-and-architecture.md) và [giao thức khóa dự kiến](adr/002-seat-concurrency.md).

```mermaid
flowchart TD
  Browser[Trình duyệt] -->|HTTP và Fetch| Web[ASP.NET Core MVC]
  Web --> Catalog[Catalog]
  Web --> Identity[Identity]
  Web -.-> Booking[Booking và Ticketing]
  Web -.-> Admin[Administration]
  Catalog --> Data[EF Core và SQL tham số]
  Identity --> Data
  Booking -.-> Data
  Admin -.-> Data
  Data --> Pg[(PostgreSQL)]
```

Presentation gồm Controllers, Razor Views, static CSS/JS. CatalogService đọc DB; ApplicationDbContext tập trung mapping/migrations. BookingService tương lai sở hữu transaction; Admin không tự cập nhật inventory đã mở bán. Một database, một đơn vị deploy; không tách auth thành service riêng.

## Giữ ghế — thiết kế Phase 2

```mermaid
sequenceDiagram
  participant C as Trình duyệt
  participant S as Booking service
  participant D as PostgreSQL
  C->>S: POST hold, seatIds, key, CSRF
  S->>D: BEGIN và claim idempotency
  S->>D: Khóa Event, Showtime, rồi inventory theo thứ tự UUID trong DB
  S->>D: Đọc clock sau khóa, kiểm tra vé và hold
  alt Có ghế không hợp lệ
    S->>D: ROLLBACK
    S-->>C: 409 và mã xung đột
  else Tất cả hợp lệ
    S->>D: Tạo hold/items, cập nhật pointers, COMMIT
    S-->>C: 201, holdId, expiresAt, serverNow
  end
```

## Hết hạn và tranh chấp xác nhận · Thiết kế Phase 2–3

```mermaid
sequenceDiagram
  participant A as Khách A
  participant S as Booking service
  participant D as PostgreSQL
  participant B as Khách B
  A->>S: Confirm hold A
  B->>S: Hold ghế A vừa hết hạn
  S->>D: Hai transaction cùng khóa inventory
  Note over S,D: Request chờ phải đọc lại thời gian và pointer sau khóa
  alt B reclaim trước
    D-->>S: Pointer thuộc hold B
    S-->>A: 409 hold không còn hợp lệ
    S-->>B: 201 hold B
  else A confirm hợp lệ trước
    D-->>S: Ticket đã tồn tại sau commit A
    S-->>A: Order đã xác nhận
    S-->>B: 409 ghế đã bán
  end
```

## Xác nhận trong một transaction · Thiết kế Phase 3

```mermaid
sequenceDiagram
  participant C as Trình duyệt
  participant S as Booking service
  participant D as PostgreSQL
  C->>S: POST confirm, holdId, key, CSRF
  S->>D: BEGIN, claim key, khóa Event, Showtime và SeatHold
  S->>D: Khóa inventory theo HoldItems
  alt Đã có đơn của hold và đúng chủ
    S->>D: Lưu kết quả replay, COMMIT
    S-->>C: Cùng orderId
  else Chưa có đơn
    S->>D: Kiểm tra owner, clock, pointer, giá
    S->>D: Insert order/tickets, clear pointers, COMMIT
    S-->>C: Order mới; QR render sau commit
  end
```

Nhánh lỗi validation/expiry/ownership rollback và trả lỗi theo API.md. Polling chỉ đọc; không cleanup bằng thao tác GET. Countdown dùng expiresAt/serverNow để bù lệch đồng hồ; browser quyết định hiển thị, server quyết định có được confirm.
