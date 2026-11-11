# ADR-001 — Stack và kiến trúc

Ngày: 10/11/2026. Trạng thái: chọn làm baseline kỹ thuật; IDE hai thành viên và hosting cần xác minh.

## Quyết định

Dùng .NET 10 LTS, ASP.NET Core MVC, Razor, C#, PostgreSQL 17, EF Core 10/Npgsql 10, Identity, Bootstrap 5, Fetch. Một web process và một database; tổ chức module Catalog, Booking, Ticketing, Administration trong một web project, phần shared persistence rõ ràng. Tests là project riêng. Chưa dùng MediatR, generic repository, event bus hay nhiều assembly chỉ để đủ tầng.

Nền tảng được chọn là .NET 10 LTS. Đối chiếu phiên bản SDK được pin với bảng tương thích Visual Studio của Microsoft khi cài đặt. Có thể dùng VS Code hoặc Cursor với .NET CLI. Visual Studio 2019 trong đề cương 2023 là công cụ tham khảo.

PostgreSQL 17 là lựa chọn bảo thủ cho đồ án, không tuyên bố là major mới nhất. Không dùng tính năng riêng PG18 để giảm điều kiện host. Container .NET 10 + PG17, database có persistent volume; production cần HTTPS, secrets, backup, healthcheck và migration một lần trước rollout. Chưa chọn nhà cung cấp hay mua hosting.

## So sánh

| Phương án | Lợi ích | Chi phí / quyết định |
|---|---|---|
| MVC + Razor + JS | Một solution, auth cookie cùng origin, dễ giải thích request, đủ AJAX/seat map | Chọn; JS tương tác ghế vẫn cần viết cẩn thận |
| React + API riêng | Tách UI độc lập, ecosystem component lớn | Thêm build/auth/API state/CORS; chưa có lợi ích đủ lớn với MVP |
| Microservices | Deploy module độc lập | Transaction xuyên dịch vụ không phù hợp 2 SV; loại |
| Modular monolith | Module có trách nhiệm, dùng transaction cùng DB | Kỷ luật tránh controller truy cập dữ liệu booking tùy ý; chọn |
| SQL Server | Tích hợp .NET tốt | PostgreSQL đáp ứng lock/transaction, dễ chạy container đa nền tảng; giữ PG |

## Package và môi trường

Giữ major ASP.NET/EF/Npgsql tương thích 10; pin phiên bản cụ thể trong csproj, kiểm tra restore/build và audit trước merge. global.json cho SDK 10, không dùng preview. Docker image major là cấu hình phát triển; trước deploy đóng băng digest/patch đã chạy smoke. Tests dùng xUnit; Playwright chỉ thêm khi có flow browser thực.

Kết quả đã kiểm chứng trên gói Phase 0 được ghi riêng. [Trạng thái bàn giao](../PROJECT_STATE.md).

## Hệ quả và câu hỏi vấn đáp

Controller kiểm tra input/HTTP/auth; service giữ nghiệp vụ; EF/SQL làm persistence; View chỉ render. Modular monolith là cách tổ chức module, MVC là mẫu presentation, không phải hai kiến trúc loại trừ nhau. EF không tự loại bỏ race condition; ADR-002 định nghĩa giao thức khóa rõ ràng.

Nguồn đối chiếu:
- https://dotnet.microsoft.com/en-us/platform/support/policy
- https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs
- https://www.npgsql.org/efcore/release-notes/10.0.html
- https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL/10.0.3
- https://www.postgresql.org/docs/17/explicit-locking.html
