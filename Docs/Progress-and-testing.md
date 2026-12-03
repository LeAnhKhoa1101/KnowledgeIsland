# Kiểm tra dự án và bước hướng dẫn đầu màn — 07/11/2026

## Hiện trạng qua kiểm tra file

- Unity 6000.5.10f1; scene duy nhất: Assets/Scenes/ForestBridge.unity, đã nằm trong Build Settings.
- ForestBridgeScreen.cs dựng UI khi chạy và quản lý hai màn toán, âm thanh tổng hợp, kết quả, chọn màn và PlayerPrefs.
- Editor/ForestBridgeSetup.cs là tiện ích tạo lại scene. Không chạy tiện ích này trong bước hiện tại, không tạo lại project.
- Không tìm thấy AGENTS.md trong project hoặc hai thư mục cha đã kiểm tra.
- Có trang chính, chọn màn, khóa màn 2 tới khi thắng màn 1, bảng kết quả và nút Về trang chính. Không tự chuyển sang màn kế tiếp.
- Có tự chuyển câu, giới hạn 5 lần sai toàn màn, cầu gãy, chơi lại, lưu sao tốt nhất và bật/tắt âm thanh chung.

## Đúng một bước thực hiện

Sửa luồng chọn màn và chơi lại dùng chung PrepareRound: đặt lại trạng thái, khóa đáp án, hiện hướng dẫn, chỉ bắt đầu nhận đáp án và phát nhạc khi bấm Bắt đầu chơi. Mở lại hướng dẫn không đặt lại câu hỏi/số lần sai. Xóa lựa chọn UI cũ để tránh phím Submit kích hoạt nút phía sau hộp hướng dẫn. Giữ giao diện và tiến trình đã lưu.

## Kiểm thử và bằng chứng

| Kiểm tra | Trạng thái |
| --- | --- |
| Đọc scene, script, cấu hình và luồng điều hướng | Đã kiểm tra tĩnh |
| Biên dịch C# với compiler và tham chiếu Unity | Thực hiện riêng; xem báo cáo trong cuộc trò chuyện |
| Play Mode: chọn màn, hướng dẫn, kết quả, quay về trang chính | Chưa chạy |
| Android thực tế, cảm ứng, nhiều tỉ lệ màn hình | Chưa chạy |

Các bước người dùng kiểm tra:
1. Stop, chờ biên dịch, mở ForestBridge.unity, Play: trang chính xuất hiện.
2. Chọn màn 1: hướng dẫn giữ nguyên tới khi bấm Bắt đầu chơi; bấm đáp án phía sau không tăng số lần sai.
3. Bắt đầu chơi, chọn sai một lần; mở Hướng dẫn rồi đóng: câu hỏi và tổng số lần sai giữ nguyên.
4. Sai đủ 5 lần, chờ cầu gãy, bấm Chơi lại: hướng dẫn xuất hiện lại, câu đầu và 0/5 lần sai; chưa trả lời được trước khi đóng hướng dẫn.
5. Thắng bằng đáp án 5, 5, 8, 7, 9: bảng kết quả; bấm Về trang chính, tự chọn màn 2. Không tự vào màn 2.
6. Chọn màn 2: hướng dẫn hiện; thử đáp án 15, 9, 17, 14, 19.
7. Stop/Play để kiểm tra sao và mở khóa được giữ; không xóa PlayerPrefs hiện có.

## Chênh lệch với đặc tả mới — chưa sửa trong bước này

- Hiện chỉ có 2 màn toán; chưa có 3 thế giới/9 màn và ba nhóm tuổi.
- Đã cập nhật ở bước tiếp theo: cầu thiếu 5 tấm, mỗi câu đúng lắp 1 tấm; màn đầu chỉ có phép cộng trong phạm vi 10.
- Cập nhật 08/11: đã có hình mẫu nhà thám hiểm/thỏ bằng khối UI 2D và thỏ chạy qua cầu khi thắng; chưa có bộ sprite/Animator hoàn chỉnh.
- Cập nhật 08/11: đã có sao dựa trên số câu đúng ngay lần đầu, giữ sao tốt nhất cũ.
- Cập nhật 08/11 sau khi được duyệt: lần đầu thắng +100 XP, chơi lại +0 XP, mỗi 300 XP tăng cấp; màn kế mở bằng hoàn thành màn trước, không yêu cầu cấp 2 cho màn 2.
- Đã có âm lượng nhạc/SFX riêng, giảm chuyển động và nút tạm dừng (08/11); chưa có nghe hướng dẫn hoặc nhạc riêng từng khu vực.
- Âm thanh hiện tổng hợp bằng code; hình là khối màu và font Unity tạm, chưa có bộ tài nguyên hoàn chỉnh hoặc hồ sơ quyền sử dụng đầy đủ.
- Chưa có nhận diện chữ viết/deep learning, cloud, Docker, APK và bằng chứng tích hợp.

Phạm vi giữ 2D/Android ngang; không triển khai 3D/AR và không cam kết điểm rubric. IO cloud tạm hiểu là đọc/ghi dữ liệu cloud, cần hỏi giáo viên nếu yêu cầu thực tế là IoT. Planning/testing/documentation/evidence/demo tiếp tục cập nhật theo từng bước, không coi kiểm tra tĩnh là bằng chứng chạy thực tế.

## Bước tiếp theo đã thực hiện: sửa 5 tấm ván

- Giữ vị trí và màu chủ đạo của giao diện đã duyệt; 5 ô mờ đánh dấu chỗ ván còn thiếu. Khi bắt đầu/chơi lại, các tấm ván thật ẩn đi.
- Mỗi câu đúng lắp đúng 1 tấm, cập nhật Đã sửa: n/5, tự chuyển câu sau hiệu ứng.
- Màn 1: 2+3, 1+4, 4+4, 3+4, 6+3; màn 2 giữ bộ câu hỏi cũ và dùng cùng cơ chế 5 tấm.
- Biên dịch C#: thành công, không có cảnh báo. Kiểm tra dữ liệu bằng script: cả 10 câu có duy nhất một lựa chọn đúng tại chỉ số được cấu hình; 5 câu màn đầu đều là cộng, kết quả không quá 10.
- Chưa chạy Play Mode/Android. Cần thử: bắt đầu có 0 tấm; trả lời đúng lần lượt có 1–5 tấm; sai không thêm ván; sau vài câu đúng rồi sai đủ 5 lần chỉ các ván đã lắp rơi; chơi lại trở về 0/5 và hiện hướng dẫn. Mở hướng dẫn giữa hiệu ứng phải tạm dừng, đóng lại tiếp tục.
- Chưa thêm thỏ/nhà thám hiểm, thay luật sao hay triển khai XP. Sao cũ và khóa màn giữ nguyên.

## Bước XP/cấp/sao — 08/11/2026 (thay thế trạng thái XP/sao ở các bước trước)

- ProgressRules.cs tách quy tắc thưởng khỏi Unity: 100 XP cho mỗi màn đã thắng, cấp bắt đầu 1, mỗi 300 XP tăng cấp. Tổng XP suy ra từ thành tích đã lưu, không tăng dồn khi tải lại. Giữ khóa PlayerPrefs cũ để không mất sao hoặc màn mở.
- Trong mỗi lượt, đếm riêng số lần sai của câu hiện tại; chỉ câu chưa từng sai mới cộng bộ đếm đúng ngay lần đầu. Chuyển câu xóa bộ đếm sai của câu, không xóa tổng số lần sai toàn màn. Chơi lại đặt lại cả hai cùng bộ đếm câu đúng ngay lần đầu.
- Sao: thắng 5 câu đúng ngay lần đầu = 3; 3–4 = 2; 0–2 = 1; thua = 0. Kết quả được xử lý một lần mỗi lượt; thành tích tốt nhất không giảm.
- Trang chính có cấp/tổng XP/thanh XP, bảng kết quả có số câu đúng lần đầu và thưởng XP. Mốc tăng cấp có thông báo chữ; chưa có âm nhạc/hiệu ứng lên cấp riêng.
- Đã chạy Tests/Check-ProgressRules.ps1: 30 kiểm tra PASS, gồm các ngưỡng sao/cấp, thất bại, chơi lại, gọi thưởng lặp, giữ sao tốt nhất và đọc lại thành tích cũ.
- Đã biên dịch code bằng C# compiler và tham chiếu Unity: exit code 0, không lỗi/cảnh báo. Chưa chạy Unity Play Mode hoặc Android, chưa xác nhận PlayerPrefs/UI thực tế.
- Hai màn hiện tại cho tối đa 200 XP; phép kiểm tra mốc 300 XP dùng dữ liệu giả lập của màn thứ ba trong test, không phải một màn đã xây dựng.

Cách duyệt: ghi lại XP hiện tại; chơi lại màn đã thắng, XP phải không tăng; nếu còn màn chưa thắng, thắng màn đó nhận 100 XP. Sai 4 lần ở câu đầu, sau đó trả lời đúng câu đầu và đúng ngay 4 câu còn lại: kết quả lượt là 2 sao (thành tích cũ 3 sao vẫn giữ). Về trang chính, Stop/Play để kiểm tra tiến độ vẫn còn. Không xóa save hiện có để thử.

## Màn 3 — Cầu về đích (bước mới, thay thế giới hạn 2 màn phía trên)

- Thẻ thứ ba trên trang chính trở thành màn chơi: tìm số còn thiếu trong phép cộng/trừ. Giữ bố cục cầu, thêm hướng dẫn riêng cho dấu ?.
- Mở màn 3 khi thắng màn 2, không yêu cầu cấp 2. Các nút và hàm chọn màn dùng cùng quy tắc khóa; giữ quyền chơi lại màn đã hoàn thành từ dữ liệu cũ.
- Thắng ba màn cho tổng 300 XP/cấp 2; không tự vào màn kế tiếp. Trang chính có 3 màn/9 sao. Chưa mở thêm thế giới khác.
- Kiểm tra tự động: 41 kiểm tra ProgressRules đạt; 5 câu màn 3 được kiểm tra bằng cách thay từng lựa chọn vào phép tính, mỗi câu có duy nhất một đáp án đúng tại chỉ số đã cấu hình. C# biên dịch không lỗi/cảnh báo.
- Chưa chạy Play Mode/Android. Cần kiểm tra màn 3 khóa/mở, hướng dẫn, đáp án 4–8–5–9–6, cộng 100 XP lần đầu, cấp 2, chơi lại không tăng XP, Stop/Play giữ kết quả.

## Cài đặt âm thanh và giảm chuyển động — 08/11/2026

- Thêm modal Cài đặt trên trang chính, hai thanh trượt âm lượng độc lập, nghe thử nhạc/âm báo, giảm chuyển động và nút Xong. CanvasGroup chặn chọn màn phía sau khi modal mở.
- Tùy chọn lưu cục bộ; không đổi khóa thành tích. Tắt âm thanh chung vẫn ưu tiên trên các thanh âm lượng. Mở hướng dẫn giảm nhạc còn một phần ba mức đã chọn, kết quả dừng nhạc như trước.
- Giảm chuyển động giữ thời gian phản hồi, bỏ rung/nhảy/trượt/rơi/xoay/phóng to, áp dụng cả ba màn. Chưa thêm nút nghe hướng dẫn.
- Biên dịch C# thành công không cảnh báo. Chưa chạy Play Mode/Android hoặc kiểm tra trực quan/thính giác; các tình huống thao tác và lưu/tải được ghi trong README.

## Nhân vật mẫu và thỏ qua cầu — 08/11/2026

- Nhà thám hiểm gồm mũ, ba lô, áo, giày và mặt; bạn thỏ có tai/khăn. Hình bằng các khối UI tạo trong code, không có ảnh ngoài. Giữ cùng bố cục màn, kích thước nhân vật theo đơn vị Canvas để không giãn ngang theo tỉ lệ màn hình.
- Sau câu thứ 5, coroutine thỏ qua cầu được chờ hoàn tất trước nhạc thắng/bảng kết quả/thưởng XP. Hướng dẫn dừng tiến trình coroutine, đáp án giữ khóa. Giảm chuyển động chuyển thỏ sang bờ đích mà không chạy/nhảy, giữ thời gian phản hồi.
- Chơi lại đặt lại thỏ và nhà thám hiểm; thua giữ thỏ ở bờ an toàn. Hướng dẫn đầu màn nêu mục tiêu giúp thỏ qua sông.
- Đã kiểm tra biên dịch thay đổi logic: không lỗi/cảnh báo. Chưa chạy Play Mode/Android hay xác nhận hình ảnh; cần người dùng kiểm tra các tình huống trong README. Luật XP/sao/mở khóa không thay đổi.

## Tạm dừng / tiếp tục / hủy lượt — 08/11/2026

- Thêm nút Tạm dừng và modal Tiếp tục / Về trang chính. Giải thích trước trên modal rằng về trang chính hủy lượt chưa hoàn thành, giữ thành tích đã lưu.
- Dùng GameplayPaused chung cho đáp án và các coroutine, Pause/UnPause hai AudioSource. Không dựa vào timeScale vì hiệu ứng sử dụng unscaledDeltaTime.
- Về trang chính dừng coroutine, bỏ trạng thái pause và dừng âm thanh. Chọn màn lại đi qua PrepareRound và hướng dẫn. Không sửa quy tắc thưởng/save.
- Bổ sung gọi tạm dừng khi OnApplicationPause; tính năng mobile chưa xác nhận trên thiết bị thật.
- Biên dịch C# không lỗi/cảnh báo. Chưa chạy Play Mode/Android; checklist tạm dừng lúc trả lời/lắp ván/thỏ chạy/cầu gãy và hủy lượt được ghi trong README.

## Phản hồi XP / lên cấp / mở màn — 08/11/2026

- Thêm ba giai điệu tổng hợp riêng và thông báo chữ theo thứ tự chiến thắng → XP → cấp → mở màn; bỏ qua sự kiện không xảy ra. Chờ nhạc trước kết thúc, không chồng giai điệu.
- So sánh trạng thái mở khóa trước/sau khi ghi thành tích để chỉ thông báo màn mới; không báo mở màn thứ 4 chưa có. Cờ mỗi lượt ngăn khởi chạy phản hồi lặp.
- Rời kết quả qua Chơi lại/Về trang chính hủy coroutine/âm báo; lưu thưởng đã hoàn tất trước khi trình diễn nên không mất thưởng khi bỏ qua.
- Chưa có hiệu ứng hình XP bay/hào quang/ổ khóa mở. Âm thanh là prototype tổng hợp bằng code.
- Biên dịch C# thành công; 44 kiểm tra quy tắc đạt, gồm mở màn lần đầu/chơi lại/giới hạn màn khả dụng. Chưa nghe hoặc chạy chuỗi trong Play Mode/Android. Save thật không bị xóa để tạo điều kiện kiểm thử.

## Phản hồi bằng chữ và gợi ý sau hai lần sai — 08/11/2026

- Mỗi lựa chọn đã trả lời có chữ Đúng/Sai, kể cả lần sai thứ 5; ShowQuestion xóa nhãn khi sang câu/chơi lại.
- Dùng questionMistakes hiện có để chỉ đưa gợi ý từ lần sai thứ hai trong một câu; không thay đổi mistakes toàn màn hay firstTryCorrect. Hiển thị số lượt sai còn lại trước khi cầu gãy.
- RefreshStatus giữ lời nhắc/gợi ý khi mở lại hướng dẫn, không đưa gợi ý sớm. Không thay đổi layout hoặc luật thưởng.
- C# biên dịch thành công, không cảnh báo. Chưa kiểm tra trực quan Play Mode/Android. README có tình huống hai lần sai cùng câu, sang câu mới và giảm chuyển động để người dùng duyệt.
