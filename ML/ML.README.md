# Nhận diện hình vẽ sinh vật (deep learning)

Thư mục này chứa mã tải dữ liệu, tiền xử lý, huấn luyện và đánh giá mô hình CNN dùng cho thử thách vẽ trong bảo tàng.

| Đường dẫn | Nội dung |
|---|---|
| `Trainer/` | Chương trình .NET 8: `download`, `gradcheck`, `train`, `evaluate` |
| `../Server/Shared/DrawingRaster.cs` | **Tiền xử lý duy nhất**, dùng chung cho huấn luyện và dịch vụ nhận diện |
| `../Server/Shared/SimpleCnn.cs` | Mạng CNN (forward, backward, Adam, lưu/tải) |
| `model/sketch_cnn.bin` | Trọng số mô hình đã huấn luyện |
| `model/model.json` | Tên lớp, nhãn tiếng Việt, ngưỡng tin cậy, thông số tiền xử lý |
| `results/report.md`, `results/metrics.json` | Kết quả đánh giá thực tế trên tập test |
| `results/training_log.csv` | Loss/độ chính xác từng epoch |
| `data/raw/` | Dữ liệu tải về (không đưa vào git) |

Chi tiết khảo sát dữ liệu, lựa chọn lớp, cách chia tập và giới hạn: xem `Docs/04-Nhan-dien-hinh-ve.md`.

## Chạy lại

Cần .NET 8 SDK. Unity 6000.6 có kèm sẵn SDK tại
`C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Data\DotNetSdk\dotnet.exe` (gọi là `dotnet` bên dưới).

```powershell
cd C:\KnowledgeIsland\ML\Trainer
dotnet run -c Release -- download     # ~330 MB, chỉ tải phần đầu mỗi file (HTTP Range)
dotnet run -c Release -- gradcheck    # kiểm tra đạo hàm bằng sai phân
dotnet run -c Release -- train 14     # huấn luyện, ghi model/ và results/
```
