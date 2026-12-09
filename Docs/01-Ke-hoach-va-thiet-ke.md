# 01 – Kế hoạch, thiết kế hệ thống và đối chiếu rubric

Phiên bản: 04/12/2026 – Unity 6000.6.12f1 (Built-in render pipeline), .NET 8 cho máy chủ và huấn luyện.

## 1. Phạm vi

| Hạng mục | Trạng thái | Ghi chú |
|---|---|---|
| 6 màn, 5 boss, boss khó hơn màn 2 cấp, sai 5 lần gãy cầu, màn 6 có 3 mạng | Giữ nguyên từ bản trước, đã chạy lại | `ProgressRules.cs`, `BossRules.cs`, `BoatRules.cs` |
| Giao diện mới bằng bộ Jungle GUI | Xong | 51 ảnh trong `Assets/KnowledgeIsland/Resources/JungleUI/` |
| Bảo tàng sinh vật 3D (scene riêng) | Xong | `Assets/Scenes/Museum.unity`, `Assets/KnowledgeIsland/Museum/` |
| Đồng bộ cloud (hồ sơ, xác thực, offline, xung đột, chống gửi trùng) | Xong ở mức máy chủ chạy local | Chưa triển khai lên cloud công cộng (cần tài khoản, xem `09`) |
| Nhận diện hình vẽ bằng deep learning | Xong | CNN tự huấn luyện trên Quick, Draw! (CC BY 4.0) |
| Docker | Đã viết Dockerfile + compose | **Chưa chạy được container trên máy này**: chưa cài Docker Desktop/WSL |
| Hoạt ảnh và hiệu ứng | Xong | Trạng thái boss, báo trước đòn, môi trường chuyển động, pool đối tượng |
| AR | Không làm (theo yêu cầu) | Không có package AR nào |

## 2. Kiến trúc tổng thể

```
┌──────────────── Android (Unity 2D + scene 3D) ────────────────┐
│ ForestBridge.unity  – 6 màn 2D, menu, hồ sơ, thành tích        │
│ Museum.unity        – 5 mô hình 3D, câu đố, bảng vẽ            │
│ SaveData (PlayerPrefs) ── hàng đợi thao tác chờ gửi            │
│ CloudSync  ── HTTP/JSON ──┐                                    │
└───────────────────────────┼────────────────────────────────────┘
                            ▼  cổng 8000 (công khai)
              ┌──────────── progress-api (ASP.NET Core 8) ───────┐
              │ /api/auth/register, /api/auth/login  (PBKDF2)     │
              │ /api/me, /api/progress, /api/sync    (token HMAC) │
              │ /api/recognize  → chuyển tiếp, không lưu hình vẽ  │
              │ /health          SQLite trong volume /data         │
              └───────────────┬───────────────────────────────────┘
                              ▼  cổng 8081 (chỉ mạng nội bộ compose)
              ┌──────────── recognizer (ASP.NET Core 8) ──────────┐
              │ /recognize  DrawingRaster → SimpleCnn → top-3      │
              │ /health     model/sketch_cnn.bin + model.json      │
              └────────────────────────────────────────────────────┘
ML/Trainer (.NET 8): tải dữ liệu → tiền xử lý (cùng DrawingRaster) → huấn luyện → đánh giá → model/
```

Lý do chọn .NET cho cả máy chủ và huấn luyện: máy phát triển không có Python và không được phép cài phần mềm mới; Unity đã kèm sẵn .NET 8 SDK. Nhờ vậy **tiền xử lý dùng chung đúng một file** `Server/Shared/DrawingRaster.cs` cho huấn luyện và cho dịch vụ.

## 3. Thiết kế từng phần

### 3.1 Game 2D
- `ForestBridgeScreen` (partial: `.cs`, `.Menus.cs`, `.Stages.cs`, `.Boss.cs`, `.Boat.cs`) dựng toàn bộ UI uGUI khi chạy.
- `UiKit` (khung gỗ, giấy, lá tiêu đề, nút 9-slice), `UiMotion` (phản hồi nút, bảng hiện mượt, chuyển động nền `Ambient`).
- Khi thắng boss: `RecordWin(stars, score)` lưu sao, điểm cao nhất, mở sinh vật, huy hiệu `stage_N`, `three_stars_N`, `island_complete`.

### 3.2 Bảo tàng 3D
- `CreatureFactory` dựng 5 mô hình 3D low-poly từ khối cầu/trụ/hộp/nón (vài chục mesh mỗi con, dùng chung 1 vật liệu Standard + MaterialPropertyBlock, có đổ bóng) và hoạt ảnh thủ tục riêng: cá sấu vẫy đuôi + há miệng, nhện bò 8 chân, tinh tinh vẫy tay + nhảy, kiến chúa ra lệnh + râu/cánh, kền kền xòe cánh + ngó quanh.
- `OrbitCamera`: kéo 1 ngón/chuột để xoay, chụm 2 ngón/cuộn để phóng to, quán tính, chạm 2 lần để đặt lại, tự xoay chậm khi rảnh.
- Sinh vật **chưa mở** hiển thị bóng đen không màu, không hoạt ảnh, dấu "?", ổ khóa và gợi ý màn cần thắng.
- Có thể thay mô hình thủ tục bằng prefab (trường `modelOverrides` của `MuseumScreen`), xem `06`.

### 3.3 Đồng bộ cloud
Xem chi tiết `05-Dong-bo-cloud.md`. Tóm tắt quy tắc xung đột:
- Giá trị "tốt nhất" (sao từng màn, điểm cao nhất, điểm lưu boss): lấy **lớn nhất**.
- Tập hợp (sinh vật, huy hiệu): **hợp** hai bên.
- Bộ đếm (đúng/sai/hình vẽ): gửi dạng **thao tác cộng có mã duy nhất**; máy chủ ghi mã đã áp dụng theo người dùng (`applied_ops`), gửi lại không bị cộng trùng.

### 3.4 Nhận diện hình vẽ
Xem `04-Nhan-dien-hinh-ve.md`. CNN 3 tầng tích chập, 6 lớp (5 con vật + "khác"), ngưỡng tin cậy chọn trên tập validation.

## 4. Bảng đối chiếu với yêu cầu (rubric)

| Yêu cầu trong đề | Đáp ứng ở đâu | Minh chứng |
|---|---|---|
| 6 màn / 5 boss / boss +2 cấp | `ProgressRules.cs`, `QuestionBank.cs`, `BossRules.cs` | `Tests/Check-QuestionBank.ps1`, chơi thử màn 1, 5, 6 (xem `07`) |
| Boss có ngoại hình, chuyển động, hành vi riêng | `ForestBridgeScreen.Boss.cs` | Ảnh `AgentScripts/v2_s1_boss.png`, `v2_s5_boss.png` |
| Hướng dẫn, menu, chọn màn, tạm dừng, chơi lại, kết quả, mở khóa | `.Menus.cs`, `.cs` | Ảnh `v2_home.png`, `v2_levels.png`, `v2_s1_win.png` |
| Scene bảo tàng truy cập từ menu | Nút "Bảo tàng sinh vật 3D" → `Museum.unity` | Ảnh `v2_m_*.png` |
| Thắng boss mở sinh vật | `RecordWin` → `SaveData.UnlockCreature` | Log chơi màn 1: `creatures=[crocodile]` |
| Mô hình 3D thật, ánh sáng, camera, hoạt ảnh | `CreatureFactory.cs`, `MuseumScreen.BuildWorld` | Ảnh `v2_m_croc.png` … `v2_m_vulture.png` |
| Xoay, phóng to, chọn sinh vật | `OrbitCamera.cs`, 5 thẻ dưới đáy | Kiểm tra trong Editor (chuột); **chưa thử cảm ứng trên máy thật** |
| Tên, thông tin, câu hỏi | `CreatureCatalog.cs` | Ảnh `v2_m_quiz.png` |
| Phân biệt đã mở / còn khóa | Bóng đen + "?" + ổ khóa | Ảnh `v2_museum_locked.png` |
| Mô hình nhẹ, giấy phép rõ | Tự dựng bằng code, không dùng model bên ngoài | `06-Asset-va-giay-phep.md` |
| Hồ sơ + xác thực | `/api/auth/*`, PBKDF2, token HMAC-SHA256 | `Tests/Check-ProgressApi.ps1` (18/18) |
| Đồng bộ màn, điểm, đúng/sai, sinh vật, huy hiệu | `ProgressSnapshot`, `/api/sync` | Log khôi phục ở `07` |
| Lưu offline, đồng bộ lại | Hàng đợi `PendingOps`, backoff 5→60 giây | Log "Mất kết nối … 1 thay đổi chờ gửi" → "Đã đồng bộ" |
| Quy tắc xung đột, chống gửi trùng | max / hợp / thao tác có mã | Server: `correct=14`, `duplicates=0` |
| Trạng thái lưu/đồng bộ dễ hiểu | Chip trạng thái ở menu, bảng Hồ sơ, góc bảo tàng | Ảnh `v2_home.png` |
| Chỉ truy cập dữ liệu của mình, không nhúng khóa quản trị | Token chứa user id; không có endpoint quản trị; secret chỉ ở máy chủ | `Check-ProgressApi.ps1` (401 khi thiếu/sai token) |
| Demo khôi phục trên bản cài khác | Kịch bản `08`, đã chạy mô phỏng "cài lại" | Log ở `07` |
| Giả định "IO cloud integration" | Mục 5 dưới đây | — |
| Bảng vẽ: xóa, vẽ lại, gửi | `DrawingBoard.cs` (Hoàn tác, Xóa/vẽ lại, Gửi) | Ảnh `v2_draw_result.png` |
| Không chắc chắn → mời vẽ lại | Ngưỡng 0,44, thông báo "Máy chưa chắc chắn" | `MuseumScreen.ShowRecognition` |
| Không bắt buộc để qua màn | Chỉ có trong bảo tàng | — |
| Khảo sát dữ liệu, không nhận đủ 5 loài nếu thiếu | `04` – tinh tinh dùng lớp "monkey", kền kền dùng "bird", game ghi rõ | — |
| Mô hình deep learning thật, tách train/val/test | `ML/Trainer`, chia theo hash `key_id`, kiểm tra trùng | `ML/results/report.md` |
| Bàn giao mã, model, tên lớp, kết quả thật | `ML/`, `Server/Shared/` | test 94,40 % |
| Tiền xử lý thống nhất | `Server/Shared/DrawingRaster.cs` dùng chung | Smoke test qua dịch vụ 95,1 % |
| Hình trống, lỗi mạng, timeout, thiếu tin cậy | Game + dịch vụ đều kiểm tra | `07` |
| Không lưu hình vẽ lâu dài | Hình chỉ nằm trong RAM; API không ghi | `Program.cs` của 2 dịch vụ |
| Dockerfile, compose, phụ thuộc, cấu hình mẫu | `Server/*/Dockerfile`, `Server/docker-compose.yml`, `Server/.env.example` | Chưa build được image (thiếu Docker) |
| Không đưa bí mật vào mã | `KI_TOKEN_SECRET` qua biến môi trường, `.env` bị gitignore | — |
| Lưu bền vững + healthcheck | Volume `progress-data`, `HEALTHCHECK` trong Dockerfile | — |
| Hướng dẫn build/chạy/dừng/kết nối Android | `03-Docker.md`, `02-Cai-dat-chay-build.md` | — |
| Chứng minh game gọi API trong container | **Chưa làm được** – hiện chứng minh với tiến trình local | Việc cần làm ở `09` |
| Phân biệt Docker local và cloud | `03-Docker.md` mục 5 | — |
| Hoạt ảnh boss: chờ, di chuyển, chuẩn bị, tấn công, trúng đòn, thắng, bại | `BossIdle`, `BossTelegraph`, `BossAttack`, `BossHurt`, `BossCelebrate`, `BossDefeated` | `07` |
| Hiệu ứng từng màn | `.Stages.cs`, `.Boat.cs` | `07` |
| Tái sử dụng đối tượng | Pool hạt hiệu ứng (`Particle`), pool vật cản/phao màn 6 | Mã nguồn |
| Ghi nguồn asset, danh sách hình tạm | `06-Asset-va-giay-phep.md` | — |

## 5. Giả định về tiêu chí "IO cloud integration"

Tiêu chí này chưa được giảng viên mô tả chi tiết. Nhóm **giả định** nó nghĩa là: ứng dụng trao đổi dữ liệu vào/ra (input/output) với dịch vụ chạy trên máy chủ qua mạng, cụ thể:
1. Ghi/đọc tiến độ người chơi qua API có xác thực (`/api/sync`, `/api/progress`).
2. Gửi dữ liệu nét vẽ lên dịch vụ suy luận và nhận kết quả (`/api/recognize`).

Hiện máy chủ mới chạy trên máy cá nhân (tiến trình local, Docker chưa cài). Vì vậy **không khẳng định đã đáp ứng đầy đủ tiêu chí** cho đến khi: (a) giảng viên xác nhận cách hiểu, và (b) dịch vụ được triển khai lên một nhà cung cấp cloud thật với HTTPS (các bước ở `03`, mục 5).
