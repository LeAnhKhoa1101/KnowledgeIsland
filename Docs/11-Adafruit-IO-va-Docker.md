# 11 – Adafruit IO Cloud và Docker

Tài liệu cho bản cập nhật "Triển khai Cloud Adafruit IO và Docker" (nhánh `feature/adafruit-cloud-docker`, 09/12/2026).

## 0. Khác biệt so với prompt (đã thống nhất với chủ dự án)

| Prompt giả định | Thực tế dự án | Cách làm |
|---|---|---|
| Backend FastAPI (Python) | Backend **ASP.NET Core .NET 8** đang chạy tốt (đã có xác thực, đồng bộ, sổ giao dịch cửa hàng, test 18/18 và 24/24) | **Giữ ASP.NET**, thêm module Adafruit IO, Swagger UI, endpoint mới. Không viết lại để tránh hệ thống trùng lặp. Pydantic → kiểm tra dữ liệu bằng model C# + `Normalize()` (giới hạn sao 0–3, số đếm ≥ 0, giá đồ do máy chủ quyết định…) |
| CNN nhận diện **chữ số viết tay**, ô viết đáp án, hộp xác nhận | Chưa có. CNN hiện có nhận diện **hình vẽ con vật** trong Bảo tàng (94,40 % trên tập test) | Giữ nguyên CNN hình vẽ. Không thêm chế độ viết tay. Thống kê AI lấy từ Bảo tàng |
| Docker Desktop đã cài | Ban đầu máy chưa có Docker; đã cài Docker Desktop 29.10.1 và bật Virtual Machine Platform | Đã build và chạy thật bằng Docker Compose (mục 11) |
| AR | Không dùng AR | – |
| Nút Cài đặt ở góc trên phải | Nút Cài đặt nằm ở hàng nút dưới màn hình chính | Giữ nguyên màn hình chính (prompt yêu cầu không làm hỏng Main Menu); mục mới nằm trong **Cài đặt** |

## 1. Kiến trúc

```
 ┌──────────────────────────┐   HTTP (LAN) / HTTPS (khi có tên miền)
 │ Unity game (Editor/APK)  │ ─────────────────────────────────────────┐
 │ • chơi, lưu PlayerPrefs  │  /api/sync, /api/progress, /api/recognize │
 │   trước (local first)    │  /api/cloud/status, /api/cloud/sync, …    │
 │ • hàng đợi thay đổi      │                                           ▼
 │ • KHÔNG có khóa Adafruit │        ┌──────────────── Docker host (máy tính / server) ─────────────┐
 └──────────────────────────┘        │  progress-api  :8000  (ASP.NET Core, user "app", Swagger /docs)│
                                     │   • tài khoản, token HMAC, đồng bộ, sổ giao dịch vàng          │
                                     │   • SQLite (volume progress-data) = bản lưu đầy đủ             │
                                     │   • CloudPublisher: hàng đợi gộp + giới hạn tốc độ ──────┐     │
                                     │  recognizer   :8081 (chỉ mạng nội bộ) – CNN hình vẽ      │     │
                                     └──────────────────────────────────────────────────────────┼─────┘
                                                                     HTTPS, header X-AIO-Key   ▼
                                                        ┌───────────────────────────────────────────┐
                                                        │ Adafruit IO (io.adafruit.com)             │
                                                        │ group knowledge-island: 10 feeds riêng tư │
                                                        │ Dashboard "KnowledgeIsland – Game Monitoring"│
                                                        └───────────────────────────────────────────┘
```

- **SQLite là kho chính**, Adafruit IO là **bản sao tóm tắt** để trình diễn trên Dashboard (Adafruit IO không phải CSDL quan hệ, gói miễn phí giữ dữ liệu 30 ngày).
- Adafruit IO **không chạy Docker**: backend Docker chạy trên máy tính của bạn (hoặc server riêng).

## 2. Giới hạn gói miễn phí (đọc từ tài liệu API chính thức, 12/2026)

| | Free |
|---|---|
| Feeds | 10 |
| Dashboards | 5 |
| Groups | 5 |
| Tốc độ ghi | **30 điểm dữ liệu / phút** (vượt → HTTP 429, ghi nhóm bị từ chối toàn bộ) |
| Lưu trữ | 30 ngày |
| Kích thước một giá trị | 1 KB (feed có lịch sử) |

Nguồn: https://io.adafruit.com/api/docs/ (mục Plan Limits, Rate Limiting, Data). Trang giá không hiển thị được nội dung khi kiểm tra, nên số liệu lấy từ tài liệu API.

## 3. Feeds (đúng 10, trong group `knowledge-island`)

| Feed key | Nội dung | Nguồn số liệu (trên máy chủ, sau khi gộp) |
|---|---|---|
| `player-xp` | Tổng XP | 100 × số màn đã thắng (cùng công thức với game) |
| `player-level` | Cấp độ | 1 + XP / 300 |
| `player-gold` | Số vàng hiện có | sổ giao dịch vàng |
| `completed-levels` | Số màn đã hoàn thành | số màn có ≥ 1 sao |
| `total-stars` | Tổng số sao | tổng sao 6 màn (tối đa 18) |
| `correct-answers` | Tổng câu đúng | bộ đếm có id chống gửi trùng |
| `wrong-answers` | Tổng câu sai (gồm hết giờ) | như trên |
| `ai-accuracy` | % hình vẽ máy đoán **trúng con vật bé chọn vẽ** | `aiMatch / (aiMatch + aiMiss)`. **Không phải** độ chính xác của mô hình trên tập test (94,40 %) |
| `sync-status` | `OK • P<id> • giờ:phút:giây ngày/tháng/năm (UTC+7)` | lần đồng bộ gần nhất |
| `player-progress` | JSON rút gọn, phiên bản `v: 2`, < 1 KB | xem dưới |

Ví dụ `player-progress` (thật, từ lần chạy thử):
```json
{"v":2,"player":"P1","xp":100,"level":1,"gold":350,"stars":[3,0,0,0,0,0],"unlocked":2,"correct":18,"wrong":4,
 "creatures":["crocodile"],"items":{},"skins":["explorer"],"skin":"explorer","rewards":1,"saved":"2026-12-09T04:51:23Z"}
```
- Không có tên đăng nhập, tên hiển thị, email hay dữ liệu cá nhân: người chơi chỉ hiện là `P<số>`.
- Không có ảnh hình vẽ (hình vẽ chỉ đi qua bộ nhớ của máy chủ để nhận diện, không lưu, không gửi lên Cloud).
- Tất cả feeds được tạo ở chế độ **private**.

**Một Dashboard = một người chơi:** mỗi feed chỉ giữ một dãy số, nên Dashboard hiển thị tài khoản vừa đồng bộ gần nhất. Khi trình diễn, đặt `ADAFRUIT_IO_PLAYER=<tên đăng nhập>` trong `Server/.env` để chỉ tài khoản đó được gửi lên. Tài khoản khác vẫn lưu đủ trong SQLite.

## 4. Cơ chế đồng bộ

**Trong game (local first):**
- Mọi thay đổi lưu PlayerPrefs ngay, kèm hàng đợi thao tác có id duy nhất (câu đúng/sai, vàng, mua, dùng đồ, hoàn tiền, AI).
- Tự động đồng bộ (bật/tắt trong Cài đặt ▸ Lưu trữ và đồng bộ dữ liệu): gộp các thay đổi trong 2 giây thành 1 request — sau khi hoàn thành màn, mua/dùng đồ, mua/mặc trang phục, nhận thưởng, khi mở lại game và khi mạng trở lại.
- Mất mạng: "Đang chơi offline • n thay đổi chờ gửi", thử lại 5 → 10 → 20 → 40 → 60 giây; game không đứng, không mất tiến độ.
- Gửi lại không bị tính hai lần: máy chủ ghi id thao tác đã áp dụng (`applied_ops`).
- Xung đột: sao/điểm lấy giá trị lớn nhất, danh sách lấy hợp; **vàng và túi đồ chỉ đổi qua sổ giao dịch** (không bao giờ cộng dồn hai bản lưu); thưởng lần đầu có id `first:…` chỉ nhận một lần.
- **Khôi phục tiến trình:** game gửi nốt thay đổi đang chờ, tải bản máy chủ, hiển thị **hai bản lưu cạnh nhau** (XP, cấp, vàng, màn, sao, câu đúng/sai, sinh vật, vật phẩm, trang phục, thời gian cập nhật). Chỉ ghi đè khi người chơi chọn "Dùng bản máy chủ"; nếu còn thay đổi chưa gửi được thì từ chối để không mất dữ liệu.

**Máy chủ → Adafruit IO (`CloudPublisher`, `Server/ProgressApi/AdafruitIo.cs`):**
- Mỗi lần `/api/sync` thành công, các chỉ số được đưa vào hàng đợi (không chặn request của game).
- **Gộp:** chỉ giữ giá trị mới nhất mỗi feed; 10 lần đồng bộ liên tiếp → 1 lần gửi.
- **Chỉ gửi feed thay đổi**, kèm `sync-status` làm nhịp tim.
- **Nhịp gửi:** cách nhau ≥ 30 giây và ≤ 25 điểm/phút (dưới giới hạn 30). Cả nhóm gửi bằng 1 request `POST /groups/knowledge-island/data`.
- **Lỗi:** timeout 10 giây; lỗi mạng/5xx → thử lại sau 5, 10, 20, 40 giây, tối đa 5 lần rồi dừng (không lặp vô hạn), lần đồng bộ sau gửi số mới; HTTP 429 → tạm dừng 60 giây; 401/403 → dừng, báo sai khóa; feed bị xóa trên web → tự tạo lại.
- Khóa chỉ nằm trong header `X-AIO-Key`, **không bao giờ ghi vào log** (bài kiểm thử có kiểm tra điều này).

## 5. API (Swagger UI: http://localhost:8000/docs)

| Method | Endpoint | Đăng nhập | Chức năng | Tương ứng prompt |
|---|---|---|---|---|
| GET | `/health` | – | Backend + CSDL + trạng thái Adafruit | `/health` |
| GET | `/api/progress` | ✔ | Tiến trình đầy đủ (+ `updatedAt`) | `GET /progress` |
| POST | `/api/sync` | ✔ | Gửi snapshot + hàng đợi thao tác, nhận bản đã gộp | `PUT /progress` (giữ tên cũ để game cũ vẫn chạy) |
| POST | `/api/recognize` | – | Nhận diện hình vẽ (CNN), ghi thống kê | `/predict` |
| GET | `/api/cloud/status` | – | Kết nối Adafruit IO, hàng đợi, số điểm/phút (không lộ khóa) | `/cloud/status` |
| POST | `/api/cloud/sync` | ✔ | Đẩy ngay tiến trình của mình lên Adafruit IO | `/cloud/sync` |
| GET | `/api/cloud/progress` | ✔ | Giá trị đang lưu trên Adafruit IO (chỉ của chính mình) | `/cloud/progress` |
| GET | `/api/stats` | ✔ | XP, cấp, vàng, màn, sao, câu đúng/sai; AI: số lần nhận diện, thời gian TB, % trúng, độ chính xác test | `/stats` |
| POST | `/api/auth/register`, `/api/auth/login` | – | Tài khoản (tên đăng nhập + mật khẩu, không email) | – |

Giới hạn request: đăng nhập 10/phút/IP, đồng bộ 60/phút, nhận diện 30/phút, cloud 20/phút.

## 6. Tạo tài khoản Adafruit IO và Key (một lần)

1. Vào https://io.adafruit.com/ → **Get Started for Free** (hoặc Sign In). Gói miễn phí, **không cần thẻ ngân hàng**.
2. **Username:** góc trên phải, hoặc biểu tượng chìa khóa vàng **"My Key"** (hoặc menu tài khoản ▸ *Adafruit IO Key*) → dòng *Username*.
3. **Key:** cùng cửa sổ đó, dòng *Active Key* (bắt đầu bằng `aio_…`). Bấm Copy. Không gửi Key cho ai, không dán vào chat, không đưa lên GitHub. Nếu lỡ lộ: bấm **Regenerate Key** rồi sửa lại `.env`.
4. Mở `Server\.env` (đã tạo sẵn, git bỏ qua file này) bằng Notepad, điền:
   ```env
   ADAFRUIT_IO_USERNAME=ten_cua_ban
   ADAFRUIT_IO_KEY=aio_xxxxxxxxxxxxxxxxxxxxxxxxxxxx
   ADAFRUIT_IO_GROUP=knowledge-island
   ADAFRUIT_IO_ENABLED=true
   ADAFRUIT_IO_PLAYER=          # (tuỳ chọn) tên đăng nhập game dùng để trình diễn
   ```
   `KI_TOKEN_SECRET` đã được điền sẵn một chuỗi ngẫu nhiên.
5. **Tạo Group, 10 Feeds và Dashboard tự động** (thay cho bước 4–6 làm tay):
   - Docker: `cd Server` rồi `docker compose run --rm progress-api adafruit-setup`
   - Không Docker: nạp `.env` như `run-local.ps1` rồi chạy `dotnet Server\ProgressApi\bin\Release\net8.0\ProgressApi.dll adafruit-setup`
   Lệnh in ra: kiểm tra Key → tạo group `knowledge-island` + 10 feeds (bỏ qua cái đã có) → tạo Dashboard **KnowledgeIsland – Game Monitoring** và link mở.
   - Gói miễn phí tối đa 10 feeds cho **cả tài khoản**: nếu bạn đã có feed khác, lệnh báo lỗi; xóa feed không dùng (Feeds ▸ chọn ▸ Delete) rồi chạy lại.
   - Backend cũng tự tạo group và feeds khi khởi động (không tạo Dashboard).
6. **Làm tay (nếu muốn hoặc nếu khối nào bị lỗi):** Feeds ▸ *New Group* `knowledge-island` ▸ *New Feed* đúng 10 key ở mục 3. Dashboards ▸ *New Dashboard* ▸ ⚙ *Create New Block* theo mục 7.

## 7. Dashboard "KnowledgeIsland – Game Monitoring"

| Khối | Feed | Cấu hình |
|---|---|---|
| Text | `sync-status` | "Đồng bộ gần nhất" |
| Gauge | `player-xp` | 0–600 |
| Gauge | `player-level` | 1–3 |
| Text (chữ to) | `player-gold` | "Vàng" |
| Gauge | `completed-levels` | 0–6 |
| Gauge | `total-stars` | 0–18 |
| Line Chart | `correct-answers` + `wrong-answers` | 24 giờ |
| Gauge | `ai-accuracy` | 0–100 % |
| Indicator | `sync-status` | sáng xanh khi giá trị chứa "OK" |
| Text | `player-progress` | JSON rút gọn |

Lệnh `adafruit-setup` tạo các khối này qua API. Tên thuộc tính của một số khối (Indicator, Line Chart 2 feed) chưa được tài liệu API mô tả đầy đủ; lệnh báo khối nào lỗi để bạn thêm tay trên web. Dashboard để **private**; muốn cho giảng viên xem không cần đăng nhập thì bật *Privacy ▸ Public* (khi đó feeds liên quan cũng phải public — cân nhắc trước khi bật).

**Kịch bản trình diễn:** khởi động backend → mở game → đăng nhập → chơi màn 1 → bảng kết quả (+XP, +vàng) → Cài đặt ▸ Lưu trữ và đồng bộ dữ liệu ▸ **Đồng bộ ngay** → mở Dashboard, sau ≤ 30 giây số XP/vàng/câu đúng đổi theo → **Khôi phục tiến trình** để thấy hai bản lưu.

## 8. Docker

Cần **Docker Desktop for Windows** (miễn phí cho cá nhân/học tập): https://www.docker.com/products/docker-desktop/ — cài, khởi động lại máy, mở Docker Desktop chờ "Engine running".

Lưu ý khi cài (gặp thật trên máy phát triển): nếu Docker Desktop báo *unable to start* / log ghi *no virtualization available*, mở PowerShell **Run as administrator**: `dism.exe /online /enable-feature /featurename:VirtualMachinePlatform /all /norestart` rồi `wsl --update`, khởi động lại máy. Docker cài theo kiểu cho riêng tài khoản (`%LOCALAPPDATA%\Programs\DockerDesktop`): mở cửa sổ PowerShell mới sau khi cài để có lệnh `docker`.

```powershell
cd C:\KnowledgeIsland\Server
copy .env.example .env      # chỉ khi chưa có .env (bản đã tạo sẵn thì bỏ qua)
docker compose up -d --build
docker compose ps           # progress-api và recognizer: "healthy"
docker compose logs -f progress-api
docker compose run --rm progress-api adafruit-setup   # một lần
docker compose down         # dữ liệu vẫn còn trong volume progress-data
```
Kiểm tra: http://localhost:8000/health và http://localhost:8000/docs.

| Yêu cầu | Đáp ứng |
|---|---|
| Image nhẹ, CPU | runtime `mcr.microsoft.com/dotnet/aspnet:8.0` (không SDK, không GPU); CNN chạy CPU |
| Cố định phiên bản | .NET 8, `Microsoft.Data.Sqlite 8.0.11`, `Swashbuckle.AspNetCore 6.9.0`, image tag 1.1 |
| Cổng 8000 | `ports: "8000:8000"`; recognizer 8081 không mở ra ngoài |
| Health check | Dockerfile + compose (`dotnet ProgressApi.dll healthcheck`) |
| Volume | `progress-data:/data` (SQLite) – không mất khi restart/rebuild |
| Restart | `unless-stopped` |
| Non-root | `USER app` |
| Không đóng gói bí mật | `.dockerignore` loại `Server/.env`; khóa chỉ truyền qua biến môi trường lúc chạy |

Thay cho `requirements.txt` (Python) là `ProgressApi.csproj` (danh sách package có phiên bản cố định).

**Không có Docker:** `powershell -ExecutionPolicy Bypass -File Server\run-local.ps1` (dùng .NET SDK cài sẵn trong Unity), cùng cổng 8000.

**Chạy qua Internet không cần bật máy tính:** cần một nơi chạy container 24/7. Các gói miễn phí hiện nay thường ngủ khi không dùng, giới hạn giờ chạy hoặc yêu cầu thẻ để xác minh. Mình **không đăng ký dịch vụ nào**. Nếu cần, bạn tự kiểm tra điều kiện hiện hành của: Render (free web service, ngủ sau 15 phút), Fly.io, Google Cloud Run, Oracle Cloud Free Tier (có thể yêu cầu thẻ). Khi triển khai công khai: bắt buộc HTTPS, đổi `KI_TOKEN_SECRET`, giữ giới hạn request.

## 9. Kết nối Unity

**Unity Editor (Windows):** địa chỉ mặc định `http://localhost:8000`. Bản cũ đã lưu `…:8080` được tự đổi sang `…:8000` một lần.

**Điện thoại Android (cùng Wi‑Fi với máy tính):**
1. Máy tính: `ipconfig` → dòng **IPv4 Address** của card Wi‑Fi, ví dụ `192.168.1.25`.
2. Mở tường lửa (PowerShell **Run as Administrator**, một lần):
   `New-NetFirewallRule -DisplayName "KnowledgeIsland 8000" -Direction Inbound -Protocol TCP -LocalPort 8000 -Action Allow -Profile Private`
   Mạng Wi‑Fi phải ở chế độ *Private* (Settings ▸ Network ▸ Wi‑Fi ▸ Network profile type).
3. Trong game: **Hồ sơ** ▸ Máy chủ `http://192.168.1.25:8000` ▸ Đăng nhập. **Không dùng `localhost` trên điện thoại** (localhost là chính điện thoại).
4. Cài đặt ▸ Lưu trữ và đồng bộ dữ liệu ▸ **Kiểm tra kết nối**.

Quyền Internet: Unity tự thêm `INTERNET` vào manifest khi dùng `UnityWebRequest`. HTTP thường (không HTTPS) chỉ dùng trong mạng nội bộ cho bản thử nghiệm; bản triển khai trực tuyến phải dùng HTTPS.

## 10. Giao diện trong game

Cài đặt ▸ nút **"Lưu trữ và đồng bộ dữ liệu"** (có icon mây) mở bảng:
- Máy chủ game: Đã kết nối / Chưa kết nối (kèm địa chỉ)
- Adafruit IO Cloud: Đã kết nối • đã gửi lúc … / Đang kết nối / Đang chờ giới hạn tốc độ / Tạm mất kết nối / Khóa chưa đúng / Máy chủ chưa cài đặt / Đang tắt
- Trạng thái đồng bộ: Đang đồng bộ / Đồng bộ thành công / Có dữ liệu chưa đồng bộ (n) / Đang chơi offline / Chưa đăng nhập
- Đồng bộ gần nhất: máy chủ game • Cloud
- Công tắc **Tự động đồng bộ**; nút **Đồng bộ ngay**, **Khôi phục tiến trình**, **Kiểm tra kết nối**, **Tài khoản**
- Mây nhún nhẹ, mũi tên xoay khi đang đồng bộ, dấu tích bật lên + âm báo khi thành công, lỗi viết bằng lời dễ hiểu.
- Không có ô nhập Key. Màn hình chính không thêm nút Cloud.

## 11. Kiểm thử

| Nội dung | Kết quả | Cách kiểm |
|---|---|---|
| Backend build (Release) | 0 cảnh báo, 0 lỗi | `dotnet build` |
| Swagger UI `/docs`, OpenAPI liệt kê endpoint mới | ✔ | `Tests/Check-CloudApi.ps1` |
| Tạo group + đúng 10 feeds private, không tạo trùng khi khởi động lại | ✔ | như trên (Adafruit IO **giả lập** `Tests/MockAdafruitIO.ps1`) |
| Giá trị feeds đúng sau đồng bộ (XP, cấp, vàng, màn, sao, đúng/sai, AI 75 %, sync-status, JSON < 1 KB không tên người dùng) | ✔ | như trên |
| Gộp 3 lần đồng bộ → 1 lần gửi; chỉ gửi feed thay đổi; không đổi thì không gửi; ≤ 25 điểm/phút | ✔ | như trên |
| 429 → tạm dừng rồi gửi tiếp; 5xx → backoff rồi gửi; lỗi liên tục → dừng sau 5 lần | ✔ | như trên |
| Dữ liệu an toàn trong SQLite khi Cloud lỗi; khởi động lại backend không mất dữ liệu | ✔ | như trên |
| Người chơi khác không đọc được feeds; cần đăng nhập | ✔ | như trên |
| Sai khóa → `auth_failed`, game vẫn đồng bộ; `ADAFRUIT_IO_ENABLED=false` | ✔ | như trên |
| Khóa không xuất hiện trong log | ✔ | như trên |
| **Tổng `Check-CloudApi.ps1`** | **41/41** | |
| API cũ / kinh tế / luật cửa hàng | 18/18, 24/24, 4034 | |
| Unity Play Mode: bảng mới, đăng nhập, chơi thắng màn 1 → feeds XP 100, vàng 330, 1 màn, 3 sao, 14 câu đúng | ✔ | điều khiển bằng script, ảnh `AgentScripts/g_cloud_*.png`, `g_restore*.png` |
| Unity: tắt tự động đồng bộ → "Có dữ liệu chưa đồng bộ"; bật lại → gửi | ✔ | |
| Unity: tắt backend giữa chừng → "Đang chơi offline", vẫn chơi màn 2, 3 thay đổi chờ; bật lại + đăng nhập → gửi đúng một lần (vàng 350, đúng 18) | ✔ | |
| Unity: Khôi phục tiến trình (bảng so sánh, Dùng bản máy chủ) | ✔ | |
| **Adafruit IO thật** (tài khoản của chủ dự án) | ✔ Xác thực Key, nhận đủ 10 feeds do chủ dự án tạo, không tạo trùng; key không có trong log. Gửi số liệu khi chơi: chủ dự án đã thử trong game và xác nhận Dashboard cập nhật | `/api/cloud/status`, Dashboard |
| Group, feeds, Dashboard trên tài khoản thật | Chủ dự án tự tạo trên io.adafruit.com (lệnh `adafruit-setup` chỉ thử với giả lập) | |
| Docker build + `docker compose up -d --build` | ✔ 2 image (progress-api 365 MB, recognizer 323 MB), cả hai `healthy`; chỉ cổng 8000 mở ra ngoài, recognizer 8081 chỉ trong mạng nội bộ; chạy user `app`; restart `unless-stopped` | Docker Desktop 29.10.1 (WSL 2), 09/12/2026 |
| API trong container | ✔ `Check-ProgressApi` 18/18, `Check-EconomyApi` 24/24 (tạm tắt gửi Adafruit khi test để không đưa dữ liệu giả lên Dashboard) | |
| Nhận diện hình vẽ qua 2 container | ✔ 28/30 hình test đúng; 5 request vượt 30/phút bị chặn 429 đúng thiết kế | `ML/Trainer smoketest` |
| Dữ liệu còn sau `docker compose restart` (volume) | ✔ tài khoản tạo trước khi restart vẫn đăng nhập được | |
| Bí mật không nằm trong image/log | ✔ không có `aio_` hay file `.env` trong `/app`, không có biến ADAFRUIT trong cấu hình image, log container không chứa key | `docker image inspect`, `docker compose logs` |
| Docker + Adafruit IO thật | ✔ container báo `adafruit: connected`, 10 feeds sẵn sàng | `/health`, `/api/cloud/status` |
| Android thật (APK 1.1, `KnowledgeIsland-v4-cloud.apk`) → máy chủ Docker qua Wi‑Fi LAN `http://<IP>:8000` → Adafruit IO | ✔ Chủ dự án tự cài và thử trên điện thoại, báo thành công (09/12/2026) | APK đã kiểm tra: versionCode 2, quyền INTERNET, không chứa key/username Adafruit |
| Thống kê AI khi vẽ trong Bảo tàng (Unity) | Chỉ kiểm tra code + API (bộ đếm `ai_match`/`ai_miss` qua máy chủ đã test) | |

## 12. Khắc phục lỗi thường gặp

| Hiện tượng | Nguyên nhân / cách sửa |
|---|---|
| Game: "Máy chủ game: Chưa kết nối" | Backend chưa chạy; sai địa chỉ (điện thoại phải dùng IP LAN, không `localhost`); tường lửa chặn cổng 8000; khác mạng Wi‑Fi |
| "Máy chủ chưa cài đặt Adafruit IO" | `Server/.env` thiếu `ADAFRUIT_IO_USERNAME`/`ADAFRUIT_IO_KEY` hoặc còn giá trị mẫu. Sửa rồi `docker compose up -d` (hoặc chạy lại `run-local.ps1`) |
| "Khóa Adafruit IO … chưa đúng" | Sai Username/Key, hoặc Key đã Regenerate. Sửa `.env`, khởi động lại backend |
| "Đang chờ giới hạn tốc độ" | Vượt 30 điểm/phút (thường do công cụ khác cùng gửi vào tài khoản). Đợi 1 phút; dữ liệu vẫn trong SQLite |
| `adafruit-setup` báo lỗi tạo feed | Tài khoản đã có 10 feeds khác → xóa bớt trên io.adafruit.com |
| Dashboard không đổi | Đúng tài khoản `ADAFRUIT_IO_PLAYER`? Đã đăng nhập trong game? Chờ ≥ 30 giây (nhịp gửi); xem `docker compose logs -f progress-api` dòng `Adafruit IO: published` |
| "Phiên đăng nhập đã hết hạn" | Token hết hạn hoặc `KI_TOKEN_SECRET` đã đổi → đăng nhập lại (tiến độ trên máy vẫn còn và được gửi) |
| `docker compose up` báo `Set KI_TOKEN_SECRET` | Chưa có `Server/.env` hoặc chạy lệnh ngoài thư mục `Server` |
| Cổng 8000 đã dùng | Tắt tiến trình cũ (`run-local.ps1`) hoặc đổi cổng: `ports: "8001:8000"` và sửa địa chỉ trong game |

## 13. File đã thêm / sửa

**Thêm:** `Server/ProgressApi/AdafruitIo.cs`, `Server/run-local.ps1`, `Assets/KnowledgeIsland/ForestBridgeScreen.Cloud.cs`, `Tests/Check-CloudApi.ps1`, `Tests/MockAdafruitIO.ps1`, `Tests/Check-AdafruitLive.ps1`, `Docs/11-Adafruit-IO-va-Docker.md`.

**Sửa:** `Server/ProgressApi/Program.cs` (Swagger, cổng 8000, endpoint cloud/stats, thống kê AI, lệnh `adafruit-setup`), `ProgressModel.cs` (`aiMatch`, `aiMiss`, `updatedAt`, `AiStats`), `Store.cs` (bảng `ai_stats`), `ProgressApi.csproj` (Swashbuckle), `Dockerfile` (8000), `Server/docker-compose.yml`, `Server/.env.example`, `.dockerignore`, `.gitignore`; Unity: `CloudSync.cs` (tự động đồng bộ, kiểm tra kết nối, đồng bộ + Cloud, khôi phục, cổng 8000), `CloudModels.cs`, `SaveData.cs` (bộ đếm AI), `Museum/MuseumScreen.cs` (ghi trúng/trật), `ForestBridgeScreen.cs`, `ForestBridgeScreen.Menus.cs` (nút trong Cài đặt); `Tests/Check-ProgressApi.ps1`, `Check-EconomyApi.ps1` (cổng 8000); tài liệu `README.md`, `README.txt`, `Docs/01, 02, 03, 05, 07, 09`.

`Server/.env` (có khóa thật) **không** nằm trong git và không nằm trong ZIP.
