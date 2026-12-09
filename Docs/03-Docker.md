# 03 – Docker: build, chạy, dừng, kết nối Android

> **Trạng thái thật:** máy phát triển chưa có Docker Desktop/WSL (cài cần quyền Admin và khởi động lại), nên các image **chưa được build và chưa chạy thử**. Các dịch vụ bên trong đã được build và chạy thử dưới dạng tiến trình .NET bình thường (xem `07`). Sau khi bạn cài Docker, làm theo mục 2 và 6 để tự kiểm chứng.

## 1. Thành phần

| File | Vai trò |
|---|---|
| `Server/ProgressApi/Dockerfile` | API tiến độ + xác thực + chuyển tiếp nhận diện. Image `aspnet:8.0`, chạy user `app` (không phải root), cổng 8000, SQLite ở `/data` |
| `Server/Recognizer/Dockerfile` | Dịch vụ nhận diện, chép `ML/model/` vào image, cổng 8081 |
| `Server/docker-compose.yml` | Chạy cả hai; chỉ công khai cổng 8000; recognizer chỉ nằm trong mạng nội bộ |
| `Server/.env.example` | Cấu hình mẫu. Sao chép thành `Server/.env` (đã bị `.gitignore`) |
| `.dockerignore` (gốc repo) | Chỉ gửi `Server/` và `ML/model/` vào build, bỏ `bin/ obj/ localdata/ .env` |

Phụ thuộc: `Microsoft.Data.Sqlite 8.0.11` (ProgressApi). Recognizer không dùng thư viện ngoài (CNN tự viết trong `Server/Shared`).

Lưu bền vững: volume `progress-data` gắn vào `/data` (file `progress.db`). Xóa/tạo lại container không mất dữ liệu.

Kiểm tra trạng thái: mỗi Dockerfile có `HEALTHCHECK` gọi `dotnet <dll> healthcheck` (tự gọi `/health` trong container). `progress-api` chỉ khởi động sau khi `recognizer` báo healthy.

Bí mật: `KI_TOKEN_SECRET` bắt buộc, lấy từ `.env`; compose báo lỗi nếu thiếu. Không có khóa quản trị nào trong game.

## 2. Build và chạy (máy cá nhân)

```powershell
cd C:\KnowledgeIsland\Server
copy .env.example .env
notepad .env                      # KI_TOKEN_SECRET (≥ 32 ký tự ngẫu nhiên) + ADAFRUIT_IO_USERNAME, ADAFRUIT_IO_KEY
docker compose up -d --build      # build 2 image và chạy nền
docker compose ps                 # chờ cả hai "healthy"
curl http://localhost:8000/health
```

Swagger UI: http://localhost:8000/docs. Tạo group, 10 feeds và Dashboard Adafruit IO (một lần): `docker compose run --rm progress-api adafruit-setup`. Chi tiết Adafruit IO: `11-Adafruit-IO-va-Docker.md`.

Xem log: `docker compose logs -f progress-api` · Dừng: `docker compose down` (giữ dữ liệu) · Xóa cả dữ liệu: `docker compose down -v`.

Lưu ý: nếu tiến trình local ở `02` mục 3 còn chạy trên cổng 8000/8081 thì phải tắt trước.

## 3. Kết nối từ Android

Giống `02` mục 4: điện thoại cùng Wi‑Fi, game → Hồ sơ → Máy chủ `http://<IP-LAN>:8000`, mở firewall cổng 8000. Docker Desktop tự chuyển cổng 8000 của container ra máy Windows.

## 4. Chứng minh game gọi API trong container (việc bạn cần làm sau khi cài Docker)

1. `docker compose up -d --build`, đợi healthy.
2. `powershell -ExecutionPolicy Bypass -File ..\Tests\Check-ProgressApi.ps1` → phải ra 18 passed.
3. Mở game (Editor hoặc APK) → Hồ sơ → Tạo hồ sơ → chơi thắng 1 màn → chip trạng thái "Đã đồng bộ".
4. `docker compose logs progress-api` – thấy các dòng `POST /api/auth/register`, `POST /api/sync`.
5. Vào Bảo tàng → Vẽ thử → Gửi; log có `POST /api/recognize`.
6. `docker compose down` rồi `up -d` lại, đăng nhập trên bản cài khác → tiến độ vẫn còn (chứng minh volume bền vững).
Chụp màn hình bước 3–6 làm minh chứng.

## 5. Docker trên máy cá nhân khác với triển khai lên cloud

| | Docker local (đã chuẩn bị) | Triển khai cloud (chưa làm) |
|---|---|---|
| Ai truy cập được | Máy trong cùng mạng LAN | Bất kỳ đâu qua Internet |
| Địa chỉ | `http://192.168.x.x:8000` | `https://ten-mien-cua-ban` |
| HTTPS | Không (chỉ để demo) | **Bắt buộc** (token và mật khẩu đi qua mạng) |
| Lưu dữ liệu | Volume trên máy bạn | Ổ đĩa/volume của nhà cung cấp, cần sao lưu |
| Chi phí/tài khoản | Không | Cần tài khoản; nhiều nơi có gói miễn phí nhưng có thể yêu cầu thẻ |

Các bước triển khai cloud khi bạn có tài khoản (ví dụ một VPS có Docker, hoặc dịch vụ chạy container như Azure Container Apps, Google Cloud Run, Render, Fly.io):
1. Đẩy 2 image lên registry (Docker Hub/GHCR) hoặc build trực tiếp trên VPS bằng compose.
2. Đặt biến `KI_TOKEN_SECRET` trong phần "secrets" của nhà cung cấp (không ghi vào file).
3. Gắn ổ đĩa bền vững cho `/data` (SQLite cần ổ đĩa, không dùng được trên dịch vụ không có volume).
4. Bật HTTPS (reverse proxy Caddy/Nginx + Let's Encrypt, hoặc HTTPS sẵn của nhà cung cấp).
5. Không công khai recognizer; chỉ progress-api ra ngoài.
6. Trong game: Hồ sơ → Máy chủ = `https://...`, hoặc sửa `DefaultServer` trong `CloudSync.cs` rồi build lại; khi đã có HTTPS, đặt lại `Insecure HTTP` về `Not allowed`.

Nhóm **không tự tạo tài khoản hay mua dịch vụ** nào.
