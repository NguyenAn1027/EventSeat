# Phân tích nghiệp vụ EventSeat

## 1. Ca sử dụng

Sơ đồ biểu diễn các tác nhân và chức năng bằng Mermaid. Khách có thể xem sơ đồ trước khi đăng nhập. Tài khoản mua vé và tài khoản quản trị có quyền riêng.

```mermaid
flowchart LR
    Guest[Khách truy cập]
    User[Người mua vé]
    Admin[Quản trị viên]
    subgraph EventSeat
        Find([Tìm sự kiện và xem sơ đồ])
        Login([Đăng ký hoặc đăng nhập])
        Hold([Giữ và trả ghế])
        Buy([Xác nhận đơn])
        Ticket([Xem và sao chép vé QR])
        Plan([Tạo sự kiện và suất diễn])
        Map([Thiết kế sơ đồ và giá])
        Publish([Công bố hoặc lưu trữ])
        Gate([Chọn suất và soát vé])
        Reports([Xem doanh thu và xuất đơn])
        Lab([Kiểm thử tranh ghế])
    end
    Guest --> Find
    Guest --> Login
    User --> Find
    User --> Hold
    User --> Buy
    User --> Ticket
    Admin --> Plan
    Admin --> Map
    Admin --> Publish
    Admin --> Gate
    Admin --> Reports
    Admin --> Lab
```

## 2. Giữ ghế và xác nhận đơn

```mermaid
sequenceDiagram
    actor U as Người mua
    participant UI as Sơ đồ ghế
    participant API as HoldsController
    participant DB as PostgreSQL
    U->>UI: Chọn ghế và bấm Giữ ghế
    UI->>API: POST /api/holds + khóa yêu cầu
    API->>DB: Mở giao dịch và ghi nhận khóa yêu cầu
    API->>DB: Khóa sự kiện, suất, ghế theo ID và hạn mức tài khoản
    API->>DB: Đọc giờ, kiểm tra ghế và tổng đang giữ
    alt Đã hết chỗ hoặc vượt 8 ghế
        DB-->>API: Hủy toàn bộ giao dịch
        API-->>UI: 409 và mã lỗi
    else Đủ điều kiện
        API->>DB: Lưu giá, hạn giữ và con trỏ ghế rồi commit
        API-->>UI: 201 và thời hạn
        U->>UI: Xác nhận thanh toán mô phỏng
        UI->>API: POST xác nhận với khóa riêng
        API->>DB: Khóa và kiểm tra lại lượt giữ
        alt Hết hạn hoặc không còn hợp lệ
            API-->>UI: 409 và mã lỗi
        else Hợp lệ
            API->>DB: Ghi đơn, tạo vé, gỡ con trỏ và commit
            API-->>UI: 201 và địa chỉ đơn hàng
        end
    end
```

Khi gửi lại yêu cầu xác nhận đã thành công, máy chủ trả đơn cũ. Xem [hợp đồng API](API.md) và [quy tắc xử lý lặp](adr/002-seat-concurrency.md).

## 3. Hai giao dịch tranh ghế

```mermaid
sequenceDiagram
    participant A as Giao dịch A
    participant DB as PostgreSQL
    participant B as Giao dịch B
    A->>DB: Khóa ghế B3
    B->>DB: Yêu cầu cùng B3
    Note over DB,B: B chờ giao dịch A
    A->>DB: Tạo lượt giữ rồi commit
    DB-->>B: B đọc được con trỏ mới
    B->>DB: Kiểm tra hạn và rollback
    Note over B: SEAT_UNAVAILABLE
```

Nếu hai yêu cầu cùng tài khoản chọn hai nhóm ghế khác nhau, khóa dòng ghế chưa đủ. Khóa giao dịch theo tài khoản và suất buộc hai yêu cầu lần lượt đếm số ghế còn hiệu lực. Khi mỗi nhóm có 5 ghế, chỉ một nhóm được giữ.

## 4. Đồng bộ SignalR

```mermaid
sequenceDiagram
    participant A as Trình duyệt A
    participant Web as EventSeat
    participant Hub as SeatHub
    participant B as Trình duyệt B
    B->>Hub: Watch(showtimeId)
    A->>Web: Giữ, trả hoặc xác nhận
    Web->>Web: Commit giao dịch
    Web->>Hub: Thông báo theo nhóm suất
    Hub-->>B: SeatsChanged(showtimeId)
    B->>Web: Tải sơ đồ và lượt giữ của mình
    Web-->>B: Trạng thái mới
    opt Kết nối lại
        B->>Hub: Đăng ký lại suất đang xem
        B->>Web: Đồng bộ ngay
    end
```

Trình duyệt đối chiếu lại sau mỗi 4 giây khi tab đang hiển thị, kể cả lúc không có thông báo hết hạn. Hub chỉ phát ID suất.

## 5. Soát vé tại cửa

```mermaid
sequenceDiagram
    actor Admin as Nhân viên quản trị
    participant Gate as Cổng đã chọn suất
    participant API as AdminCheckInController
    participant DB as PostgreSQL
    Admin->>Gate: Chọn suất, quét QR hoặc dán mã
    Gate->>API: POST mã và ID suất
    API->>API: Kiểm tra quyền, suất công bố và chữ ký
    alt Mã sai
        API-->>Gate: Từ chối
    else Mã đã xác thực
        API->>DB: UPDATE nếu đúng suất, đúng giờ và chưa dùng
        DB-->>API: Số dòng được cập nhật
        API->>DB: Đọc thông tin vé và trạng thái
        API-->>Gate: Cho vào hoặc giải thích lý do từ chối
    end
    Gate-->>Admin: Kết quả, bộ đếm và lịch sử của suất
```

Xem [quy tắc QR](adr/003-ticketing-qr.md) và [mô hình dữ liệu](ERD.md).
