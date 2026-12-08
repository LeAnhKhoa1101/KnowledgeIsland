# 08 – Kịch bản demo (khoảng 8–10 phút)

Chuẩn bị: máy chủ đang chạy (Docker `03` mục 2, hoặc tiến trình local `02` mục 3). Hai "bản cài": A = Unity Editor hoặc điện thoại 1, B = điện thoại 2 (hoặc cùng máy sau khi gỡ cài đặt/xóa dữ liệu ứng dụng).

## Phần 1 – Chơi màn (bản A)
1. Mở game. Chỉ vào chip "Chưa đăng nhập — tiến độ lưu trên máy này".
2. **Hồ sơ** → nhập máy chủ, tên `demo_lop`, mật khẩu ≥ 6 ký tự → **Tạo hồ sơ**. Chip đổi thành "Đã đồng bộ lúc …".
3. **CHƠI NGAY** → Màn 1. Đọc nhanh hướng dẫn → Bắt đầu.
4. Cố ý trả lời sai 1–2 câu: cầu rung, đếm lỗi, xuất hiện gợi ý (nhắc: sai 5 lần thì cầu gãy).
5. Trả lời đúng: ván cầu lắp vào, bụi gỗ bắn ra.
6. Boss cá sấu: câu khó hơn 2 cấp. Cố ý sai 1 câu: dấu "!" báo trước, cá sấu há miệng, rồi mới mất tim (camera rung nhẹ).
7. Đánh thắng: cá sấu choáng (sao quay) rồi bỏ chạy; bảng kết quả: sao, điểm, "Bảo tàng 3D: đã mở khóa Cá sấu!".

## Phần 2 – Mở sinh vật 3D
8. Về trang chính → **Bảo tàng sinh vật 3D**. "Đã mở 1/5".
9. Cá sấu: kéo để xoay, cuộn/chụm để phóng to, chạm 2 lần đặt lại. Chỉ hoạt ảnh vẫy đuôi, há miệng.
10. Bấm thẻ Nhện (chưa mở): bóng đen, "?", gợi ý phải thắng màn 2.
11. Quay lại Cá sấu: "Điều tiếp ›", trả lời câu đố → huy hiệu.

## Phần 3 – Nhận diện hình vẽ
12. **Vẽ thử cho máy đoán** → vẽ cá sấu thật to → **Gửi** → kết quả + top 3 xác suất.
13. Vẽ nguệch ngoạc → "Máy chưa chắc chắn… vẽ lại" hoặc "không phải con vật trong bảo tàng".
14. Bấm Gửi khi bảng trống / hình rất nhỏ → thông báo tương ứng.
15. (Tùy chọn) Tắt dịch vụ nhận diện → Gửi → thông báo dịch vụ chưa chạy; phần chơi chính vẫn bình thường.
16. Nhắc: hình vẽ không được lưu; mô hình nhận 5 nhóm (khỉ ≈ tinh tinh, chim ≈ kền kền).

## Phần 4 – Đồng bộ cloud
17. (Bản A) Tắt Wi‑Fi, chơi tiếp 1 câu → chip "Mất kết nối — đã lưu trên máy (n thay đổi chờ gửi)". Bật lại → "Đã đồng bộ".
18. (Bản B – cài mới) Mở game: chưa có gì. **Hồ sơ → Đăng nhập** `demo_lop` → màn 2 đã mở, sao/điểm màn 1, cá sấu trong bảo tàng, huy hiệu đều trở lại.
19. Mở `Thành tích` để chỉ số câu đúng/sai được cộng đúng, không trùng.
20. (Nếu dùng Docker) `docker compose logs progress-api` cho thấy các request `/api/sync`, `/api/recognize`.
