# Kết quả đánh giá mô hình nhận diện hình vẽ

Sinh tự động bởi `ML/Trainer` lúc 2026-12-04 12:22. Số liệu đo trên tập **kiểm tra (test)**, không dùng để huấn luyện hay chọn ngưỡng.

- Số mẫu: train 121600, validation 13510, test 13510
- Loại bỏ: 39192 hình không được Quick Draw công nhận, 0 hình trùng giữa các tập, 0 hình không dùng được
- Epoch tốt nhất (theo validation): 12/14
- Độ chính xác validation: 94.43 %
- **Độ chính xác test (6 lớp, gồm lớp 'other'): 94.40 %**, cross-entropy 0.164
- Ngưỡng tin cậy (chọn trên validation, độ chính xác ≥ 95% cho dự đoán được chấp nhận): **0.44**
- Trên test với ngưỡng này: chấp nhận 97.9 % hình vẽ con vật, độ chính xác của các dự đoán được chấp nhận 95.02 %. Phần còn lại: game mời vẽ lại.

| Lớp | Precision | Recall | F1 | Số mẫu test |
|---|---|---|---|---|
| crocodile | 0.966 | 0.962 | 0.964 | 2222 |
| spider | 0.942 | 0.954 | 0.948 | 2222 |
| monkey | 0.939 | 0.957 | 0.948 | 2222 |
| ant | 0.951 | 0.944 | 0.948 | 2222 |
| bird | 0.929 | 0.928 | 0.929 | 2222 |
| other | 0.937 | 0.920 | 0.929 | 2400 |

Ma trận nhầm lẫn (hàng = nhãn thật, cột = dự đoán):

| thật \ dự đoán | crocodile | spider | monkey | ant | bird | other |
|---|---|---|---|---|---|---|
| crocodile | 2138 | 9 | 3 | 22 | 40 | 10 |
| spider | 9 | 2120 | 5 | 37 | 12 | 39 |
| monkey | 2 | 5 | 2127 | 10 | 40 | 38 |
| ant | 19 | 45 | 13 | 2097 | 24 | 24 |
| bird | 25 | 17 | 66 | 15 | 2062 | 37 |
| other | 21 | 55 | 51 | 23 | 41 | 2209 |
