# Tình trạng & kiểm thử — 04/12/2026

Phiên bản này mở rộng project từ 3 màn cầu lên 6 màn theo `promt_unity.txt`: 5 màn có phần thử thách + boss, 1 màn chèo thuyền. Luật chơi, thang độ khó, boss và luật màn thuyền: xem `README.md`.

## Đã làm

- Nâng Editor lên 6000.6.12f1 (từ 6000.5.10f1); thêm package `com.unity.pipeline` để điều khiển và kiểm thử Editor từ dòng lệnh.
- Font Be Vietnam Pro (OFL) để hiển thị đủ dấu tiếng Việt.
- Ngân hàng câu hỏi 10 cấp, sinh ngẫu nhiên; boss luôn = độ khó màn + 2 cấp.
- 5 khung cảnh thử thách (cầu, bụi rậm, dây đu, bầy kiến, bầy chim) và 5 boss có hình dáng, đòn tấn công và cơ chế riêng.
- Màn chèo thuyền 3 làn, kéo ngang/phím, 3 mạng, bất tử 1,5 giây, phao đáp án, sinh hàng luôn có làn trống.
- Điểm lưu boss, Đấu lại boss, Chơi lại cả màn; sao/XP/cấp/mở khóa 6 màn; hiệu ứng phần thưởng.
- Toàn bộ thông số chỉnh được trong Inspector (`Stages`, `Bosses`, `Boat`).
- Nhạc nền riêng cho rừng, boss, thuyền và nhiều âm báo (tổng hợp bằng code); hiệu ứng rung, nổ hạt, chữ bay. Chế độ Giảm chuyển động tắt các hiệu ứng mạnh.

## Đã kiểm thử thực tế

Kiểm thử trong Unity Play Mode (Editor 6000.6.12f1, Game view 1920×1080 và 2400×1080). Game được điều khiển bằng script gọi đúng các hàm mà nút bấm gọi, rồi đọc trạng thái và chụp màn hình để xem. Console: **0 lỗi** sau mỗi lần biên dịch.

| Hạng mục | Kết quả |
|---|---|
| Trang chính: 6 thẻ màn, khóa/mở, sao, XP, cấp | Đạt |
| Màn 1: đúng → lắp ván, sai → "Sai" + đếm lỗi, sai 5 lần → "Cầu đã gãy!" | Đạt |
| Màn 1 → boss Cá sấu: câu cấp 3, đúng −1 máu, sai −1 tim | Đạt |
| Thua boss → Đấu lại boss (vào thẳng boss, hồi đầy) → thắng | Đạt |
| Điểm lưu boss: chọn lại màn có nút "Đấu boss ngay" | Đạt |
| Thắng: sao, +100 XP lần đầu, mở màn kế, lưu PlayerPrefs; chơi lại không cộng thêm XP | Đạt |
| Màn 2 + Nhện: mạng nhện phủ 2 đáp án, chạm 2 lần để gỡ, +5 giây | Đạt |
| Màn 3: hết 20 giây tính 1 lần sai, đồng hồ chạy lại | Đạt |
| Tinh tinh: đáp án đổi chỗ khi còn 45% thời gian | Đạt |
| Màn 4 + Kiến chúa: thắng, 3 sao | Đạt |
| Màn 5 (4 đáp án) + Kền kền: chuỗi đúng gây 2 sát thương, câu 3 bay cao (giảm thời gian) | Đạt |
| Màn 6: sinh hàng, đổi làn, nhặt đúng/sai, va chạm, bất tử, về đích (8/8), hết mạng | Đạt |
| Tạm dừng: màn thường và màn thuyền (vật thể đứng yên, chạy tiếp sau khi bấm Tiếp tục) | Đạt |
| Cài đặt (âm lượng, giảm chuyển động), chạy màn với Giảm chuyển động bật | Đạt (không lỗi) |
| Bố cục 16:9 và 20:9: không chồng chéo, không mất chữ | Đạt |
| Tests/*.ps1 (logic thuần, chạy ngoài Unity): 12.517 + 64 + 8.758 kiểm tra | PASS |

Lỗi tìm ra và đã sửa trong lúc kiểm thử:
- Hạt hiệu ứng có thể bị đứng hình trên màn khi dừng coroutine, nên đã chuyển sang component tự hủy `FxMotion`.
- Thanh thời gian che chữ đếm lỗi, nên đã chuyển lên trên khung câu hỏi.
- Tên boss/nhãn khó đọc trên nền trời sáng, nên đã thêm viền chữ.
- Màn thuyền có thể va vật cản trước khi người chơi kịp lái, nên hai hàng đầu không đặt vật cản vào làn của thuyền.
- Tiêu đề màn thuyền tràn sang sông, nên đã thu nhỏ và xuống dòng ở bờ trái.

## Chưa kiểm thử thực tế

- **Chưa chạy trên điện thoại Android thật**: chưa thử cảm ứng thật (thao tác kéo ở màn thuyền mới thử bằng logic và phím), hiệu năng, vùng an toàn tai thỏ, âm thanh trên loa điện thoại.
- **APK**: đã build được nhưng chưa cài và chạy thử trên thiết bị.
- Chưa thử thao tác chuột thật trong Game view (các lần thử gọi cùng hàm như khi bấm nút). Kéo chuột ở màn thuyền chưa thử bằng tay.
- Chưa nghe âm thanh (máy kiểm thử không phát loa). Chỉ kiểm tra là không có lỗi khi phát.
- Chưa có người chơi trẻ em thử để cân bằng độ khó và tốc độ.

## Build Android

- Đã chuyển nền tảng đang chọn sang Android, tạo `Assets/Settings/Build Profiles/Android.asset`, màn hình ngang (LandscapeLeft), minSdk 26, IL2CPP arm64.
- **Đã build thành công** `Builds/Android/KnowledgeIsland.apk` (18,9 MB, ký bằng debug key). Lần build đầu lỗi do mạng (Gradle không tải được thư viện từ Maven Central, Read timed out); build lại thì thành công. APK chưa được cài lên điện thoại.
- Cách build lại: mở project → File > Build Profiles → Android → Build, hoặc dòng lệnh (đóng Editor trước):
  `unity build C:\KnowledgeIsland --profile Android --output C:\KnowledgeIsland\Builds\Android\KnowledgeIsland.apk --android-debug-key --allow-dirty-build`
- Để đăng Google Play cần keystore riêng (Player Settings > Publishing Settings) và đổi Package Name; debug key chỉ để thử.

## Giới hạn hiện tại

- Hình ảnh là hình khối vẽ bằng code, âm thanh là nhạc tổng hợp đơn giản, chưa có art/sound chuyên nghiệp. Có thể thay dần mà không đổi luật chơi.
- Chỉ có môn toán; lưu tiến độ cục bộ (PlayerPrefs), chưa có tài khoản/cloud.
- Dùng Input Manager cũ: Unity hiện cảnh báo "deprecated" nhưng vẫn chạy. Nên chuyển sang Input System trong tương lai.
- Tiến độ 3 màn của bản cũ không chuyển sang bản mới (khóa lưu mới `KnowledgeIsland.V2.*`).

## Checklist kiểm thử tổng thể (cho người duyệt)

1. Play: trang chính, chỉ màn 1 mở, 0/18 sao.
2. Màn 1: đọc hướng dẫn → trả lời đúng/sai → thấy ván cầu, "Số lần sai"; sai 5 lần → cầu gãy → Chơi lại.
3. Thắng phần cầu → Cá sấu xuất hiện → thử để hết giờ (cá sấu há miệng, mất 1 tim) → thắng → bảng kết quả, màn 2 mở.
4. Thua boss bất kỳ → Đấu lại boss / Chơi lại cả màn / Về trang chính đều đúng.
5. Thoát giữa boss, chọn lại màn → có nút "Đấu boss ngay".
6. Nhện: trả lời sai → gỡ mạng nhện. Tinh tinh: chờ đáp án đổi chỗ. Kiến chúa: sai liên tiếp → kiến nhanh hơn. Kền kền: 2 câu đúng liền → sát thương 2; câu 3 bay cao.
7. Màn 6: kéo ngang/phím ← → đổi làn, nhặt phao đúng/sai, va đá, về đích và hết mạng.
8. Tạm dừng, Hướng dẫn, Âm thanh Bật/Tắt, Cài đặt, Giảm chuyển động.
9. Stop rồi Play: sao, XP, mở khóa, điểm lưu boss và cài đặt vẫn giữ.
10. Game view 16:9, 20:9 (và 4:3 nếu cần máy tính bảng).
11. Trên điện thoại: cài APK, thử chạm, kéo, xoay ngang, âm thanh, nút Back.

## Hướng dẫn trong Editor

- Chỉnh luật: chọn object có **Forest Bridge Screen** trong scene `ForestBridge` → Inspector → `Stages` / `Bosses` / `Boat`. Ctrl+S để lưu scene.
- Đặt lại tiến độ để thử từ đầu: Edit > Clear All PlayerPrefs (xóa cả cài đặt âm thanh).
- Không cần tạo prefab hay kéo thả object: mọi thứ được dựng khi bấm Play. `Editor/ForestBridgeSetup.cs` chỉ dùng khi muốn tạo lại scene trống.
