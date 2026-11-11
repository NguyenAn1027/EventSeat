# Tài khoản và phân quyền

Người dùng đăng ký, đăng nhập và đăng xuất qua biểu mẫu tiếng Việt. Đăng ký cấp role `User` trong cùng giao dịch với việc tạo tài khoản. Máy chủ kiểm tra CSRF và chỉ cho chuyển hướng nội bộ. Seed admin yêu cầu địa chỉ riêng và từ chối nâng quyền tài khoản User đã có.

Chính sách `AdminOnly` yêu cầu role `Admin`. xUnit kiểm tra chính sách với khách, User đã đăng ký và Admin tạo bằng seed. Bộ kiểm thử cũng kiểm tra thông báo tiếng Việt, đăng xuất, đăng nhập lại, URL quay lại và các trang Identity ngoài phạm vi demo.

Build Release đạt với 0 cảnh báo. Bộ kiểm thử đạt **27/27 xUnit** trên PostgreSQL 17.11, gồm 23 ca hồi quy Phase 0 và 4 ca về tài khoản và phân quyền. Để chạy lại, đặt `EVENTSEAT_TEST_ADMIN_CONNECTION` và `ConnectionStrings__DefaultConnection` trỏ tới cụm test riêng, rồi chạy `dotnet build EventSeat.slnx -c Release` và `dotnet test tests/EventSeat.Tests -c Release --no-build --logger trx`.
