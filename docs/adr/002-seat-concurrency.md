# ADR-002 · Giữ ghế và xác nhận đơn đồng thời

**Quyết định đã áp dụng.** Mỗi ghế của một suất có một dòng `ShowtimeSeats` được tạo trước khi mở bán. Mọi yêu cầu tranh cùng ghế đều có thể khóa dòng này, kể cả khi chưa ai từng giữ ghế.

## Trạng thái được suy ra như thế nào?

1. Có vé gắn với ghế của suất → `Booked`.
2. Chưa có vé và `ActiveHoldId` trỏ tới lượt giữ có `ExpiresAt > dbNow` → `Held`.
3. Các trường hợp còn lại → `Available`.

Một con trỏ còn lưu sau khi hết hạn không khiến ghế bị giữ vĩnh viễn. Giao dịch tiếp theo có thể nhận lại ghế. Trình duyệt dùng thông tin chủ lượt giữ để hiển thị “Tôi đang giữ”.

Hai yêu cầu có thể chọn các nhóm ghế rời nhau. Vì vậy thao tác tạo giữ dùng thêm một khóa giao dịch trên cặp tài khoản và suất. Sau khi nhận khóa, câu lệnh mới đếm các ghế tài khoản đã mua hoặc đang giữ còn hạn. Nếu cộng nhóm mới vượt hạn mức sự kiện, giao dịch trả `409 HOLD_LIMIT_EXCEEDED`. Ghế đã trả hoặc hết hạn mà chưa mua không chiếm hạn mức.

## Khi hai người cùng chọn ghế A1

```mermaid
sequenceDiagram
    participant A as Người A
    participant DB as PostgreSQL
    participant B as Người B
    A->>DB: Khóa dòng A1 để giữ
    B->>DB: Yêu cầu khóa cùng dòng A1
    Note over B,DB: B chờ A kết thúc giao dịch
    A->>DB: Ghi lượt giữ và ActiveHoldId, commit
    DB-->>A: Giữ thành công (201)
    DB-->>B: Đọc lại A1 đã có lượt giữ còn hạn
    Note over B,DB: Từ chối toàn bộ nhóm ghế của B (409)
```

Ví dụ giả định A lấy khóa trước và hoàn tất giao dịch. Nếu A rollback, B có thể giữ ghế khi các điều kiện còn lại đều hợp lệ.

## Thứ tự xử lý

| Thao tác | Các bước trong giao dịch |
|---|---|
| Tạo lượt giữ | Khóa chia sẻ sự kiện và suất bằng `FOR SHARE`. Khóa các dòng ghế bằng `ORDER BY "Id" FOR UPDATE`. Lấy khóa giao dịch `pg_advisory_xact_lock` theo tài khoản và suất. Đọc `clock_timestamp()` sau khi có khóa, kiểm tra trạng thái bán, vé và số ghế đang giữ. Ghi `SeatHolds`, `HoldItems`, giá và con trỏ ghế. |
| Xác nhận | Khóa sự kiện, suất, lượt giữ rồi danh sách ghế. Nếu đã có đơn của chủ lượt giữ, trả lại kết quả đó. Khi tạo đơn mới, kiểm tra hạn và từng con trỏ, cộng giá từ `HoldItems`, ghi đơn, phát vé và xóa con trỏ trong cùng giao dịch. |
| Hủy giữ | Khóa lượt giữ, kiểm tra chủ sở hữu và từ chối nếu đã có đơn. Chỉ xóa con trỏ còn trỏ tới lượt đó. Rút hạn về thời điểm hiện tại nếu lượt giữ còn hiệu lực. |

Mỗi sự kiện có hạn mức 2, 4, 6 hoặc 8 ghế (mặc định 4) cho mỗi tài khoản trên từng suất. Sau khi khóa, một truy vấn đếm ghế đang giữ còn hạn hoặc đã mua. Chỉ nhận cả nhóm nếu tổng mới trong hạn mức. Giảm hạn mức không thu hồi vé hoặc lượt giữ trước đó. Thứ tự khóa thống nhất giảm khả năng hai giao dịch chờ nhau khi người dùng chọn ghế theo thứ tự khác nhau. Hạn giữ bằng `min(thời điểm quyết định + 10 phút, SalesCloseAt)`.

## Gửi lại sau khi mất kết nối

`BookingTransaction` dùng mức cô lập `ReadCommitted`. Với thao tác tạo và xác nhận, bản ghi chống xử lý lặp có khóa gồm tài khoản, loại thao tác và `Idempotency-Key`. Máy chủ lưu dấu băm của yêu cầu và ID kết quả cùng giao dịch. Danh sách ghế được sắp trước khi tính dấu băm.

- Cùng khóa và cùng nội dung trả lại kết quả cũ. Gửi lại lượt giữ đã hết hạn không gia hạn ghế.
- Cùng khóa nhưng thay nội dung trả `409 IDEMPOTENCY_PAYLOAD_MISMATCH`.
- Xác nhận cùng một lượt giữ bằng khóa mới vẫn trả đơn đã có. `Orders.HoldId` và `Tickets.ShowtimeSeatId` có ràng buộc duy nhất.
- Giao dịch tạo và xác nhận đặt giới hạn chờ khóa 2 giây, giới hạn câu lệnh 6 giây và tối đa 3 lần thử cho lỗi có thể thử lại.

## Thay đổi trạng thái sự kiện

Giữ và xác nhận lấy khóa FOR SHARE trên sự kiện. Lệnh tạm ngừng, mở bán lại và lưu trữ lấy FOR UPDATE. Nếu lưu trữ hoàn tất trước, yêu cầu giữ mới thấy sự kiện đã ẩn. Nếu giữ hoàn tất trước, lệnh lưu trữ phải kiểm tra lại lượt giữ và vé dưới khóa. Tạm ngừng chỉ chặn giữ mới. Hạn giữ và điều kiện xác nhận vẫn áp dụng như cũ.

## Giới hạn và kiểm tra

Ràng buộc duy nhất ngăn phát hai vé cùng ghế. Để bảo đảm ghế đã bán cũng không còn lượt giữ hiện hành, mọi đường ghi phải tuân thủ quy tắc cập nhật con trỏ. [Kiểm tra SQL](../../tests/stress_holds_audit.sql) và [kế hoạch kiểm thử](../TEST_PLAN.md) đối chiếu các điều kiện này.

Mã nguồn gồm [BookingTransaction](../../src/EventSeat.Web/Modules/Booking/BookingTransaction.cs), [HoldService](../../src/EventSeat.Web/Modules/Booking/HoldService.cs) và [ConfirmService](../../src/EventSeat.Web/Modules/Booking/ConfirmService.cs).
