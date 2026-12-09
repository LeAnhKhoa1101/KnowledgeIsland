=====================================================================
  ĐẢO TRI THỨC – KNOWLEDGE ISLAND
  Game học toán cho trẻ 6–13 tuổi (Android, màn hình ngang)
=====================================================================

Mô tả ngắn
----------
Người chơi là một nhà thám hiểm nhỏ đi qua 6 màn trên hòn đảo. Mỗi màn là
một thử thách trả lời phép tính, kết thúc bằng một trận đấu boss. Trả lời
đúng để sửa cầu, phát quang bụi rậm, đu dây, đẩy lùi bầy kiến, đuổi chim và
chèo thuyền vượt sông. Thắng boss mở khóa sinh vật trong Bảo tàng 3D, nơi bé
có thể xoay xem mô hình, trả lời câu đố và vẽ lại con vật để máy nhận diện.
Vàng kiếm được dùng để mua vật phẩm hỗ trợ và trang phục trong cửa hàng
(KHÔNG dùng tiền thật, không quảng cáo, không vật phẩm ngẫu nhiên).

Tài liệu chi tiết: README.md và thư mục Docs/ (01 → 10).


1. CÔNG NGHỆ SỬ DỤNG
=====================================================================

Game (client)
  - Unity 6000.6.12f1 (Unity 6), C#, Built-in Render Pipeline
  - Giao diện uGUI dựng hoàn toàn bằng code khi chạy (UiKit.cs, UiMotion.cs)
    trên bộ ảnh Jungle GUI; font Be Vietnam Pro (hỗ trợ tiếng Việt)
  - Đồ họa 2D: nhân vật, boss, cảnh vật vẽ bằng hình học sinh ra từ code
    (Shapes.cs); hình cửa hàng tạo bằng script System.Drawing
  - Bảo tàng 3D: mô hình sinh vật dựng từ khối cơ bản (CreatureFactory.cs),
    hoạt ảnh, camera quỹ đạo xoay/phóng to bằng cảm ứng
  - Âm thanh và nhạc nền tổng hợp bằng code khi chạy (không dùng file âm thanh)
  - Lưu trữ cục bộ: PlayerPrefs (khóa KnowledgeIsland.V2.*) + hàng đợi thao tác
  - Kết nối mạng: UnityWebRequest (HTTP/JSON) tới máy chủ riêng
  - Build Android: IL2CPP, APK ký debug; icon adaptive từ logo dự án

Máy chủ (backend)
  - ASP.NET Core Minimal API trên .NET 8 (Server/ProgressApi)
  - SQLite lưu tài khoản, tiến độ, sổ giao dịch vàng/vật phẩm
  - Xác thực bằng token ký HMAC-SHA256 (khóa KI_TOKEN_SECRET chỉ nằm trên máy
    chủ, đọc từ biến môi trường / file .env – không có trong mã nguồn)
  - Mật khẩu băm có muối; không thu email hay thông tin cá nhân
  - Dịch vụ nhận diện hình vẽ (Server/Recognizer, .NET 8)
  - Docker + docker-compose (Server/docker-compose.yml) để chạy cả hai dịch vụ
  - Adafruit IO Cloud (gói miễn phí): máy chủ gửi số liệu tóm tắt qua HTTPS REST API lên 10 feeds
    trong group knowledge-island và Dashboard "KnowledgeIsland – Game Monitoring"; hàng đợi gộp dữ liệu,
    giới hạn 25 điểm/phút, timeout, thử lại có backoff. Khóa Adafruit IO chỉ nằm trong Server/.env.
  - Swagger UI (Swashbuckle) tại http://localhost:8000/docs

Học máy (nhận diện hình vẽ)
  - Mạng nơ-ron tích chập (CNN) tự viết bằng C# thuần (Server/Shared/SimpleCnn.cs),
    huấn luyện bằng ML/Trainer, không phụ thuộc thư viện ML bên ngoài
  - Dữ liệu: Quick, Draw! dataset (Google, CC BY 4.0)
  - 6 lớp: cá sấu, nhện, kiến, khỉ (đại diện tinh tinh), chim (đại diện kền kền),
    "khác"; độ chính xác trên tập test 94,40 %; ngưỡng tin cậy 0,44
  - Model đã huấn luyện: ML/model/sketch_cnn.bin

Kiểm thử và công cụ
  - Kiểm thử tự động bằng PowerShell (Tests/): luật tiến độ, ngân hàng câu
    hỏi, luật boss/thuyền, luật cửa hàng, API tiến độ, API kinh tế
  - Script chuẩn bị ảnh (Tools/): PrepareJungleUI.ps1, GenerateShopArt.ps1,
    PrepareLogos.ps1 (tách nền logo, tạo ảnh màn khởi động, icon app)
  - Menu trong Unity Editor: Knowledge Island ▸ Create Shop Data,
    Knowledge Island ▸ Apply App Icon


2. CHỨC NĂNG
=====================================================================

2.1 Màn hình khởi động và trang chính
  - Màn khởi động có logo game và thanh "Đang khởi động…" chạy 0 → 100 %
  - Trang chính: logo, nút CHƠI NGAY, Bảo tàng sinh vật 3D, Tiệm đồ, số vàng,
    cấp/XP/sao, Cài đặt, Âm thanh, Cách chơi, Thành tích, Hồ sơ (đăng nhập)

2.2 Sáu màn chơi (mỗi màn: hướng dẫn → thử thách → boss → kết quả)
  1. Cây cầu trong rừng       – lắp ván cầu, 25 giây/câu   – Boss Cá sấu
  2. Phá bụi rậm mở đường     – phát quang bụi, 25 giây/câu – Boss Nhện
  3. Đu dây giữa các cây      – đu dây, 20 giây/câu         – Boss Tinh tinh
  4. Cuộc tấn công bầy kiến   – đẩy lùi kiến, 30 giây/câu   – Boss Kiến chúa
  5. Bầy chim hung ác         – đuổi chim, 30 giây/câu      – Boss Kền kền mẹ
  6. Chèo thuyền vượt sông    – né vật cản 3 làn, nhặt phao có đáp án đúng
  - Hết giờ hoặc trả lời sai tính là một lần sai; từ lần sai thứ 2 trong một
    câu, game hiện gợi ý cách tính (không lộ đáp án)
  - Mỗi boss có cơ chế riêng: cá sấu há miệng báo hết giờ, mạng nhện che đáp
    án, tinh tinh đổi chỗ đáp án, đàn kiến là đồng hồ, kền kền bay cao
  - Điểm lưu boss: đã qua phần thử thách thì lần sau có nút "Đấu boss ngay"
  - Tạm dừng ở mọi lúc; mở hướng dẫn giữa chừng cũng dừng thời gian

2.3 Câu hỏi toán theo 10 cấp độ (6–13 tuổi)
  Cộng/trừ phạm vi 10, 20, 100, 1000; tìm số còn thiếu; bảng nhân chia;
  biểu thức có ngoặc; phân số, phần trăm, tìm x. Boss luôn khó hơn màn 2 cấp.
  Câu hỏi sinh ngẫu nhiên, không lặp liền nhau, luôn có đúng một đáp án đúng.

2.4 Tiến độ và phần thưởng
  - Sao (1–3) theo tỷ lệ đúng ngay lần đầu; XP, cấp độ; mở khóa màn tuần tự
  - Thành tích (huy hiệu), hồ sơ người chơi

2.5 Cửa hàng vật phẩm "Tiệm đồ nhà thám hiểm" (Bác Cú)
  - Tiền tệ: vàng (chỉ kiếm trong game: câu đúng, hoàn thành màn, thưởng lần
    đầu, thắng boss cuối, nhận diện đúng sinh vật trong bảo tàng)
  - 5 vật phẩm hỗ trợ: Khiên bảo vệ, Sách thông thái (gợi ý), Bùa may mắn
    (x2 vàng hoàn thành màn), Bình hồi phục, Tinh thể sức mạnh (x2 sát thương)
  - Chọn số lượng bằng nút − / + (mỗi lần bấm đổi 1, từ 1 đến 5), hộp xác nhận
  - 6 trang phục cho nhân vật (Chiến binh rồng mở khi thắng boss cuối)
  - Túi đồ, thanh vật phẩm nhanh trong màn chơi, thông báo giới thiệu cửa
    hàng sau khi hoàn thành màn đầu tiên
  - Vật phẩm cũ "Đồng hồ thời gian" đã ngừng bán và được hoàn vàng tự động

2.6 Bảo tàng sinh vật 3D
  - 5 sinh vật mở khóa khi thắng boss tương ứng; xoay, phóng to, xem hoạt ảnh
  - Thông tin khoa học và câu đố về từng con vật
  - Bảng vẽ: bé vẽ con vật, máy chủ nhận diện bằng CNN và phản hồi

2.7 Tài khoản và đồng bộ cloud
  - Cài đặt ▸ "Lưu trữ và đồng bộ dữ liệu": trạng thái máy chủ, Adafruit IO, đồng bộ, lần đồng bộ cuối;
    bật/tắt tự động đồng bộ; Đồng bộ ngay; Khôi phục tiến trình (so sánh hai bản lưu); Kiểm tra kết nối
  - Số liệu XP, cấp, vàng, màn, sao, câu đúng/sai, tỷ lệ AI đoán trúng hiển thị trên Adafruit IO Dashboard
  - Đăng ký/đăng nhập (tên đăng nhập + mật khẩu, không cần email)
  - Đồng bộ tiến độ, vàng, vật phẩm, trang phục giữa các máy
  - Chơi offline được: thay đổi được lưu và gửi lại khi có mạng (thử lại với
    thời gian chờ tăng dần), không gửi trùng giao dịch
  - Máy chủ tự kiểm tra giá, số dư, giới hạn số lượng (chống gian lận)

2.8 Cài đặt và trợ năng
  - Bật/tắt nhạc, âm thanh, chỉnh âm lượng; chế độ giảm chuyển động (tắt rung, hạt, nhấp nháy)


3. CẤU TRÚC THƯ MỤC
=====================================================================
  Assets/KnowledgeIsland/   Mã nguồn game (C#), Resources (ảnh, dữ liệu cửa hàng)
    Shop/                   Cửa hàng, vàng, túi đồ, trang phục
    Museum/                 Bảo tàng 3D và bảng vẽ
    Editor/                 Công cụ trong Unity Editor (nhập ảnh, tạo dữ liệu)
  Assets/Scenes/            ForestBridge.unity (game chính), Museum.unity
  Server/                   ProgressApi, Recognizer, Shared, docker-compose
  ML/                       Mã huấn luyện CNN, model, kết quả
  Tests/                    Kiểm thử tự động (PowerShell) + kết quả lần chạy cuối
  Tools/                    Script chuẩn bị ảnh, logo
  logo/                     Logo gốc, ảnh khởi động, icon app
  Docs/                     Tài liệu chi tiết (tiếng Việt)


4. CÁCH CHẠY
=====================================================================
Game trong Unity
  1. Mở thư mục dự án bằng Unity 6000.6.12f1, đợi biên dịch xong.
  2. Mở Assets/Scenes/ForestBridge.unity và bấm Play.

Máy chủ (cần cho đồng bộ và nhận diện)
  Docker:   cd Server ; copy .env.example thành .env, điền KI_TOKEN_SECRET và ADAFRUIT_IO_* ;
            docker compose up -d --build
  Không Docker: powershell -ExecutionPolicy Bypass -File Server\run-local.ps1  (đọc Server/.env)
  Adafruit IO: xem Docs/11-Adafruit-IO-va-Docker.md (tạo Key, lệnh adafruit-setup tạo feeds + dashboard)
  Trong game: Hồ sơ ▸ nhập địa chỉ máy chủ (ví dụ http://<IP-máy-tính>:8000).

Build Android
  File ▸ Build Profiles ▸ Android ▸ Build. File APK không được đưa lên git
  (thư mục Builds/ bị bỏ qua); xem Docs/02-Cai-dat-chay-build.md.

Kiểm thử
  cd Tests
  powershell -ExecutionPolicy Bypass -File Check-ShopRules.ps1
  (Check-ProgressApi.ps1 và Check-EconomyApi.ps1 cần máy chủ đang chạy)


5. NGUỒN TÀI NGUYÊN VÀ GIẤY PHÉP
=====================================================================
  - Jungle GUI: ảnh giao diện do nhóm tải về – cần kiểm tra giấy phép gốc
  - Font Be Vietnam Pro: SIL Open Font License 1.1
  - Quick, Draw! dataset: Google Creative Lab, CC BY 4.0
  - Logo, ảnh khởi động, icon app: do nhóm cung cấp (thư mục logo/)
  - Nhân vật, boss, mô hình 3D, âm thanh: tự dựng bằng code, thuộc dự án
  Chi tiết: Docs/06-Asset-va-giay-phep.md
