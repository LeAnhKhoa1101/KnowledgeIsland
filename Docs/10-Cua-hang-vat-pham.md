# 10 – Cửa hàng vật phẩm "Tiệm đồ nhà thám hiểm"

Tài liệu cho phần nâng cấp theo `Promt bổ sung xây dựng cửa hàng vật phẩm.txt`.
Ở đây ghi rõ ba loại: những gì **đã chạy thử**, những gì **chỉ đọc lại code**, và những gì **chưa kiểm thử**.

## 1. Tóm tắt

- **Vàng (Vàng)** là đơn vị tiền mới, tách khỏi XP và sao.
  - Hiện ở màn hình chính, trên HUD khi chơi và trong cửa hàng.
  - Khi nhận vàng có hiệu ứng đồng xu bay về bộ đếm, ánh sáng và âm thanh.
- **Cửa hàng** có thể mở từ màn hình chính (quầy "Tiệm đồ" bên trái) và từ bản đồ đảo (nút góc trái của bảng chọn màn).
  - Căn phòng gỗ có kệ, bình thuốc, pha lê, đèn lồng, rương vàng và bụi sáng bay.
  - Người bán là **Bác Cú**, một chú cú: đứng thở, chớp mắt, vẫy chào, vui khi bán được hàng, buồn khi em thiếu vàng.
  - Có nhạc nền riêng.
- **3 tab:**
  - **Vật phẩm hỗ trợ:** thẻ hàng, bảng chi tiết, chọn số lượng bằng nút − và + (mỗi lần bấm đổi 1, từ 1 đến 5), hộp xác nhận.
  - **Trang phục:** xem trước nhân vật với 7 tư thế, mua, trang bị.
  - **Túi đồ:** vật phẩm và trang phục đang có.
- **Giới thiệu cửa hàng:** sau lần đầu thắng một màn, Bác Cú hiện thông báo "Tiệm đồ đã mở cửa!" cho biết số vàng đang có, các món hỗ trợ, nút **Đến Tiệm đồ** / **Để sau**. Chỉ hiện 1 lần (cờ `ShopIntro` trong save; người chơi bản cũ thấy ở lần thắng kế tiếp).
- **Thanh vật phẩm nhanh** xuất hiện khi chơi, gồm các thao tác Dùng, mờ khi không dùng được, nhãn "Đang bật" và chú thích (tooltip).
  - Thanh luôn nằm phía đối diện nhân vật để không che nhân vật.
  - Ở màn thuyền, thanh là một hàng dưới bảng trạng thái.
- **Trang phục thay đổi nhân vật thật** trong cả 6 màn (kể cả người chèo thuyền ở màn 6). Trang phục chỉ đổi ngoại hình, không tăng sức mạnh.
- **Không có tiền thật, quảng cáo hay quay thưởng ngẫu nhiên.**

## 2. Kinh tế (chỉnh trong Inspector, không cần sửa code)

File cấu hình: `Assets/KnowledgeIsland/Resources/Shop/Economy.asset` (lớp `EconomyConfig`).

| Sự kiện | Vàng | Ghi chú |
|---|---|---|
| Mỗi câu đúng | 10 | Chỉ khi thực sự trả lời đúng |
| Mỗi chuỗi 3 câu đúng liên tiếp | +20 | Trả lời sai thì chuỗi về 0 |
| Hoàn thành màn 1/2/3 sao | 30 / 50 / 80 | Mỗi lượt thắng nhận 1 lần (qua `RecordWin`) |
| Lần đầu hoàn thành mỗi màn | +100 | Mã thưởng `first:stage_N`, chỉ nhận 1 lần, máy chủ cũng kiểm tra |
| Lần đầu thắng Boss cuối (kền kền, màn 5) | +300 | Mã `first:final_boss`; đồng thời mở khóa Chiến binh rồng |
| Lần đầu "khám phá" mỗi sinh vật | 30 | Xem mục 7 (thay cho AR) |

Bảo vệ:
- Vàng không bao giờ âm.
- Thoát giữa màn chỉ giữ vàng của các câu đã trả lời đúng, không có thưởng hoàn thành.
- Chơi lại không nhận lại thưởng lần đầu.
- Bấm mua liên tục bị chặn bởi khoảng nghỉ 0,5 giây.

Giá vật phẩm và trang phục: sửa trong `Resources/Shop/Items/*.asset` và `Resources/Shop/Skins/*.asset`.
Nếu đổi giá, phải sửa đúng giá đó trong `Server/ProgressApi/Economy.cs`, vì máy chủ từ chối giao dịch sai giá.

Save cũ: lần chạy đầu sau khi nâng cấp, các màn đã qua và các huy hiệu Họa sĩ được quy đổi thành thưởng lần đầu, chỉ một lần (`RewardManager.MigrateLegacySave`).

## 3. Vật phẩm

| Món | Giá | Dùng khi | Luật |
|---|---|---|---|
| Khiên bảo vệ | 80 | Bất kỳ lúc nào trong màn | Bật trước, **chỉ trừ khi chặn được**: một lần sai ở phần học (không mất lượt), một đòn phản công của boss (không mất tim), một cú va chạm ở màn thuyền. Chỉ bật 1 khiên một lúc |
| Sách thông thái | 60 | Khi đang có câu hỏi | Hiện gợi ý chiến lược (ví dụ `18 + 9` → "Hãy cộng 18 với 10, sau đó trừ đi 1."), **không bao giờ lộ đáp án**; 1 lần mỗi câu |
| Bùa may mắn | 100 | Trước khi kết thúc màn | Nhân đôi **chỉ** vàng hoàn thành màn (không nhân thưởng lần đầu hay vàng mỗi câu); không cộng dồn; chỉ trừ khi thắng |
| Bình hồi phục | 120 | Khi đã mất ít nhất 1 lượt | Học: bớt 1 lần sai. Boss: +1 tim. Thuyền: +1 mạng. Không vượt mức tối đa; tối đa 2 bình mỗi màn |
| Tinh thể sức mạnh | 150 | Chỉ trong trận boss | Câu đúng kế tiếp gây gấp đôi sát thương (có hiệu ứng tích năng lượng và va chạm); chỉ trừ khi câu đúng đó xảy ra |

Số lượng tối đa mỗi món là 99. Mỗi lần mua được 1 đến 5 cái: bấm − hoặc + để giảm, tăng 1 đơn vị; − mờ đi ở 1, + mờ đi ở 5 (hoặc khi túi gần đầy).

**Đồng hồ thời gian đã bị loại khỏi tiệm** vì các màn 1, 2, 4, 5 nay đều có đếm giờ (25, 25, 30, 30 giây; màn 3 vẫn 20 giây). Người chơi còn đồng hồ trong túi được **hoàn lại 50 vàng mỗi cái** ở lần mở game đầu tiên sau khi nâng cấp, có thông báo ở màn hình chính. Tiền hoàn không tính vào "tổng vàng đã kiếm". Máy chủ ghi giao dịch `refund`, tự tính số vàng hoàn từ số đồng hồ nó đang lưu (bảng `RetiredPrices` trong `Economy.cs`), và từ chối mua đồng hồ mới.

## 4. Trang phục

| Trang phục | Giá | Điều kiện |
|---|---|---|
| Nhà thám hiểm | Miễn phí | Mặc định |
| Hộ vệ rừng xanh | 450 | |
| Hiệp sĩ ánh sáng | 500 | |
| Thuyền trưởng | 600 | |
| Pháp sư tri thức | 750 | |
| Chiến binh rồng | 1.500 | Phải thắng Boss cuối trước |

- Mỗi trang phục có bảng màu riêng, mũ hoặc mũ trùm riêng, có thể có áo choàng, hào quang hoặc lấp lánh.
- Tab Trang phục cho xem trước các hoạt ảnh Đứng, Đi, Chạy, Nhảy, Đánh, Thắng, Thua.
- Trong màn chơi: Đi ở màn 2, Đánh khi trả lời đúng ở màn boss, màn 4 và màn 5, Thắng khi qua màn, Thua khi thất bại.
- Trạng thái trên thẻ: Đã sở hữu, Đang sử dụng, giá, hoặc Khóa kèm điều kiện mở.
- Không thể mua lại trang phục đã có; điều này được kiểm tra cả trên máy và trên máy chủ.

## 5. Lưu trữ và đồng bộ

- **Trên máy (PlayerPrefs, lưu ngay sau mỗi thay đổi):**
  - Vàng và tổng vàng đã kiếm.
  - Túi đồ, trang phục đã có, trang phục đang mặc.
  - Các mã thưởng đã nhận.
  - Dấu đã quy đổi save cũ.
- **Máy chủ (ProgressApi, mở rộng tương thích ngược):**
  - Mỗi thay đổi vàng hay đồ là một "giao dịch" có mã riêng: `gold` (kiếm vàng), `buy` (mua vật phẩm hoặc `skin:<id>`), `use` (dùng vật phẩm).
  - Máy chủ áp dụng mỗi mã đúng một lần (bảng `applied_ops`), nên gửi lại khi mất mạng không bị trừ hay cộng hai lần.
  - Máy chủ kiểm tra giá theo bảng giá của mình, số dư, giới hạn số lượng, trang phục đã có và điều kiện Boss cuối.
  - Giao dịch không hợp lệ bị **từ chối**: máy chủ trả về `rejected`, game tải lại số vàng và túi đồ đúng, rồi báo trên màn hình chính. Dữ liệu không bị ghi đè âm thầm.
  - Trạng thái trên máy = trạng thái máy chủ + các giao dịch chưa gửi.
  - Chơi offline vẫn mua và dùng đồ bình thường; khi có mạng, các giao dịch được gửi lên.
  - Game chỉ gửi giao dịch kinh tế khi máy chủ báo `economy >= 1`. Với máy chủ cũ, giao dịch được giữ lại trên máy, không mất.
  - Trang phục đang mặc chỉ được gửi khi người chơi đổi nó trên máy đó. App cũ không gửi trường này, và máy chủ giữ nguyên lựa chọn đã lưu.
- **Docker:** không cần đổi `docker-compose.yml` hay Dockerfile.
  - Chỉ cần build lại image `progress-api`: `docker compose up -d --build progress-api`.
  - Dữ liệu cũ trong volume vẫn đọc được, vì các trường mới có giá trị mặc định.

## 6. Kiến trúc (file mới)

| File | Vai trò |
|---|---|
| `Shop/ItemData.cs`, `Shop/SkinData.cs`, `Shop/EconomyConfig.cs`, `Shop/ItemDatabase.cs` | Dữ liệu ScriptableObject (giá, mô tả, màu, luật). Nếu chưa có asset thì dùng giá trị mặc định trong code |
| `Shop/ShopRules.cs` | Luật thuần C# (thưởng, giá, giới hạn, gợi ý sách không lộ đáp án), có test |
| `Shop/CurrencyManager.cs`, `RewardManager.cs`, `InventoryManager.cs`, `ShopManager.cs`, `SkinManager.cs` | Các lớp quản lý |
| `Shop/SaveData.Economy.cs` | Vai trò SaveManager (mở rộng `SaveData`) |
| `CloudSync.cs`, `CloudModels.cs` (sửa) | Vai trò CloudSyncManager |
| `Shop/ShopUI.cs`, `InventoryUI.cs`, `QuickInventoryUI.cs`, `ShopWidgets.cs`, `CoinFx.cs`, `ShopAudio.cs`, `ShopArt.cs` | Giao diện, hiệu ứng (đồng xu dùng pool), âm thanh tổng hợp, hình |
| `Shop/CharacterSkin.cs` | Nhân vật dùng chung cho cửa hàng và màn chơi; animator tư thế; chớp mắt |
| `ForestBridgeScreen.Items.cs` | Vai trò ItemEffectController: hiệu ứng từng món trong 6 màn, HUD vàng, sách gợi ý |
| `Editor/ShopSetup.cs` | Menu **Knowledge Island ▸ Create Shop Data**: tạo các asset trong `Resources/Shop` (không ghi đè giá đã chỉnh) |
| `Editor/ShopArtImporter.cs`, `Tools/GenerateShopArt.ps1`, `Resources/ShopArt/*.png` | 16 hình vẽ gốc do dự án tự tạo (không emoji, không asset mua) |
| `Server/ProgressApi/Economy.cs` (+ sửa `ProgressModel.cs`, `Store.cs`) | Kinh tế phía máy chủ |
| `Tests/Check-ShopRules.ps1`, `Tests/Check-EconomyApi.ps1` | Test |

## 7. Khác biệt so với đề bài (đã quyết định)

- **AR:** dự án không có AR. "Khám phá sinh vật lần đầu" được hiểu là lần đầu máy nhận diện đúng hình em vẽ con vật đó trong Bảo tàng (30 vàng mỗi con, một lần).
- **Nhập chữ viết tay, hai ô đáp án, lỗi AI:** game dùng câu hỏi trắc nghiệm, nên các luật khiên liên quan tới những thứ này không áp dụng.
- **FastAPI:** máy chủ của dự án là ASP.NET (C#), nên phần kinh tế được thêm vào ASP.NET.
- **Boss cuối** là Chim kền kền mẹ (màn 5). Màn 6 (chèo thuyền) không có boss.
- **Đồng hồ** đã bị loại khỏi tiệm (xem mục 3); code hiệu ứng cũ vẫn còn nhưng không có món nào để mua.
- **Thanh vật phẩm nhanh:** chạm lần đầu hiện chú thích có nút Dùng, chạm lại thì dùng. Cách này tránh trẻ lỡ tay làm phí đồ.

## 8. Cách tích hợp vào bản khác của dự án

1. Chép các file trong gói ZIP vào đúng đường dẫn (giữ file `.meta`).
2. Mở Unity, đợi biên dịch xong. Chạy menu **Knowledge Island ▸ Create Shop Data** nếu thư mục `Resources/Shop` chưa có.
3. Máy chủ: `cd Server/ProgressApi; dotnet build -c Release` rồi chạy như `02`. Hoặc dùng Docker: `docker compose up -d --build progress-api`.
4. Chạy `Tests/Check-ShopRules.ps1`. Khi máy chủ đang chạy, chạy thêm `Tests/Check-EconomyApi.ps1`.

## 8b. Logo, đếm giờ, nút −/+ (bản cập nhật 08/12/2026)

- **Logo:** màn hình chính dùng `logo/logo_game.png` thay tiêu đề chữ (nếu thiếu ảnh thì tự quay lại tiêu đề chữ). Khi mở game có màn khởi động `logo_khoidong.png` khoảng 2 giây, thanh tiến trình thật che lên thanh "75%" vẽ sẵn trong ảnh. Icon app Android lấy từ `app_icon.png` (icon adaptive: phần tranh bên trong khung vàng). Đổi logo: thay file trong `logo/`, chạy `Tools/PrepareLogos.ps1`, rồi menu **Knowledge Island ▸ Apply App Icon**.
- **Đếm giờ:** màn 1, 2, 4, 5 có đồng hồ đếm ngược 25, 25, 30, 30 giây mỗi câu; hết giờ = một lần sai, có dòng "Hết giờ!" riêng từng màn và dòng luật trong bảng hướng dẫn. Cảnh cũ đã lưu giá trị 0 giây được tự nâng lên (`tuningVersion` trong `ForestBridgeScreen`).
- **Đồng hồ thời gian:** đã bỏ khỏi tiệm, có hoàn tiền (mục 3).
- **Số lượng mua:** nút − và +, mỗi lần bấm đổi 1 đơn vị, từ 1 đến 5.

## 9. Đã kiểm thử / chưa kiểm thử

Kết quả chi tiết nằm trong `Tests/last-run.txt`. Ảnh chụp nằm ở `AgentScripts/shop_*.png` và `AgentScripts/g_*.png`.

- **Đã chạy thật trong Unity Editor (Play Mode, điều khiển bằng script):**
  - Toàn bộ luồng mua: đủ vàng, thiếu vàng, mua nhiều, bấm đúp, số lượng sai, mua lại trang phục.
  - Dùng cả 6 vật phẩm, các trường hợp dùng hợp lệ và không hợp lệ.
  - Đồng hồ lúc chỉ còn 1,5 giây (bản trước; món này nay đã bỏ).
  - Thưởng vàng và thưởng lần đầu (thắng màn 1 hai lần).
  - Thưởng Boss cuối +300 và mở khóa Chiến binh rồng.
  - Trang phục hiện trong màn học, trận boss và màn thuyền.
  - Lưu rồi tải lại.
  - Đồng bộ với máy chủ thật trên máy: mua → đồng bộ → "cài lại" → đăng nhập → khôi phục.
  - Mua khi offline rồi gửi đúng một lần.
  - Chạy lại các màn 2, 4, 5, 6 và Bảo tàng: không lỗi console.
  - Bản cập nhật: đếm giờ chạy ở màn 1–5, hết giờ trừ 1 lượt (màn 1); nút −/+ (1 → 5, nút mờ đúng lúc), mua 3 khiên qua giao diện; tiệm còn 5 món; hoàn 50 vàng/đồng hồ một lần; logo màn hình chính và màn khởi động (ảnh `AgentScripts/g_home_logo.png`, `g_loading3.png`, `g_qty.png`, `g_timer4.png`).
- **Build Android:** `Builds/Android/KnowledgeIsland-v3-shop.apk` build thành công (0 lỗi, 0 cảnh báo) từ Unity Editor; **chưa cài lên máy thật**.
- **Test tự động:**
  - `Check-ShopRules` 4034 phép kiểm.
  - `Check-EconomyApi` 24/24 (có trường hợp sai giá, gửi lại, mua lại trang phục, khóa Chiến binh rồng, mua đồng hồ bị từ chối, hoàn tiền).
  - `Check-ProgressApi` cũ 18/18 vẫn qua.
- **Chỉ đọc lại code, chưa chạy:**
  - Thưởng 30 vàng khi nhận diện hình vẽ (cần máy chủ Recognizer).
  - Thông báo "giao dịch bị hủy" trên màn hình chính khi hai máy cùng tiêu một số vàng.
- **Chưa kiểm thử:**
  - Trên điện thoại Android thật: cảm ứng, hiệu năng, âm thanh.
  - Container Docker (máy chưa có Docker).
  - Chế độ giảm chuyển động khi bật cùng cửa hàng.
