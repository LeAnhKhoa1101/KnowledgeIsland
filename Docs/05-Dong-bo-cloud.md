# 05 – Đồng bộ cloud

## 1. Hồ sơ và xác thực

- Đăng ký: `POST /api/auth/register {username, password, displayName}`. Tên đăng nhập `a-z 0-9 _`, 3–20 ký tự; mật khẩu 6–64 ký tự. **Không thu email hay thông tin cá nhân.**
- Mật khẩu lưu bằng PBKDF2-SHA256 (salt ngẫu nhiên, 120.000 vòng), không lưu dạng rõ.
- Đăng nhập trả **token ký HMAC-SHA256** (hạn 90 ngày) chứa id người dùng. Khóa ký `KI_TOKEN_SECRET` chỉ có trên máy chủ.
- Mọi API dữ liệu (`/api/me`, `/api/progress`, `/api/sync`) lấy id người dùng **từ token**, không nhận id từ client ⇒ người chơi chỉ đọc/ghi dữ liệu của mình. Không có endpoint quản trị; game không chứa khóa nào.
- Chống dò mật khẩu: 10 lần đăng nhập/đăng ký mỗi phút mỗi IP.

## 2. Dữ liệu đồng bộ (`ProgressSnapshot`)

sao từng màn (6), điểm cao nhất từng màn, điểm lưu boss, số màn đã mở, số câu đúng, số câu sai, số hình vẽ được nhận ra, danh sách sinh vật, danh sách huy hiệu.

## 3. Luồng đồng bộ

1. Mọi thay đổi ghi ngay vào máy (PlayerPrefs) → game chơi được hoàn toàn khi không có mạng.
2. Bộ đếm được ghi vào hàng đợi `PendingOps` dạng `{id duy nhất, key, delta}`; nhiều lần cộng liên tiếp được gộp vào một thao tác chưa gửi.
3. `CloudSync` gửi `POST /api/sync {deviceId, snapshot, ops}` sau 2 giây không có thay đổi mới (gộp thay đổi), khi mở game, khi đăng nhập và khi bấm "Đồng bộ ngay".
4. Máy chủ gộp theo quy tắc mục 4 trong một transaction SQLite, trả trạng thái đã gộp + danh sách id thao tác đã nhận. Game áp dụng trạng thái đó và xóa các thao tác đã được xác nhận.
5. Lỗi mạng: trạng thái "Mất kết nối — đã lưu trên máy (n thay đổi chờ gửi)", thử lại với thời gian chờ tăng dần 5 → 10 → 20 → 40 → 60 giây và khi mạng trở lại. Lỗi 401 (token hết hạn): xóa token, yêu cầu đăng nhập lại, dữ liệu trên máy vẫn giữ.

## 4. Quy tắc xung đột

| Loại | Quy tắc | Lý do |
|---|---|---|
| Sao, điểm cao nhất, điểm lưu boss, số màn mở | `max(máy chủ, máy)` | Thành tích chỉ tăng, không mất khi chơi trên 2 máy |
| Sinh vật, huy hiệu | hợp hai tập | Đã nhận thì không mất |
| Đúng / sai / hình vẽ | cộng các thao tác, mỗi id chỉ cộng **một lần** (bảng `applied_ops` theo người dùng) | Gửi lại sau mất mạng không bị cộng trùng; 2 máy cùng chơi thì cộng dồn đúng |

## 5. Đăng nhập trên máy khác / cài lại

- Đăng nhập bằng hồ sơ khác với chủ dữ liệu trên máy: dữ liệu máy được thay bằng dữ liệu hồ sơ trên máy chủ (không trộn dữ liệu 2 người).
- Máy đang chơi khách (chưa đăng nhập) rồi tạo/đăng nhập hồ sơ: tiến độ khách được gộp vào hồ sơ.
- Đăng xuất: thử gửi nốt thay đổi rồi mới xóa token.

## 6. Hiển thị trạng thái

Chip ở menu chính và góc bảo tàng: "Chưa đăng nhập — tiến độ lưu trên máy này", "Đang đồng bộ…", "Đã đồng bộ lúc 12:30 • Tên", "Có thay đổi mới (n thay đổi chờ gửi)", "Mất kết nối — đã lưu trên máy (…)", lỗi máy chủ.

## 6b. Adafruit IO (bản cập nhật 09/12/2026)

Máy chủ gửi bản sao tóm tắt (XP, cấp, vàng, màn, sao, câu đúng/sai, % AI đoán trúng, trạng thái, JSON rút gọn) lên 10 feeds Adafruit IO sau mỗi lần đồng bộ, qua hàng đợi gộp và giới hạn tốc độ. Game có thêm Cài đặt ▸ **Lưu trữ và đồng bộ dữ liệu** (bật/tắt tự động đồng bộ, Đồng bộ ngay, Khôi phục tiến trình có so sánh hai bản lưu, Kiểm tra kết nối). Cổng máy chủ đổi từ 8080 sang **8000**. Xem `11-Adafruit-IO-va-Docker.md`.

## 7. Kết quả đã chạy (máy chủ local, xem `07`)

Đăng ký → đồng bộ → cộng 3 câu đúng → đồng bộ → mô phỏng **cài lại ứng dụng** (xóa toàn bộ dữ liệu, device id mới) → đăng nhập: sao `[2,0,0,0,0,0]`, điểm 1100, đúng 12/sai 3, sinh vật `crocodile`, huy hiệu `stage_1` được khôi phục. Đổi sang máy chủ không tồn tại → "Mất kết nối … 1 thay đổi chờ gửi" → trả lại máy chủ → "Đã đồng bộ", máy chủ ghi `correct = 14` (không trùng).

**Chưa làm:** chạy trên 2 thiết bị Android thật; máy chủ trên cloud công cộng với HTTPS.
