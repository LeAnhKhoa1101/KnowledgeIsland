# Đảo Tri Thức — Unity 2D, Android ngang

## Chạy thử

Dừng Play Mode, chờ Unity biên dịch, mở Assets/Scenes/ForestBridge.unity rồi nhấn Play. Game bắt đầu tại giao diện chính. UI được dựng khi chạy bởi Assets/KnowledgeIsland/ForestBridgeScreen.cs.

## Giao diện chính

- Chọn màn 1: Cây cầu trong rừng, phép cộng trong phạm vi 10.
- Màn 2: Cầu thử thách, cùng bố cục cầu, cộng/trừ trong phạm vi 20. Mở khóa sau khi thắng màn 1.
- Màn 3: Cầu về đích, tìm số còn thiếu; mở sau khi thắng màn 2.
- Cách chơi: hiển thị hướng dẫn tổng quát.
- Thành tích: hiển thị sao tốt nhất mỗi màn.
- Âm thanh: bật/tắt nhạc và hiệu ứng.

## Vòng chơi

Chọn màn sẽ hiện hướng dẫn trước khi trả lời. Mỗi màn có 5 câu. Trả lời đúng: dấu nhân vật lắp thêm 1 tấm ván và di chuyển trong khoảng 0,8 giây rồi tự sang câu tiếp theo. Sai có gợi ý; sai đủ 5 lần trong cả màn thì cầu gãy và thất bại. Mở hướng dẫn sẽ tạm dừng chuyển động.

Sau hiệu ứng kết thúc, bảng kết quả có Chơi lại và Về trang chính. Chọn Về trang chính để xem thành tích, chọn màn tiếp theo hoặc dùng các chức năng khác.

Thắng và đúng ngay lần đầu 5/5 câu: 3 sao; 3–4/5 câu: 2 sao; 0–2/5 câu: 1 sao. Thua: 0 sao. Kết quả kém hơn không ghi đè sao tốt nhất. Thành tích, mở khóa và tùy chọn âm thanh được lưu cục bộ bằng PlayerPrefs, chưa đồng bộ tài khoản.

## Các tình huống cần duyệt trong Unity

1. Lần đầu: trang chính, màn 1 mở, màn 2 khóa.
2. Chọn màn 1: thấy hướng dẫn; đóng hướng dẫn rồi chơi bình thường.
3. Thắng màn 1 với đáp án 5, 5, 8, 7, 9; chọn Về trang chính: màn 2 mở và sao cập nhật.
4. Chọn màn 2: tiêu đề Cầu thử thách; đáp án đúng lần lượt 15, 9, 17, 14, 19.
5. Thua bất kỳ màn nào: cầu gãy, bảng kết quả có Chơi lại và Về trang chính.
6. Chơi lại: câu đầu, 0 lần sai, cầu khôi phục; số sao tốt nhất vẫn giữ.
7. Stop rồi Play: thành tích và tùy chọn âm thanh vẫn giữ.
8. Bật/tắt âm thanh từ trang chính và kiểm tra đồng bộ với nút trong màn.
9. Thử Game view 16:9 và 20:9.

Đã kiểm tra biên dịch C#. Chưa kiểm thử trực tiếp giao diện, âm thanh, lưu tiến độ trong Play Mode hoặc trên Android cho bản cập nhật này.



## XP, cấp và sao — 08/11/2026

Mỗi màn đã thắng đóng góp 100 XP đúng một lần. Chơi lại hoặc thất bại không thêm XP. Cấp = 1 + phần nguyên(tổng XP / 300); trang chính có tổng XP và thanh tiến độ trong cấp. Mở màn dựa trên thắng màn trước, không dựa vào cấp.

XP được suy ra từ các khóa sao tốt nhất đã lưu, không duy trì một bộ đếm cộng dồn riêng. Dữ liệu cũ được giữ nguyên, mỗi màn đã thắng tự được ghi nhận 100 XP; đọc lại dữ liệu không thể nhân đôi phần thưởng. Đây là cơ chế cục bộ, chưa có đồng bộ cloud. Ba màn hiện tại cho tối đa 300 XP, đủ lên cấp 2 khi thắng cả ba lần đầu.

Luật sao mới đếm số câu đúng ngay lần chọn đầu, không dùng tổng số lần sai. Ví dụ sai 4 lần ở riêng câu 1 rồi đúng ngay 4 câu còn lại: thắng nhận 2 sao. Sao tốt nhất cũ vẫn được giữ; không hạ thành tích cũ khi áp dụng luật mới.

Chạy Tests/Check-ProgressRules.ps1 bằng PowerShell để kiểm tra quy tắc độc lập với Unity. Script không truy cập PlayerPrefs thật. Kiểm thử cần làm trong Play Mode: chơi lại không tăng XP; sai ở một câu không ảnh hưởng việc ghi nhận lần đầu của câu sau; mở lại hướng dẫn không đặt lại bộ đếm; về trang chính và Stop/Play giữ tiến độ. Chưa kiểm thử UI, PlayerPrefs hay Android thực tế trong bước này.


## Màn 3: Cầu về đích

Thắng màn 2, bấm Về trang chính rồi tự chọn màn 3. Hướng dẫn riêng giải thích dấu ?. Năm câu có đáp án lần lượt 4, 8, 5, 9, 6. Mỗi đáp án đúng lắp một tấm ván và tự chuyển câu; sai đủ 5 lần toàn màn vẫn thất bại. Thắng lần đầu nhận 100 XP, đưa tổng của ba màn lên 300 XP/cấp 2. Chơi lại không tăng XP.

Trang chính hiển thị 3 màn và tối đa 9 sao. Cả ba dùng chung bố cục cầu của Rừng Toán Học; chưa có màn Hình Học/Từ Vựng, chưa thêm nhân vật và thỏ. Hiện lên cấp được thông báo bằng chữ, chưa có âm nhạc/hiệu ứng lên cấp riêng.

Kiểm thử tự động: Tests/Check-ProgressRules.ps1 (41 kiểm tra quy tắc) và Tests/Check-ThirdStage.ps1 (5 phép tính có một đáp án đúng). Chưa kiểm thử trực tiếp Play Mode hoặc Android của bước này. Hãy kiểm tra khóa trước khi thắng màn 2, mở sau khi thắng, hướng dẫn, thắng/thua/chơi lại và lưu cấp 2 sau Stop/Play.

## Cài đặt âm thanh và chuyển động — 08/11/2026

Từ trang chính, chọn Cài đặt ở góc trên bên phải. Có hai thanh âm lượng 0–100% cho nhạc nền và hiệu ứng âm thanh, nút Nghe thử nhạc/Dừng nghe thử và Thử âm báo. Nút Âm thanh chung vẫn ưu tiên tắt cả hai kênh, kể cả nghe thử; bật lại từ trang chính nếu cần nghe.

Giảm chuyển động loại bỏ rung đáp án, nhảy/di chuyển liên tục của dấu nhân vật, ván trượt/rơi/xoay và phóng to khi thắng. Các trạng thái đúng/sai, ván được lắp hoặc biến mất và khoảng chờ phản hồi vẫn giữ. Tùy chọn này áp dụng cho cả ba màn.

Bấm Xong để lưu và về trang chính; dừng toàn bộ âm thanh nghe thử. Âm lượng và giảm chuyển động lưu bằng PlayerPrefs, cũng được lưu khi ứng dụng tạm dừng hoặc scene đóng. Các khóa sao/XP không thay đổi. Giá trị mặc định giữ âm thanh cũ: nhạc 12%, hiệu ứng 35%, giảm chuyển động tắt.

Kiểm tra cần thực hiện trong Play Mode:
1. Mở Cài đặt: không bấm được chọn màn ở phía sau.
2. Bật âm thanh chung, nghe thử nhạc, kéo riêng nhạc về 0%; thử âm báo vẫn nghe được nếu âm lượng hiệu ứng lớn hơn 0.
3. Đổi lại nhạc, kéo riêng hiệu ứng về 0%; âm báo im lặng nhưng nhạc vẫn phát.
4. Xong: âm thanh nghe thử dừng; vào màn, mức âm lượng đã chọn được áp dụng.
5. Bật Giảm chuyển động; trả lời sai không rung, trả lời đúng không nhảy, sai đủ 5 lần không có ván rơi/xoay. Phản hồi chữ vẫn còn.
6. Stop/Play: mở Cài đặt và kiểm tra giá trị, trạng thái, sao/XP được giữ.

Đã kiểm tra biên dịch C# không lỗi/cảnh báo. Chưa thao tác các thanh trượt hoặc nghe âm thanh trong Unity, chưa kiểm thử Android cho bước này.

## Nhân vật và bạn thỏ — 08/11/2026

Thay ký hiệu sao bằng nhà thám hiểm đội mũ, mang ba lô; thêm thỏ có tai dài và khăn xanh ở bờ trái. Đây là hình mẫu kiểu khối 2D tạo bằng các UI Image trong code, không phải bộ sprite/Animator hoàn chỉnh và không dùng tài nguyên hình ảnh tải ngoài.

Khi trả lời đúng đủ 5 câu, thỏ chạy/nhảy nhẹ qua cầu trong khoảng 1,6 giây rồi mới phát nhạc thắng và hiện kết quả. Trong lúc thỏ qua cầu, đáp án vẫn khóa. Mở hướng dẫn tạm dừng thỏ; đóng tiếp tục. Khi giảm chuyển động bật, thỏ chuyển vị trí ngay, không nhảy, vẫn giữ khoảng chờ phản hồi. Khi thua, thỏ ở bờ trái; nhà thám hiểm trở về bờ, không có hình ảnh rơi xuống nước. Chơi lại hoặc chọn màn khác đặt lại cả hai nhân vật.

Cần chạy thử Play Mode: thắng một màn, mở/đóng hướng dẫn lúc thỏ qua sông, chơi lại để kiểm tra thỏ trở về bờ trái; thử thua và bật Giảm chuyển động. Kiểm tra thêm 16:9 và 20:9. Chưa xác nhận hình ảnh/chuyển động trong Unity hoặc Android ở bước này.

## Tạm dừng — 08/11/2026

Nút Tạm dừng nằm bên trái khu vực câu hỏi, dưới Đã sửa. Hộp thoại có Tiếp tục và Về trang chính, ghi rõ về trang chính sẽ hủy lượt đang chơi. Thành tích đã lưu không bị xóa.

Tạm dừng khóa xử lý đáp án và dừng các coroutine chuyển động (ván, nhà thám hiểm, thỏ) bằng trạng thái chung, không dùng Time.timeScale. Nhạc/âm báo dùng Pause/UnPause. Tiếp tục giữ câu hỏi, số lần sai, bộ đếm đúng lần đầu và tiến trình sửa cầu. Về trang chính dừng coroutine và âm thanh, không ghi thưởng cho lượt chưa tới bảng kết quả; lần chọn màn sau bắt đầu lại có hướng dẫn.

OnApplicationPause yêu cầu mở hộp Tạm dừng nếu đang chơi, không tự tiếp tục khi quay lại app. Hộp hướng dẫn đang mở vốn đã chặn gameplay nên không chồng thêm hộp tạm dừng. Hành vi chuyển nền trên Android chưa được thử.

Kiểm tra trong Play Mode:
- Đang ở một câu: Tạm dừng, thử chạm đáp án phía sau; số lần sai không tăng. Tiếp tục giữ nguyên câu.
- Bấm Tạm dừng khi ván đang lắp hoặc thỏ đang chạy: đứng yên; Tiếp tục nối lại.
- Tạm dừng khi cầu gãy: không hiện kết quả trước khi tiếp tục.
- Từ tạm dừng chọn Về trang chính: không cộng XP; chơi lại có 0/5 tấm ván, 0 lần sai, hướng dẫn đầu màn, thỏ ở bờ trái.
- Thử cả khi Giảm chuyển động bật và khi tắt âm thanh chung.

Đã biên dịch C#; chưa chạy các tình huống trên trong Play Mode/Android.

## Âm báo nhận thưởng theo thứ tự — 08/11/2026

Sau bảng kết quả thắng, chờ nhạc chiến thắng phát xong, lần lượt hiện chữ và phát âm báo nhận XP, lên cấp, mở màn (chỉ khi có sự kiện tương ứng). Mỗi thông báo ở lại tối thiểu 1,2 giây. Không phát chồng giai điệu. Thắng màn đã hoàn thành không báo nhận XP/mở khóa lại. Màn 3 không thông báo mở màn 4 chưa xây dựng.

Nút Chơi lại/Về trang chính vẫn dùng được ngay; rời kết quả hủy chuỗi âm báo, không ảnh hưởng phần thưởng đã lưu. Tắt âm thanh hoặc kéo hiệu ứng về 0 vẫn xem được thông báo chữ. Đây là giai điệu tổng hợp tạm do code tạo, chưa có hoạt ảnh XP bay, ổ khóa mở hoặc hào quang lên cấp.

Kiểm thử cần làm trong Play Mode: thắng màn mới để nghe thứ tự; thắng lại chỉ có nhạc chiến thắng; trở về trang chính giữa chuỗi không còn âm báo; tắt âm thanh vẫn có chữ. Nếu đã thắng cả ba màn từ trước, không phát lại sự kiện nhận XP/mở màn là đúng; không xóa save để ép kiểm thử. Đã kiểm tra logic quy tắc với dữ liệu thử riêng; chưa nghe kiểm chứng trong Unity/Android.

## Phản hồi đáp án và gợi ý — 08/11/2026

Lựa chọn đã bấm hiện kèm chữ Đúng hoặc Sai, cùng màu và âm báo, nên không phụ thuộc riêng vào màu sắc. Nhãn được xóa khi chuyển câu hoặc chơi lại. Lần sai thứ 5 cũng đánh dấu Sai trước khi cầu gãy.

Sai lần đầu trong một câu: lời nhắc tính lại và số lượt sai còn lại. Sai từ lần thứ hai trong cùng câu: thêm gợi ý. Mở rồi đóng hướng dẫn giữ lời nhắc/gợi ý. Sang câu mới, bộ đếm gợi ý đặt lại nhưng tổng lần sai toàn màn giữ nguyên.

Thử trong Play Mode: câu 1 chọn 4 một lần (không gợi ý), đợi rung xong rồi chọn 4 lần nữa (có gợi ý); chọn 5 (Đúng) và tự sang câu 2. Sang câu 2, thử sai một lần: chưa có gợi ý dù tổng đã sai 3 lần. Mở/đóng hướng dẫn kiểm tra lời nhắc vẫn còn. Thử với Giảm chuyển động bật để thấy chữ Đúng/Sai không phụ thuộc hiệu ứng rung. Code đã biên dịch, chưa thực hiện các thao tác này trong Unity/Android.
