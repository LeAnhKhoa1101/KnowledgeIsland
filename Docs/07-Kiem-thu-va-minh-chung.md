# 07 – Kiểm thử và minh chứng (04/12/2026)

Quy ước: **Đã chạy** = thực sự thực thi và quan sát kết quả · **Chỉ kiểm tra mã** = đọc/biên dịch, chưa chạy · **Chưa kiểm thử** = chưa làm.
Không có kết quả nào trong file này là giả định hay ước lượng.

Môi trường: Windows 11, Unity 6000.6.12f1 Play Mode (game được điều khiển bằng script gọi đúng các hàm mà nút bấm gọi, rồi đọc trạng thái và chụp Game view), máy chủ chạy dạng tiến trình .NET 8 local (cổng 8080 + 8081). **Không có thiết bị Android thật, không có Docker.**

## 1. Biên dịch / build

| Hạng mục | Kết quả | Loại |
|---|---|---|
| Unity biên dịch toàn bộ script | 0 lỗi, 1 cảnh báo (Input Manager sắp ngừng hỗ trợ) | Đã chạy |
| Build APK Android (`unity build --profile Android`) | Thành công, `Builds/Android/KnowledgeIsland-v2.apk` 21,5 MB; log `Logs/agent-build-v2.txt` | Đã chạy |
| `dotnet build` ProgressApi, Recognizer, Trainer | 0 lỗi | Đã chạy |
| Build Docker image | — | **Chưa kiểm thử** (chưa cài Docker) |

## 2. Kiểm thử tự động

Kết quả lần chạy cuối lưu ở `Tests/last-run.txt`.

| Script | Kết quả |
|---|---|
| `Tests/Check-ProgressApi.ps1` (đăng ký, đăng nhập, sai mật khẩu, token sai/thiếu → 401, cách ly người dùng A/B, gộp max/hợp, thao tác trùng không cộng 2 lần, giá trị ngoài phạm vi, health…) | **18 passed, 0 failed** |
| `Tests/Check-ProgressRules.ps1` | 64 kiểm tra đạt |
| `Tests/Check-QuestionBank.ps1` (boss luôn = màn + 2 cấp…) | 12.517 kiểm tra đạt |
| `Tests/Check-BossAndBoat.ps1` | 8.758 kiểm tra đạt |
| `ML/Trainer gradcheck` (đạo hàm CNN) | Đạt (chạy trong phiên phát triển) |

## 3. Kiểm thử trong game (Play Mode)

| Kịch bản | Kết quả quan sát | Minh chứng |
|---|---|---|
| Menu mới (Jungle GUI) | Hiển thị đúng chữ tiếng Việt, chip hồ sơ, nút bảo tàng | `AgentScripts/v2_home.png` |
| Chọn màn, thành tích, hồ sơ | Hiển thị đúng; sửa ổ khóa che chữ ở thẻ màn | `v2_levels.png`, `v2_ach.png`, `v2_profile.png` |
| Màn 1: 2 câu sai (gợi ý xuất hiện) → 5 câu đúng → boss cá sấu: 1 sai (mất 1 tim, có báo trước đòn) → thắng | Kết quả 2/3 sao, **Điểm 1100 • Kỷ lục mới**, mở màn 2, `creatures=[crocodile]`, huy hiệu `stage_1`, đếm đúng 9/sai 3 | `v2_s1_learn.png`, `v2_s1_boss.png`, `v2_s1_win.png` |
| Màn 5 + boss kền kền mẹ: 1 sai → thắng | Điểm 1200, huy hiệu `stage_5`, tự đồng bộ sau khi thắng | `v2_s5_boss.png` |
| Màn 6 chèo thuyền: thắng 8/8; lần khác va 3 lần → hết mạng | Đúng luật 3 mạng | `v2_s6_play.png` |
| Pool đối tượng | Sau 2 lượt chơi thuyền: 24 hạt hiệu ứng được tái dùng (tổng số object hạt vẫn 24), vật cản/phao được thu hồi vào pool | Log `Pool.Stats` |
| Bảo tàng khi chưa mở gì | Bóng đen, dấu "?", ổ khóa, gợi ý "Đánh bại Cá sấu ở Màn 1" | `v2_museum_locked.png` |
| Bảo tàng đủ 5 sinh vật | 5 mô hình 3D có ánh sáng, bóng, hoạt ảnh riêng | `v2_m_croc.png`, `v2_m_spider.png`, `v2_m_chimp.png`, `v2_m_ant.png`, `v2_m_vulture.png` |
| Câu đố bảo tàng | Sai → đỏ, "Chưa đúng…"; đúng → xanh, giải thích, huy hiệu `quiz_crocodile` | `v2_m_quiz.png` |
| Bảng vẽ: hình quá nhỏ | "Hình hơi nhỏ, em vẽ to hơn…" (không gửi) | Log |
| Bảng vẽ: hình nhện → gửi | Game → API (lúc đó cổng 8080, nay 8000) → recognizer: "Máy đoán đúng: Nhện!" 100 %, huy hiệu `artist_spider` | `v2_draw_result.png` |
| Đồng bộ: đăng ký từ game | "Đã đồng bộ lúc 12:30 • Bé thử nghiệm", hàng đợi = 0 | Log mục 4 |
| Mất mạng (đổi sang máy chủ không tồn tại) | "Mất kết nối — đã lưu trên máy (1 thay đổi chờ gửi)" → đổi lại → "Đã đồng bộ" | Log mục 4 |
| Cài lại (xóa toàn bộ dữ liệu game, device id mới) → đăng nhập | Khôi phục sao, điểm, đúng/sai, sinh vật, huy hiệu | Log mục 4 |
| Console Unity sau mọi kịch bản | 0 lỗi | `console status` |

## 4. Log đồng bộ (trích nguyên văn, user thử nghiệm `demo_12445`)

```
Register → True:Xin chào Bé thử nghiệm! | status=Syncing … stars=[2,0,0,0,0,0] best0=1100 correct=9 wrong=3 creatures=[crocodile] badges=[stage_1] pending=2
Sync     → status=Synced text='Đã đồng bộ lúc 12:30 • Bé thử nghiệm' … pending=0
+3 đúng  → status=Idle text='Có thay đổi mới (1 thay đổi chờ gửi)' … correct=12 pending=1
Sync     → status=Synced … correct=12 pending=0
Reinstall→ device=94cf5509 | stars=[0,0,0,0,0,0] best0=0 correct=0 wrong=0 creatures=[] badges=[] pending=0
Login    → True:Xin chào Bé thử nghiệm! | status=Synced … stars=[2,0,0,0,0,0] best0=1100 correct=12 wrong=3 creatures=[crocodile] badges=[stage_1] pending=0
Offline  → status=Offline text='Mất kết nối — đã lưu trên máy (1 thay đổi chờ gửi)' … correct=14 pending=1
Online   → status=Synced … correct=14 pending=0
Server GET /api/progress → "correct":14,"wrong":3,"creatures":["crocodile"],"badges":["stage_1"],"unlockedStages":2,"duplicates":0
GET /api/progress không token → 401
```

## 5. Nhận diện hình vẽ

Xem `04` mục 5: test 94,40 %; qua dịch vụ 1332/1400; qua API 26/28; recognizer tắt → 503 (`ML/results/recognizer-down-503.txt`); vượt giới hạn → 429.

## 6. Lỗi tìm thấy khi kiểm thử và đã sửa

| Lỗi | Sửa |
|---|---|
| Thiếu module UnityWebRequest/Physics/JSON trong manifest → không biên dịch | Thêm `com.unity.modules.unitywebrequest`, `physics`, `jsonserialize` |
| Trùng tên `Input` (UiKit) trong MuseumScreen | Gọi `UnityEngine.Input` |
| Sinh vật khóa vẫn hiện màu (MaterialPropertyBlock đè màu bóng đen) | Đổi vật liệu và xóa property block khi khóa, khôi phục khi mở |
| Nút câu đố quá dẹt, chữ tiêu đề xuống dòng, emoji 🔒 không có trong font | Chỉnh bố cục, bỏ emoji |
| Bảng vẽ bị kéo giãn thành hình chữ nhật | Thêm `SquareFit` giữ bảng vuông |
| Câu đố: bấm đáp án sau khi đã trả lời đúng ghi đè thông báo | Bỏ qua nút đã khóa |
| Chọn màn khi bảng kết quả cũ còn mở | `SelectStage` ẩn bảng kết quả |
| Ổ khóa che mô tả ở thẻ chọn màn | Thu nhỏ, đặt dưới chữ |
| Cửa hàng: bộ đếm vàng lỗi NullReference khi tạo (OnEnable chạy trước khi gán nhãn) | Kiểm tra null, gán chữ sau khi tạo |
| Thanh vật phẩm che nhân vật trong trận boss (nhân vật đứng bên phải) | Thanh tự chuyển sang mép trái khi nhân vật ở nửa phải |
| Máy chủ: snapshot không có `equippedSkin` (app cũ) đặt lại trang phục về mặc định | Trường mặc định null, chỉ nhận khi client gửi và đã sở hữu |
| Thoát Play Mode báo "Cloud Sync" tạo lại trong OnDestroy | Dùng `CloudSync.HasInstance` |
| Túi đồ: ô vật phẩm/trang phục không dồn chỗ, chữ chật | Xếp lại theo số món đang có |

## 7. Chưa kiểm thử (cần bạn làm)

- **Chạy APK trên điện thoại Android thật**: cảm ứng (kéo xoay/chụm phóng to bảo tàng, vẽ bằng ngón tay, kéo đổi làn), tai thỏ/safe area, hiệu năng và FPS (không cam kết số FPS khi chưa đo).
- Kết nối từ điện thoại tới máy chủ qua Wi‑Fi LAN.
- Docker: build image, healthcheck, volume, game gọi API trong container (`03` mục 4).
- Triển khai cloud công cộng + HTTPS.
- Độ chính xác nhận diện với hình vẽ của trẻ em.
- Hai thiết bị cùng hồ sơ chơi song song.
- Cửa hàng trên điện thoại thật; thưởng vàng khám phá sinh vật khi Recognizer chạy; hai máy cùng tiêu một số vàng (xem `10` mục 9).
