# 04 – Nhận diện hình vẽ sinh vật (deep learning)

## 1. Khảo sát dữ liệu (trước khi chốt lớp)

| Bộ dữ liệu | Giấy phép | Có lớp nào khớp 5 sinh vật | Kết luận |
|---|---|---|---|
| **Quick, Draw!** (Google, ~50 triệu hình vẽ tay, 345 lớp, dạng nét) | **CC BY 4.0** – được dùng, cần ghi nguồn | crocodile, spider, ant: **có**. chimpanzee: **không** (chỉ có monkey). vulture: **không** (chỉ có bird) | **Chọn** – giấy phép rõ, cùng dạng với hình trẻ vẽ trên màn hình cảm ứng |
| TU-Berlin sketch (20.000 hình, 250 lớp) | CC BY 4.0 | Có spider, ant, crocodile?, monkey, không có vulture/chimpanzee; mỗi lớp chỉ 80 hình | Quá ít mẫu |
| Sketchy, ImageNet-Sketch | Giấy phép nghiên cứu/không rõ cho sản phẩm | — | Không dùng |

**Không có bộ dữ liệu mở nào có lớp "tinh tinh" hay "kền kền" dạng hình vẽ.** Vì vậy mô hình nhận diện:

| Sinh vật trong bảo tàng | Lớp mô hình | Cách game nói |
|---|---|---|
| Cá sấu | crocodile | "Cá sấu" |
| Nhện | spider | "Nhện" |
| Tinh tinh | **monkey** | "Khỉ (họ hàng của tinh tinh)", đề bài ghi "tinh tinh (mô hình nhận dạng 'khỉ')" |
| Kiến chúa | ant | "Kiến" (mô hình không phân biệt kiến chúa với kiến thợ) |
| Kền kền mẹ | **bird** | "Chim (kền kền là một loài chim)", đề bài ghi rõ |
| (không phải con vật trên) | other | "Chưa nhận ra" |

=> Mô hình **không** nhận diện riêng tinh tinh, kền kền hay kiến chúa; nó nhận diện 5 nhóm gần nhất. Điều này được ghi ngay trên giao diện.

Lớp "other" lấy từ 12 lớp khác (house, tree, car, sun, flower, face, apple, star, cat, fish, cup, umbrella) để hình nguệch ngoạc hoặc vật khác không bị ép vào một con vật.

## 2. Dữ liệu và chia tập

- Chỉ dùng hình Quick Draw đánh dấu `recognized = true`.
- Chia theo **hash FNV‑1a của `key_id` modulo 20**: 0 → test, 1 → validation, còn lại → train. Một hình chỉ có thể nằm ở đúng một tập. Thêm bước so dấu vân tay ảnh 28×28 giữa các tập: **0 hình trùng**.
- Số mẫu: train 121.600 · validation 13.510 · test 13.510 (tối đa 20.000 train/con vật, 1.800 train/lớp nguồn của "other").
- Dữ liệu thô (~330 MB) nằm ở `ML/data/raw/` (không đưa vào git; tải lại bằng `Trainer download`).

## 3. Tiền xử lý (dùng chung một file)

`Server/Shared/DrawingRaster.cs` – được biên dịch vào cả `ML/Trainer` và `Server/Recognizer`:
1. Nét vẽ (toạ độ x,y, trục y hướng xuống, như Quick Draw và như bảng vẽ trong game).
2. Lấy khung bao, căn giữa, cạnh dài = 1 − 2×0,12.
3. Vẽ nét dày 0,06 khử răng cưa trên lưới 112×112, thu về 28×28 bằng trung bình 4×4.
4. Hình rỗng → `empty`; khung bao < 4 % canvas → `too_small`.

Game gửi đúng nét vẽ thô (canvas 256, y hướng xuống), không tự raster, nên không thể lệch tiền xử lý.

## 4. Mô hình và huấn luyện

- CNN: conv3×3(16)–pool–conv3×3(32)–pool–conv3×3(64)–pool–dense128 (dropout)–dense6, ~98.000 tham số, file 392 KB.
- Viết bằng C# (forward/backward/AdamW, cosine learning rate), kiểm tra đạo hàm bằng sai phân (`Trainer gradcheck`).
- Tăng cường dữ liệu khi huấn luyện: xoay, co giãn, dịch, độ dày nét ngẫu nhiên.
- 14 epoch, chọn epoch tốt nhất theo validation (epoch 12).

## 5. Kết quả thực tế (file `ML/results/report.md`, `metrics.json`)

- **Độ chính xác trên tập test: 94,40 %** (6 lớp), cross-entropy 0,164. Validation 94,43 %.
- Ngưỡng tin cậy **0,44**: chọn trên validation sao cho các dự đoán được chấp nhận đạt ≥ 95 % chính xác. Trên test: chấp nhận 97,9 % hình con vật, độ chính xác phần chấp nhận 95,02 %. Dưới ngưỡng → game mời vẽ lại.

| Lớp | Precision | Recall | F1 |
|---|---|---|---|
| crocodile | 0,966 | 0,962 | 0,964 |
| spider | 0,942 | 0,954 | 0,948 |
| monkey | 0,939 | 0,957 | 0,948 |
| ant | 0,951 | 0,944 | 0,948 |
| bird | 0,929 | 0,928 | 0,929 |
| other | 0,937 | 0,920 | 0,929 |

Nhầm lẫn lớn nhất: bird ↔ monkey (66 hình), other → spider/monkey.

Kiểm thử đầu‑cuối (gửi hình test thật dưới dạng JSON nét vẽ qua HTTP):
- Trực tiếp vào dịch vụ nhận diện: **1332/1400 đúng (95,1 %)**, trung vị 2 ms/hình – `ML/results/smoketest-recognizer.txt`.
- Qua API tiến độ (`/api/recognize`, có giới hạn 30 yêu cầu/phút): **26/28 đúng** – `smoketest-api-proxy.txt`. Lần gửi vượt giới hạn bị trả 429 đúng thiết kế – `smoketest-api-ratelimit-429.txt`.
- Từ trong game (Play Mode): vẽ hình nhện → "Máy đoán đúng: Nhện!", huy hiệu `artist_spider` – ảnh `AgentScripts/v2_draw_result.png`.

## 6. Giới hạn cần biết

- Dữ liệu là hình vẽ của người lớn trên toàn thế giới; **chưa đo trên hình vẽ của trẻ 6–13 tuổi**. Độ chính xác thực tế với trẻ có thể thấp hơn.
- Hình test lấy cùng phân phối với train (Quick Draw) nên con số 94 % là lạc quan so với dùng thật.
- Chỉ 5 nhóm như bảng ở mục 1.

## 7. Xử lý tình huống

| Tình huống | Xử lý |
|---|---|
| Bảng trống | Game chặn trước khi gửi; dịch vụ cũng trả `empty` |
| Hình quá nhỏ | Game kiểm tra < 8 % bảng; dịch vụ trả `too_small` |
| Quá nhiều nét/điểm | Game giới hạn 4000 điểm; dịch vụ trả 413 `too_complex` |
| Không chắc chắn | `accepted = false` → "Máy chưa chắc chắn … em vẽ lại rõ hơn nhé" |
| Mất mạng / sai địa chỉ | "Không kết nối được máy chủ…" |
| Hết thời gian chờ | Game 8 giây, API → recognizer 6 giây; thông báo "Hết thời gian chờ" |
| Recognizer tắt | API trả 503 `recognizer_unavailable` (đã thử: `ML/results/recognizer-down-503.txt`) |
| Gửi quá nhiều | 429 "Thử quá nhiều lần, chờ một phút" |

**Quyền riêng tư:** hình vẽ chỉ nằm trong RAM (texture tên "Sketch (memory only)"), bị xóa khi đóng bảng; API và dịch vụ không ghi hình vẽ ra đĩa hay log. Chỉ bộ đếm "số hình được nhận ra" được đồng bộ.
