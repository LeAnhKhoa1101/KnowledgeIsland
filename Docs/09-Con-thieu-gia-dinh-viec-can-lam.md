# 09 – Phần còn thiếu, giả định và việc bạn cần làm

## 1. Việc bạn cần làm (cần quyền/tài khoản của bạn)

| # | Việc | Vì sao nhóm không tự làm | Hướng dẫn |
|---|---|---|---|
| 1 | ~~Cài Docker Desktop~~ – **đã xong** 09/12/2026 (Docker 29.10.1, cần bật Virtual Machine Platform) | – | `11` mục 8 |
| 2 | ~~Chạy Docker Compose + test API~~ – **đã xong** (18/18, 24/24 vào container). Điện thoại Android → Docker: **đã thử thành công** (chủ dự án, APK 1.1) | – | `11` mục 9 |
| 3 | **Kiểm tra giấy phép bộ Jungle GUI** ở trang bạn đã tải, ghi tác giả + điều khoản vào `06` | Zip không có file giấy phép | `06` mục 1 |
| 4 | Cài APK lên điện thoại thật, thử cảm ứng/hiệu năng | Không có thiết bị | `02` mục 5, `07` mục 7 |
| 5 | Mở firewall cổng 8000 (mạng Private) để điện thoại kết nối | Cần quyền Admin | `02` mục 4 |
| 6 | (Nếu cần cloud thật) tạo tài khoản nhà cung cấp, cấu hình secret, ổ đĩa, HTTPS | Cần tài khoản, có thể phát sinh phí; nhóm không mua dịch vụ | `03` mục 5 |
| 7 | **Điền Adafruit IO** vào `Server/.env` (`ADAFRUIT_IO_USERNAME`, `ADAFRUIT_IO_KEY`), chạy `adafruit-setup`, rồi `Tests/Check-AdafruitLive.ps1` sau khi chơi một màn | Cần Key tài khoản của bạn (bí mật) | `11` mục 6, 7, 11 |
| 7 | Hỏi giảng viên ý nghĩa tiêu chí "IO cloud integration" | Chưa có mô tả | `01` mục 5 |
| 8 | Tạo keystore phát hành nếu muốn nộp APK ký chính thức | Thuộc về bạn, không đưa vào git | `02` mục 5 |

## 2. Giả định

- "IO cloud integration" = trao đổi dữ liệu vào/ra với dịch vụ máy chủ qua mạng (tiến độ + nhận diện). Chưa khẳng định đạt tiêu chí.
- Tinh tinh được nhận diện qua lớp "monkey", kền kền qua "bird", kiến chúa qua "ant" (không có dữ liệu riêng) – đã ghi trên giao diện.
- HTTP thường chỉ dùng trong mạng LAN khi demo; triển khai thật phải HTTPS.
- Một hồ sơ = một người chơi; không có tài khoản phụ huynh/giáo viên.

## 3. Phần còn thiếu / hạn chế

- Chưa chạy container Docker và chưa có minh chứng "game gọi API trong container".
- Chưa triển khai lên cloud công cộng.
- Chưa kiểm thử trên thiết bị Android thật; chưa đo FPS.
- Nhân vật, boss, cảnh 2D và model 3D là hình dựng bằng code (hình tạm có hoạt ảnh), chưa phải asset họa sĩ – danh sách cần thay ở `06` mục 2.
- Âm thanh tổng hợp bằng code.
- Cửa hàng: chưa thử trên Android thật và Docker; số dư/giá cần chỉnh đồng thời ở asset Unity và `Server/ProgressApi/Economy.cs` (`10`).
- Độ chính xác nhận diện chưa đo trên hình vẽ của trẻ em.
- SQLite phù hợp quy mô lớp học; nhiều người dùng đồng thời lớn cần cơ sở dữ liệu máy chủ (PostgreSQL…).
- Dữ liệu người dùng thử nghiệm (`demo_12445`, các user của `Check-ProgressApi.ps1`) còn trong `Server/localdata/progress/` – xóa thư mục này để làm sạch.

## 4. File phụ trợ ngoài game

- `AgentScripts/` – script điều khiển Play Mode và ảnh chụp kiểm thử (không nằm trong `Assets/`, không vào bản build).
- `Server/localdata/dev.env` – secret dùng cho máy chủ local khi phát triển (đã gitignore). Đừng dùng lại cho cloud.
