# Mô hình dữ liệu EventSeat

Sơ đồ dùng tên bảng nghiệp vụ PostgreSQL. AspNetUsers đại diện cho tài khoản Identity. Các bảng role, claim và đăng nhập được lược bớt để làm rõ đường đi từ suất diễn đến vé.

```mermaid
erDiagram
  AspNetUsers ||--o{ SeatHolds : owns
  AspNetUsers ||--o{ Orders : places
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
  AspNetUsers ||--o{ IdempotencyRecords : retries
```

## Các ràng buộc chính

| Bảng | Dữ liệu và quy tắc |
|---|---|
| `AspNetUsers` | Identity quản lý tài khoản. Ứng dụng yêu cầu email duy nhất. |
| `Events` | Slug duy nhất. Trạng thái gồm `Draft`, `Published`, `SalesPaused` và `Archived`. |
| `Venues`, `Seats` | Trong một địa điểm, mã ghế và cặp tọa độ hàng, cột phải duy nhất. |
| `Showtimes` | Suất thuộc một sự kiện và một địa điểm. Hạn bán không được muộn hơn giờ diễn. |
| `ShowtimeSeats` | Mỗi cặp `(ShowtimeId, SeatId)` chỉ có một dòng. Mã ghế, tọa độ và giá được lưu theo suất. |
| `SeatHolds` | Gắn với người giữ và suất. Có thời gian tạo và hết hạn. Hủy sớm rút ngắn `ExpiresAt`. |
| `HoldItems` | Khóa gồm `HoldId` và `ShowtimeSeatId`. Mỗi dòng lưu giá tại thời điểm giữ. |
| `Orders` | `HoldId` duy nhất. Đơn có chủ sở hữu, thời điểm xác nhận, tổng tiền và trạng thái `Confirmed`. |
| `Tickets` | `ShowtimeSeatId` duy nhất. Khóa ngoại ghép tới đơn và chi tiết lượt giữ bảo đảm vé thuộc đúng đơn và đúng nhóm ghế. |
| `IdempotencyRecords` | Khóa gồm người dùng, thao tác và mã yêu cầu. Lưu dấu băm nội dung cùng ID kết quả để xử lý khi gửi lại. |

## Vì sao cần cả Seats và ShowtimeSeats?

A1 là một vị trí vật lý trong hội trường. Hai suất diễn cùng hội trường có thể bán A1 với giá khác nhau. Bảng `Seats` định danh vị trí, còn `ShowtimeSeats` lưu giá và liên kết đến lượt giữ của từng suất. Khi gửi yêu cầu đặt vé, trình duyệt dùng `ShowtimeSeats.Id`.

Hai khóa ngoại ghép qua `VenueId` buộc ghế vật lý và suất diễn phải cùng địa điểm. Các khóa ngoại qua `ShowtimeId` giữ cho lượt giữ và ghế thuộc cùng suất. Sự kiện có giao dịch được lưu trữ để duy trì lịch sử đơn và vé.

## Trạng thái ghế

```mermaid
stateDiagram-v2
  [*] --> Available
  Available --> Held: Giữ thành công
  Held --> Available: ExpiresAt nhỏ hơn hoặc bằng dbNow
  Held --> Booked: Xác nhận thành công
  Held --> Available: Chủ hủy trước khi xác nhận
  Booked --> [*]
```

Máy chủ suy ra trạng thái từ vé, con trỏ giữ ghế và giờ PostgreSQL. Khi hết hạn, ghế có thể được giữ lại ngay cả khi chưa có tác vụ dọn dữ liệu. Đồng hồ trên trình duyệt chỉ phục vụ hiển thị.

## Kiểm soát vé

Migration `AddTicketCheckedInAt` bổ sung `Tickets.CheckedInAt`. Giá trị `NULL` nghĩa là vé chưa dùng. Lần check-in đầu ghi thời gian của PostgreSQL. Việc sử dụng vé không thay đổi trạng thái bán của ghế hay tổng tiền của đơn.

Đối chiếu [các migration](../src/EventSeat.Web/Data/Migrations) và [quy tắc xác nhận vé](adr/003-ticketing-qr.md).
