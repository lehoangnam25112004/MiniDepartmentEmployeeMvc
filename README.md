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

Để nhận email thử nghiệm tại một hộp thư duy nhất, đặt `EmailSettings:TestRedirectEmail` trong `appsettings.Development.json` hoặc User Secrets, ví dụ `dotnet user-secrets set "EmailSettings:TestRedirectEmail" "test@example.com"`. Khi SMTP đã được cấu hình và môi trường là `Development`, email xác thực và đặt lại mật khẩu được gửi tới địa chỉ này, nhưng link vẫn thuộc tài khoản đã thao tác. Log ghi địa chỉ gốc và địa chỉ nhận chuyển hướng. Nếu giá trị rỗng hoặc không hợp lệ, email được gửi tới địa chỉ gốc; giá trị không hợp lệ được cảnh báo. Ngoài `Development`, cấu hình chuyển hướng luôn bị bỏ qua.

## Quản lý role

Đăng nhập bằng tài khoản có role `Admin` để quản lý role và gán/gỡ role người dùng. Không thể đổi tên hoặc xóa hai role mặc định `Admin`, `User`, hoặc gỡ `Admin` khỏi tài khoản Admin mặc định. Xóa một role khác sẽ gỡ role đó khỏi những người dùng liên quan.

Khi role của tài khoản thay đổi, các phiên đăng nhập hiện tại của tài khoản đó bị vô hiệu hóa và cần đăng nhập lại để nhận quyền mới.

## Phân quyền theo action

Chạy `dotnet ef database update` trước khi khởi động phiên bản này. Đăng nhập Admin, mở **Phân quyền**, chọn role, tìm action và lưu quyền của từng trang. Danh sách được lấy từ các MVC controller/action; các phương thức GET/POST cùng tên action dùng chung một quyền. Những thay đổi có hiệu lực ngay trên request tiếp theo, không cần đăng nhập lại.

Để dùng đầy đủ một trang CRUD AJAX, cần cấp cả `Index`, `List` và các action thao tác mong muốn (`Create`, `Details`, `Edit`, `Delete`); các quyền này độc lập với nhau.

Lần đầu khởi tạo, Admin được cấp quyền cho các action được bảo vệ; các role khác mặc định không có quyền. Action mới xuất hiện sau lần khởi tạo cũng mặc định bị từ chối cho đến khi được cấp quyền. Các action quản lý role, role người dùng và phân quyền chỉ dành cho Admin và không thể thay đổi trên giao diện; quyền Admin cho chúng được đảm bảo khi khởi động để tránh tự khóa.

Trang chủ và các luồng đăng ký, đăng nhập, xác thực email, đặt lại mật khẩu, trang báo lỗi/từ chối truy cập là công khai; đăng xuất yêu cầu đăng nhập. Các action này được đánh dấu riêng, không áp dụng ma trận role. Khi xóa role tự tạo, quyền của role đó cũng bị xóa theo khóa ngoại. Điều hướng trang hoặc đổi bộ lọc trước khi lưu sẽ bỏ các thay đổi chưa lưu.

## Import Excel

Trong **Phân quyền**, cấp các action `ExcelImport/Index`, `Preview`, `Template`, `Confirm` cho role cần dùng; action mới mặc định chưa được cấp, kể cả cho Admin. Quyền `Confirm` cho phép ghi hoặc thay toàn bộ dữ liệu của bảng được chọn, nên chỉ cấp cho người đáng tin cậy.

Chọn `Departments` hoặc `Employees`, tải file mẫu và nhập dữ liệu vào worksheet duy nhất. Cột theo thứ tự: `Name` cho phòng ban; `Name`, `DepartmentId` cho nhân viên. `Name` là văn bản bắt buộc, tối đa 100 ký tự; `DepartmentId` là số nguyên dương tham chiếu phòng ban hiện có. Không nhập ID tự sinh, không dùng công thức. File `.xlsx` tối đa 2 MB, nội dung giải nén 20 MB và 1.000 dòng dữ liệu.

Xem trước không ghi vào DB. Mọi dòng phải hợp lệ trước khi chọn **Ghi bổ sung** hoặc **Ghi đè** và xác nhận trong modal. Ghi đè thay toàn bộ bảng đã chọn; không thể ghi đè phòng ban khi còn nhân viên tham chiếu. Các ràng buộc được kiểm tra lại và thay đổi được thực hiện trong một transaction. Bản xem trước chỉ dùng một lần, thuộc tài khoản tạo, hết hạn sau 15 phút và mất khi ứng dụng khởi động lại. Nếu mất kết nối khi xác nhận, kiểm tra dữ liệu trước khi thử lại.

Chỉ hai bảng nghiệp vụ hiện tại được phép import. Các bảng Identity và bảng hạ tầng phân quyền không nằm trong danh sách; khi bổ sung bảng nghiệp vụ cần mở rộng danh sách và xử lý kiểm tra tương ứng.
