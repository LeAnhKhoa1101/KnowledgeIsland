# Đảo Tri Thức – Knowledge Island

Game học toán cho trẻ 6–13 tuổi. Unity 6000.6.12f1, Android màn hình ngang, không AR.
Phần chơi chính là 2D; có thêm **bảo tàng sinh vật 3D**, **đồng bộ cloud** (máy chủ ASP.NET Core + SQLite, bản sao số liệu lên **Adafruit IO** để xem trên Dashboard), **nhận diện hình vẽ bằng CNN** và cấu hình **Docker**.
Giao diện dùng bộ Jungle GUI (`Resources/JungleUI`); nhân vật, boss, mô hình 3D và âm thanh được dựng bằng code khi chạy.

## Tài liệu bàn giao (`Docs/`)

| File | Nội dung |
|---|---|
| `01-Ke-hoach-va-thiet-ke.md` | Kế hoạch, kiến trúc, bảng đối chiếu rubric, giả định "IO cloud integration" |
| `02-Cai-dat-chay-build.md` | Cài đặt, chạy máy chủ, kết nối Android, build APK |
| `03-Docker.md` | Docker build/chạy/dừng, Docker local khác triển khai cloud |
| `04-Nhan-dien-hinh-ve.md` | Khảo sát dữ liệu, mô hình, kết quả thật, giới hạn |
| `05-Dong-bo-cloud.md` | Xác thực, đồng bộ, xung đột, chống gửi trùng |
| `06-Asset-va-giay-phep.md` | Nguồn asset, giấy phép, hình tạm, hướng dẫn thay thế |
| `07-Kiem-thu-va-minh-chung.md` | Đã chạy / chỉ kiểm tra mã / chưa kiểm thử, log, ảnh |
| `08-Kich-ban-demo.md` | Chơi màn → mở sinh vật 3D → vẽ → đồng bộ |
| `09-Con-thieu-gia-dinh-viec-can-lam.md` | Phần còn thiếu và việc bạn cần làm |
| `10-Cua-hang-vat-pham.md` | Vàng, cửa hàng, vật phẩm, trang phục, đồng bộ kinh tế, đã/chưa kiểm thử |
| `11-Adafruit-IO-va-Docker.md` | Adafruit IO Cloud (feeds, dashboard, tạo tài khoản/Key), Docker cổng 8000, kết nối Editor/Android, Swagger, khắc phục lỗi, đã/chưa kiểm thử |

Thư mục khác: `Server/` (API tiến độ, dịch vụ nhận diện, compose), `ML/` (mã huấn luyện, model, kết quả), `Tests/` (kiểm thử tự động).

## Chạy thử nhanh

1. Mở project bằng Unity 6000.6.12f1, chờ biên dịch xong.
2. Mở `Assets/Scenes/ForestBridge.unity`, bấm **Play** (scene bảo tàng: `Assets/Scenes/Museum.unity`, mở từ menu).
3. Game mở ở trang chính. Chuột thay cho chạm; ở màn thuyền có thể dùng phím ← → (hoặc A/D).

Bản APK thử nghiệm (ký bằng debug key, không dùng để đăng Google Play): `Builds/Android/KnowledgeIsland-v2.apk`. Đồng bộ và nhận diện cần máy chủ: xem `Docs/02` và `Docs/03`.

## Luồng chơi

Trang chính → chọn màn → hướng dẫn → **phần thử thách** → **boss** → bảng kết quả.

- Màn 1 mở sẵn; mỗi màn tiếp theo chỉ mở khi **đã thắng boss** màn trước (màn 6 mở khi thắng boss màn 5).
- Thắng phần thử thách sẽ lưu **điểm lưu boss**. Lần sau chọn màn đó, hướng dẫn có nút **Đấu boss ngay** để không phải làm lại phần thử thách.
- Thua boss: bảng kết quả có **Đấu lại boss** (vào thẳng boss, hồi đầy máu/tim), **Chơi lại cả màn**, **Về trang chính**.
- Thua phần thử thách (hết lượt sai): **Chơi lại** hoặc **Về trang chính**.
- Tạm dừng được ở mọi phần chơi; mở Hướng dẫn giữa chừng cũng dừng thời gian.

| Màn | Tên | Phần thử thách | Boss |
|---|---|---|---|
| 1 | Cây cầu trong rừng | Mỗi câu đúng lắp 1 tấm ván. Mỗi câu **25 giây**. **Sai đủ 5 lần trong màn thì cầu gãy** (tách riêng với tim khi đánh boss). | Cá sấu |
| 2 | Phá bụi rậm mở đường | Mỗi câu đúng phát quang 1 bụi; mỗi câu **25 giây**; sai thì bụi mọc lại (tối đa 6 lần). | Nhện |
| 3 | Đu dây giữa các cây | Mỗi câu có **20 giây**; hết giờ tính là trượt tay (1 lần sai). | Tinh tinh |
| 4 | Cuộc tấn công của bầy kiến | Câu đúng đẩy lùi đàn kiến; mỗi câu **30 giây**; sai thì kiến tiến gần lều. | Kiến chúa |
| 5 | Bầy chim hung ác | 4 đáp án; mỗi câu **30 giây**; câu đúng đuổi 1 con chim; sai thì chim lấy 1 trái cây. | Chim kền kền mẹ |
| 6 | Chèo thuyền vượt sông | Né vật cản, nhặt phao có đáp án đúng. | Không có boss |

Ở các màn 1–5, hết giờ tính là một lần sai (khiên bảo vệ chặn được). Số giây chỉnh ở `Stages[i].secondsPerQuestion`.

Từ lần sai thứ 2 trong cùng một câu, game hiện gợi ý cách tính.

## Thang độ khó (bắt buộc: boss = độ khó màn + 2 cấp)

| Cấp | Nội dung | Tuổi gợi ý | Ví dụ |
|---|---|---|---|
| 1 | Cộng trong phạm vi 10 | 6 | 8 + 1 = ? |
| 2 | Cộng, trừ trong phạm vi 10 | 6–7 | 7 - 5 = ? |
| 3 | Cộng, trừ qua 10 (phạm vi 20) | 7 | 11 - 8 = ?, 9 + 9 = ? |
| 4 | Tìm số còn thiếu (phạm vi 20) | 7 | 9 + ? = 17 |
| 5 | Cộng, trừ có nhớ (phạm vi 100) | 7–8 | 53 + 18 = ? |
| 6 | Bảng nhân, chia 2–5 | 8 | 3 × 7 = ?, 24 : 4 = ? |
| 7 | Bảng nhân, chia 6–9; tìm thừa số | 8–9 | ? × 9 = 27, 36 : 6 = ? |
| 8 | Nhân, chia số lớn; cộng, trừ phạm vi 1000 | 9–10 | 29 × 4 = ? |
| 9 | Biểu thức nhiều phép tính, có ngoặc | 10–11 | (12 + 4) × 3 = ?, 5 + 4 × 6 = ? |
| 10 | Phân số, phần trăm, tìm x | 11–13 | 25% của 80 = ?, 3 × x + 4 = 19.  x = ? |

Ví dụ thực tế từ lúc chơi thử: màn 1 hỏi "8 + 1 = ?" (cấp 1), còn boss Cá sấu hỏi "11 - 8 = ?" (cấp 3). Màn 4 hỏi "9 + ? = 17" (cấp 4), còn Kiến chúa hỏi "24 : 4 = ?" (cấp 6).

Mặc định: màn 1→5 dùng cấp 1→5, boss dùng cấp **3→7** (đúng +2 cấp). Màn 6 dùng cấp 6.
Độ khó màn chỉnh được 1–8 trong Inspector để boss luôn có đủ cấp +2 (tối đa cấp 10). Câu hỏi được sinh ngẫu nhiên, không lặp câu liền nhau, luôn có đúng một đáp án đúng.

## Boss

Chung cho mọi boss: trả lời đúng → ném ngôi sao tri thức, boss mất máu. Trả lời sai hoặc hết giờ → boss phản công, em mất 1 tim, game hiện đáp án đúng và gợi ý. Hết tim thì thua, boss hết máu thì thắng.

| Boss | Máu / Tim / Giây mỗi câu | Cơ chế riêng |
|---|---|---|
| Cá sấu | 4 / 3 / 25 | Bơi qua lại dưới cầu; **há miệng khi sắp hết giờ** để báo hiệu; tấn công bằng cú đớp. |
| Nhện | 5 / 3 / 25 | Sau mỗi câu sai, **mạng nhện phủ 2 đáp án**, phải chạm 2 lần để gỡ (được cộng 5 giây). |
| Tinh tinh | 5 / 3 / 25 | Khi còn 45% thời gian, **các đáp án đổi chỗ**; ném chuối. |
| Kiến chúa | 5 / 3 / 25 | **Đàn kiến bò tới chính là đồng hồ**; mỗi lần em bị đánh, kiến đi nhanh hơn 15% (tối thiểu 12 giây), trả lời đúng thì về tốc độ cũ. |
| Kền kền mẹ | 6 / 3 / 25, 4 đáp án | **Chuỗi đúng** gây thêm 1 sát thương; cứ 3 câu thì **bay cao**, thời gian câu đó còn 70%. |

## Màn 6 – Chèo thuyền (luật đã chọn)

- Game vẫn là màn hình ngang; dòng sông nằm giữa màn hình, trôi dọc, có 3 làn. Câu hỏi nằm trên HUD bên phải.
- Điều khiển: kéo ngang (chạm hoặc chuột) để đổi làn; phím ← → / A D trên máy tính.
- Mỗi câu có 2 đáp án nổi trên phao: 1 đúng, 1 sai, luôn còn 1 làn trống. Một hàng phao không bao giờ có vật cản.
- Hàng vật cản (đá, khúc gỗ) có 1–2 vật, luôn chừa một làn trống; khoảng cách giữa các hàng đủ thời gian đổi làn (tối thiểu 0,55 giây phản xạ + 2 lần chuyển làn).
- Hai hàng đầu tiên không bao giờ đặt vật cản vào làn của thuyền, để người mới có thời gian làm quen.
- Nhặt phao **đúng**: +1 câu, thuyền nhanh dần (0,28 → tối đa 0,42 chiều cao màn/giây). Đủ **8 câu** thì về đích.
- Nhặt phao **sai**: không mất mạng, hiện gợi ý, chờ hàng phao sau của cùng câu hỏi.
- **Bỏ lỡ** phao đúng: không bị phạt, hàng phao sau sẽ xuất hiện lại.
- Va vật cản: mất 1 mạng (có **3 mạng**), sau đó được **bất tử 1,5 giây** (thuyền nhấp nháy). Hết mạng thì thua.
- Sao: tỷ lệ nhặt đúng ngay lần đầu (≥90% 3 sao, ≥60% 2 sao, còn lại 1 sao), nhưng không vượt quá số mạng còn lại.

## Sao, XP, cấp, lưu trữ

- Sao màn 1–5 tính theo tỷ lệ câu đúng ngay lần đầu, gồm cả phần thử thách và boss: ≥90% 3 sao, ≥60% 2 sao, thắng thì ít nhất 1 sao. Chỉ giữ sao cao nhất.
- Lần đầu thắng mỗi màn được +100 XP. Cấp = 1 + XP/300. Bảng kết quả lần lượt báo XP → lên cấp → mở màn mới → hoàn thành cả đảo.
- Lưu bằng PlayerPrefs trên máy, với khóa `KnowledgeIsland.V2.*`, và đồng bộ lên máy chủ khi đăng nhập hồ sơ (`Docs/05`). Điểm mỗi màn được tính và lưu điểm cao nhất. Dữ liệu 3 màn của phiên bản cũ không được dùng lại (nhưng cũng không bị xóa). Cài đặt âm thanh và chế độ giảm chuyển động được giữ nguyên.

## Chỉnh trong Inspector (không cần sửa code)

Chọn GameObject có component **Forest Bridge Screen** trong scene `ForestBridge`:

- **Stages** (6 phần tử): `title`, `difficulty` (1–8), `questionCount`, `maxMistakes`, `optionCount` (2–4), `secondsPerQuestion` (0 = không giới hạn).
- **Bosses** (5 phần tử, cho màn 1–5): `bossName`, `bossHp`, `playerHearts`, `secondsPerQuestion`, `damagePerCorrect`, `optionCount`, và các thông số cơ chế riêng (`webTapsToClear`, `webExtraSeconds`, `swapAtFraction`, `speedupAfterHit`, `minimumSeconds`, `comboBonus`, `highFlightEvery`, `highFlightTimeScale`).
- **Boat**: `difficulty`, `questionsToWin`, `lives`, `startSpeed`, `speedPerCorrect`, `maxSpeed`, `laneChangeSeconds`, `invulnerableSeconds`, `rowGapSeconds`, `swipeThreshold`.

Giá trị mặc định nằm trong `GameDefaults` (`Assets/KnowledgeIsland/GameTuning.cs`). Nếu chưa lưu scene sau khi cập nhật code, Inspector sẽ tự điền giá trị mặc định khi mở component. Bấm Ctrl+S để lưu scene với các giá trị đó.

## Cấu trúc code

| File | Nội dung |
|---|---|
| `QuestionBank.cs` | Thang 10 cấp, sinh câu hỏi, gợi ý, `QuestionDeck` chống lặp câu. |
| `BossRules.cs` | `BossFight` (máu, tim, chuỗi đúng), luật kiến chúa và kền kền. |
| `BoatRules.cs` | Bộ sinh hàng sông công bằng, khoảng cách hàng tối thiểu. |
| `ProgressRules.cs` | Sao, XP, cấp, mở khóa màn. |
| `GameTuning.cs` | Các lớp cấu hình hiện trong Inspector và giá trị mặc định. |
| `Shapes.cs` | Sprite hình học sinh khi chạy (tròn, lá, tim, sao, mạng nhện…). |
| `ForestBridgeScreen.cs` | HUD, trang chính, hướng dẫn, kết quả, cài đặt, tạm dừng, âm thanh, hiệu ứng. |
| `ForestBridgeScreen.Stages.cs` | Phần thử thách và khung cảnh 5 màn. |
| `ForestBridgeScreen.Boss.cs` | Trận boss và 5 boss. |
| `ForestBridgeScreen.Boat.cs` | Màn chèo thuyền. |
| `ForestBridgeScreen.Menus.cs` | Trang chính, chọn màn, cài đặt, hồ sơ & đồng bộ, thành tích. |
| `UiKit.cs`, `UiMotion.cs` | Thành phần giao diện Jungle GUI; phản hồi nút, bảng hiện mượt, chuyển động nền. |
| `SaveData.cs`, `CloudSync.cs`, `CloudModels.cs` | Lưu cục bộ, hàng đợi thao tác, đồng bộ HTTP, nhận diện. |
| `Museum/*.cs` | Bảo tàng 3D: mô hình + hoạt ảnh, camera quỹ đạo, thông tin/câu đố, bảng vẽ. |

Tên class `ForestBridgeScreen` được giữ để scene cũ vẫn tham chiếu đúng.

## Kiểm thử tự động (không cần Unity)

```powershell
cd Tests
powershell -ExecutionPolicy Bypass -File .\Check-QuestionBank.ps1   # 12.517 kiểm tra: đáp án đúng duy nhất, đúng cấp, boss = +2
powershell -ExecutionPolicy Bypass -File .\Check-ProgressRules.ps1  # 64 kiểm tra: sao, XP, mở khóa
powershell -ExecutionPolicy Bypass -File .\Check-BossAndBoat.ps1    # 8.758 kiểm tra: máu/tim, luôn có làn trống, khoảng cách hàng
```

Kiểm thử API: `Check-ProgressApi.ps1` (cần máy chủ đang chạy). Tình trạng kiểm thử bản mới: `Docs/07-Kiem-thu-va-minh-chung.md` (bản cũ: `Docs/Progress-and-testing.md`).

Font Be Vietnam Pro (giấy phép SIL OFL, xem `Assets/KnowledgeIsland/Resources/Fonts/BeVietnamPro-OFL.txt`).
