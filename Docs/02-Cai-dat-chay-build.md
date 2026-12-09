# 02 – Cài đặt, cấu hình, chạy và build Android

## 1. Yêu cầu

| Thành phần | Phiên bản | Ghi chú |
|---|---|---|
| Unity Editor | 6000.6.12f1 + Android Build Support | Mở project `C:\KnowledgeIsland` |
| .NET 8 SDK | Đi kèm Unity: `C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Data\DotNetSdk\dotnet.exe` | Dùng cho máy chủ và huấn luyện |
| Docker Desktop (tùy chọn) | Bản mới nhất, cần WSL 2 | Chỉ khi muốn chạy bằng container (xem `03`) |

Dưới đây `dotnet` là đường dẫn đầy đủ ở trên (hoặc `dotnet` nếu máy đã cài .NET 8).

## 2. Chạy game trong Editor

1. Mở project bằng Unity 6000.6.12f1.
2. Mở `Assets/Scenes/ForestBridge.unity`, bấm **Play**.
3. Menu chính → **CHƠI NGAY** để chọn màn, **Bảo tàng sinh vật 3D**, **Hồ sơ** để đăng nhập/đồng bộ.

Lần đầu (hoặc khi thiếu scene bảo tàng): menu **Knowledge Island → Create Museum Scene**. Lệnh này tạo `Assets/Scenes/Museum.unity`, hai vật liệu trong `Resources/Museum/`, thêm cả 2 scene vào Build Settings và bật cho phép HTTP (`Insecure HTTP = Always allowed`) để kết nối máy chủ trong mạng LAN.

## 3. Chạy máy chủ không cần Docker (cách đã kiểm thử)

Mở 2 cửa sổ PowerShell.

```powershell
# Cửa sổ 1 – dịch vụ nhận diện, cổng 8081
cd C:\KnowledgeIsland\Server\Recognizer
dotnet build -c Release          # tự chép ML\model vào bin\...\model
$env:ASPNETCORE_URLS = "http://0.0.0.0:8081"
dotnet bin\Release\net8.0\Recognizer.dll
```

```powershell
# Cửa sổ 2 – API tiến độ, cổng 8000
cd C:\KnowledgeIsland\Server\ProgressApi
dotnet build -c Release
$env:KI_TOKEN_SECRET  = "<chuỗi ngẫu nhiên ≥ 32 ký tự, KHÔNG đưa vào git>"
$env:KI_DATA_DIR      = "C:\KnowledgeIsland\Server\localdata\progress"
$env:KI_RECOGNIZER_URL = "http://localhost:8081"
$env:ASPNETCORE_URLS  = "http://0.0.0.0:8000"
dotnet bin\Release\net8.0\ProgressApi.dll
```

Tạo chuỗi bí mật: `-join ((48..57)+(65..90)+(97..122) | Get-Random -Count 48 | % {[char]$_})`.

Kiểm tra: mở `http://localhost:8000/health` và `http://localhost:8081/health`, hoặc chạy
`powershell -ExecutionPolicy Bypass -File C:\KnowledgeIsland\Tests\Check-ProgressApi.ps1`.

## 4. Kết nối game với máy chủ

- Trong Editor: địa chỉ mặc định `http://localhost:8000`.
- Trên điện thoại Android: điện thoại và máy tính phải **cùng mạng Wi‑Fi**. Trong game mở **Hồ sơ → Máy chủ**, nhập `http://<IP-LAN-của-máy-tính>:8000` (xem IP bằng `ipconfig`, mục IPv4). Mặc định của bản build là `http://192.168.1.9:8000` – sửa trong `CloudSync.cs` (`DefaultServer`) nếu muốn.
- Mở cổng 8000 trên Windows Firewall (chạy PowerShell quyền Admin):
  `New-NetFirewallRule -DisplayName "KnowledgeIsland 8000" -Direction Inbound -Protocol TCP -LocalPort 8000 -Action Allow -Profile Private`
- HTTP thường chỉ dùng cho mạng nội bộ khi demo. Khi triển khai thật phải dùng HTTPS (xem `03`, mục 5).

## 5. Build Android

Cách 1 – Editor: **File → Build Profiles → Android → Build**, chọn thư mục `Builds/Android`.

Cách 2 – dòng lệnh (Editor phải đóng):
```powershell
unity build C:\KnowledgeIsland --profile "Assets/Settings/Build Profiles/Android.asset" -o Builds/Android/KnowledgeIsland-v2.apk
```

APK được ký bằng debug key, chỉ để thử nghiệm. Muốn đưa lên Google Play cần tạo keystore riêng (Player Settings → Publishing Settings) và giữ keystore ngoài git.

Cài lên máy: bật "Nguồn không xác định" hoặc dùng `adb install -r Builds\Android\KnowledgeIsland-v2.apk`.

## 6. Huấn luyện lại mô hình (tùy chọn)

Xem `ML/ML.README.md`. Sau khi huấn luyện lại phải **build lại Recognizer** (để chép model mới) hoặc build lại image Docker.
