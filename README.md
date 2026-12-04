# MiniDepartmentEmployeeMvc

## Khởi tạo Identity ở máy local

Trong thư mục dự án, thiết lập mật khẩu Admin trước lần chạy đầu. Không đưa mật khẩu vào mã nguồn hoặc Git:

```powershell
dotnet ef database update
$password = Read-Host "Mật khẩu Admin (chữ hoa, chữ thường, số và ký tự đặc biệt)" -AsSecureString
$plain = [System.Net.NetworkCredential]::new('', $password).Password
@{ 'DefaultAdmin:Password' = $plain } | ConvertTo-Json -Compress | dotnet user-secrets set
Remove-Variable plain, password
dotnet run
```

Email Admin mặc định là `admin@example.com`; có thể đổi `DefaultAdmin:Email` trước lần khởi tạo đầu tiên. Hai role `Admin`, `User` và tài khoản Admin đã xác thực được tạo khi ứng dụng khởi động. Nếu Admin đã tồn tại nhưng không được xác thực hoặc không có role `Admin`, ứng dụng dừng và yêu cầu xử lý thủ công thay vì tự nâng quyền.

User Secrets nằm ngoài dự án nhưng không được mã hóa; chỉ dùng cho môi trường phát triển. Ở môi trường triển khai, dùng secret manager hoặc biến môi trường `DefaultAdmin__Password`, không ghi mật khẩu vào `appsettings.json`. Sau khi tài khoản được tạo, thay đổi secret không đổi mật khẩu tài khoản.

## Email xác thực và đặt lại mật khẩu

`App:BaseUrl` phải khớp địa chỉ người dùng truy cập; mặc định là `http://localhost:5021`. Khi triển khai phải đặt URL HTTPS công khai, ví dụ qua biến môi trường `App__BaseUrl`. Không dùng URL có đường dẫn, query hoặc fragment.

Cấu hình `Smtp:Host`, `Smtp:Port`, `Smtp:EnableSsl`, `Smtp:Username`, `Smtp:SenderEmail`, `Smtp:SenderName` và đặt `Smtp:Password` qua User Secrets hoặc secret manager. Khi chạy `Development` với `App:BaseUrl` trỏ về loopback và chưa cấu hình mật khẩu SMTP, link xác thực hoặc đặt lại mật khẩu được in ra Console/Output; không chia sẻ các link này. Ngoài trường hợp đó, cấu hình SMTP thiếu hoặc lỗi sẽ được báo rõ và không in link ra log.

Các trang quản lý Department và Employee chưa được bảo vệ bởi phân quyền động; chức năng này thuộc bước tiếp theo.

## Quản lý role

Đăng nhập bằng tài khoản có role `Admin` để quản lý role và gán/gỡ role người dùng. Không thể đổi tên hoặc xóa hai role mặc định `Admin`, `User`, hoặc gỡ `Admin` khỏi tài khoản Admin mặc định. Xóa một role khác sẽ gỡ role đó khỏi những người dùng liên quan.

Khi role của tài khoản thay đổi, các phiên đăng nhập hiện tại của tài khoản đó bị vô hiệu hóa và cần đăng nhập lại để nhận quyền mới.
