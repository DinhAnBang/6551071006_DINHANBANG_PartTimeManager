# PartTimeManager

> Ứng dụng desktop hỗ trợ quản lý nhân viên làm việc bán thời gian, ca làm, chấm công và tiền công.

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4)
![Avalonia UI](https://img.shields.io/badge/UI-Avalonia-8B5CF6)
![SQLite](https://img.shields.io/badge/Database-SQLite-003B57)

## Thông tin sinh viên

| Mục | Thông tin |
|---|---|
| Họ và tên | Đinh An Bằng |
| MSSV | 6551071006 |
| Môn học | Lập trình trực quan |
| Đề tài | PartTimeManager — Ứng dụng quản lý nhân viên part-time |

## Giới thiệu

PartTimeManager là ứng dụng desktop viết bằng C# và Avalonia UI, dành cho đơn vị có nhân viên làm việc theo ca. Ứng dụng cung cấp hai khu vực sử dụng: Quản trị viên để quản lý dữ liệu và Nhân viên để xem lịch, chấm công, theo dõi tiền công và cập nhật hồ sơ. Dữ liệu được lưu cục bộ bằng SQLite.

## Chức năng chính

1. **Đăng nhập và tài khoản:** đăng nhập theo vai trò quản trị viên/nhân viên; xem, cập nhật hồ sơ cá nhân và đổi mật khẩu.
2. **Quản lý nhân viên:** xem, tìm kiếm, thêm, sửa và xóa hồ sơ nhân viên.
3. **Quản lý ca và lịch làm:** tạo/sửa/xóa ca, phân ca cho nhân viên và tra cứu lịch làm việc.
4. **Chấm công:** nhân viên chấm công vào/ra; quản trị viên theo dõi và điều chỉnh bản ghi chấm công.
5. **Tiền công:** tính tiền công theo dữ liệu ca đã hoàn thành, xem chi tiết và ghi nhận trạng thái thanh toán.

## Công nghệ sử dụng

- C# / .NET 8
- Avalonia UI 12
- SQLite với `Microsoft.Data.Sqlite`
- XAML cho giao diện

## Yêu cầu môi trường

- .NET 8 SDK
- Windows x64 để chạy bản desktop Windows

## Chạy ứng dụng từ source

Clone repository và mở terminal tại thư mục gốc:

```powershell
git clone https://github.com/DinhAnBang/6551071006_DINHANBANG_PartTimeManager.git
cd 6551071006_DINHANBANG_PartTimeManager
dotnet restore PartTimeManager/PartTimeManager.csproj
dotnet run --project PartTimeManager/PartTimeManager.csproj
```

Ứng dụng khởi tạo cơ sở dữ liệu SQLite `PartTimeManager.db` khi khởi động lần đầu.

## Build và đóng gói Windows

Build bản Release:

```powershell
dotnet build PartTimeManager/PartTimeManager.csproj -c Release
```

Publish bản Windows x64 tự chứa runtime:

```powershell
dotnet publish PartTimeManager/PartTimeManager.csproj -c Release -r win-x64 --self-contained true
```

Thư mục publish mặc định:

```text
PartTimeManager/bin/Release/net8.0/win-x64/publish/
```

Nén nội dung thư mục `publish` thành file ZIP để phân phối. Sau khi tạo GitHub Release hoặc tải file lên Google Drive, cập nhật liên kết ở mục **Bản phát hành** bên dưới.

## Tài khoản demo

Các tài khoản mặc định được tạo khi ứng dụng khởi tạo dữ liệu:

| Vai trò | Tên đăng nhập | Mật khẩu |
|---|---|---|
| Quản trị viên | `admin` | `admin123` |
| Nhân viên demo 1 — có ca hôm nay để thử chấm công | `employee` | `employee123` |
| Nhân viên demo 2 | `demo02` | `demo123` |
| Nhân viên demo 3 | `demo03` | `demo123` |
| Nhân viên demo 4 | `demo04` | `demo123` |
| Nhân viên demo 5 | `demo05` | `demo123` |

> **Lưu ý dữ liệu demo và bảo mật:** Ứng dụng tự tạo các tài khoản, ca làm, phân công, chấm công mẫu và bảng lương mẫu khi khởi tạo SQLite. Các tài khoản/mật khẩu trên chỉ phục vụ demo; không dùng với dữ liệu thật. Hãy đổi hoặc loại bỏ thông tin mặc định trước khi triển khai cho người dùng thực tế. Mật khẩu được lưu dưới dạng hash trong SQLite.


## Ảnh giao diện

Chưa đính kèm ảnh chụp màn hình trong repository. Sau khi chụp ứng dụng đang chạy, thêm ảnh vào `docs/images/main-window.png` rồi bỏ comment ở dòng dưới:

<!-- ![Màn hình chính PartTimeManager](docs/images/main-window.png) -->

## Video demo

Chưa cập nhật. Sau khi tải video demo 3–5 phút lên YouTube hoặc Google Drive, thay nội dung sau bằng liên kết có quyền xem:

```text
LINK_VIDEO_DEMO
```

## Bản phát hành

Chưa cập nhật. Sau khi phát hành file ZIP trên GitHub Releases hoặc Google Drive, thay nội dung sau bằng liên kết tải xuống:

```text
LINK_BAN_PHAT_HANH
```

## Repository

[DinhAnBang/6551071006_DINHANBANG_PartTimeManager](https://github.com/DinhAnBang/6551071006_DINHANBANG_PartTimeManager)
