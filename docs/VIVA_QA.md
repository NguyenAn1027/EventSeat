# Câu hỏi vấn đáp và hướng trả lời

Các câu về booking mô tả thiết kế ADR-002, chưa phải bằng chứng code Phase 0 đã làm được.

1. **MVC khác client-server?** Client-server phân chia nơi gửi/nhận request. MVC tổ chức Model, View, Controller ở ứng dụng server; JavaScript trên browser gọi controller bằng Fetch.
2. **Vì sao modular monolith?** Một DB/đơn vị deploy cho nhóm hai người, transaction đơn giản; module giữ trách nhiệm rõ. Không cần distributed transaction cho quy mô này.
3. **EF có tự chống trùng không?** Không. EF mapping/transaction hỗ trợ persistence, nhưng check-then-insert vẫn race nếu không lock/constraint. Chỉ ra UNIQUE inventory trong migration; booking cần lock protocol riêng.
4. **Hai UNIQUE ở holds/tickets đã đủ?** Chỉ bảo vệ từng bảng; không tuần tự hóa chuyển tiếp hold→ticket. Hai luồng phải khóa cùng inventory row.
5. **Tại sao không lock trong C#?** Lock trong một process không đồng bộ nhiều instance, không sống qua restart. PostgreSQL row lock dùng chung giữa các kết nối.
6. **Tại sao khóa dòng inventory cố định?** Dòng tồn tại cả lúc không có hold; lock dòng hold chưa tồn tại không bảo vệ được khoảng trống bằng row lock thông thường.
7. **Hold hết hạn cần cron?** Không để đảm bảo tính đúng; effective availability dựa clock/expiry và pointer. Cleanup chỉ tiết kiệm dữ liệu, phải không xóa nhầm hold mới.
8. **now() có vấn đề gì?** PostgreSQL now()/CURRENT_TIMESTAMP phản ánh đầu transaction. Request chờ khóa có thể dùng giờ cũ; đọc clock_timestamp sau đủ lock.
9. **Hai confirm giống nhau?** Key cùng user/operation/payload replay kết quả; UNIQUE Order.HoldId bảo vệ trường hợp key khác; owner được kiểm tra trước replay.
10. **Đặt 4 ghế, ghế cuối bận?** Rollback toàn bộ trong một transaction. Khóa theo thứ tự nhất quán để giảm deadlock.
11. **READ COMMITTED có đủ?** Đủ cho giao thức đã thiết kế nếu mọi mutation cùng khóa và đọc lại dữ liệu liên quan; isolation level một mình không thay invariant/constraint. Cần test interleaving thật.
12. **Xác thực khác phân quyền?** Xác thực biết ai; phân quyền biết được làm gì; ownership kiểm tra user có quyền trên đúng tài nguyên cụ thể.
13. **Validate client rồi sao còn server?** Client có thể bị bỏ qua bằng request tự viết; server kiểm tra dữ liệu/giá/owner/time. DB CHECK/FK/UNIQUE giữ cấu trúc cuối cùng.
14. **CSRF khác XSS/SQL injection?** CSRF lạm dụng cookie của người dùng; antiforgery cho mutation. XSS chèn script vào render; encode. SQL injection chèn cú pháp; dùng parameterization, không nối input vào SQL.
15. **50 request chứng minh điều gì?** Một kịch bản cạnh tranh đo thực nghiệm, không chứng minh mọi lỗi; cần cả expiry/retry/rollback/multi-seat. Báo số lỗi thật, kiểm tra DB để tránh pass rỗng.
16. **Vì sao không tin countdown?** Browser clock/tab throttling/network khiến nó lệch; server/DB kiểm tra tại quyết định dưới lock. Countdown chỉ hướng dẫn UX.
17. **Thanh toán giả lập có phải doanh thu thật?** Không. Dashboard phải ghi rõ giả lập, không tuyên bố đã tích hợp cổng thanh toán.
18. **Nếu ảnh QR lỗi sau commit?** Vé vẫn tồn tại, render lại. Không kéo việc tạo ảnh/gọi dịch vụ vào transaction đang khóa ghế.
19. **Nâng cấp hủy vé cần gì?** Xem lại inventory state, unique ticket hợp lệ, refund policy, lịch sử; hiện MVP không resale nên unique toàn đời theo inventory phù hợp.
20. **Hai người đóng góp thế nào?** Đưa PR/test/review thật; mỗi người giải thích được một module của người còn lại. Không dùng số commit làm bằng chứng duy nhất.
