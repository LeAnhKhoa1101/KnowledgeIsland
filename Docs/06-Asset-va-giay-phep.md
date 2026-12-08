# 06 – Asset, nguồn, giấy phép và hướng dẫn thay thế

## 1. Danh sách nguồn

| Asset | Nguồn / tác giả | Giấy phép | Dùng ở đâu |
|---|---|---|---|
| Jungle GUI (139 PNG, dùng 51 ảnh) | File `Jungle-GUI-PNG.zip` do bạn tải về | **Chưa xác định** – trong zip không có file giấy phép hay tên tác giả. **Bạn cần kiểm tra lại trang đã tải** (nếu là gói miễn phí kiểu CraftPix/itch.io thì ghi tên tác giả và điều khoản vào đây trước khi nộp/phát hành) | Nút, khung gỗ, giấy, lá tiêu đề, icon, thanh máu, sao, tim, nền menu |
| Ảnh phái sinh từ Jungle GUI | Tự chỉnh bằng `Tools/PrepareJungleUI.ps1` (đổi màu nút, xóa chữ tiếng Anh trên lá, sao/tim xám, thanh đỏ) | Theo giấy phép gốc ở trên | `header_leaf`, `btn_orange/blue/gray`, `bar_red`, `star_gray`, `heart_gray` |
| Font Be Vietnam Pro | Be Vietnam Pro Project | SIL Open Font License 1.1 | Toàn bộ chữ |
| Quick, Draw! dataset | Google Creative Lab | CC BY 4.0 – ghi nguồn: "Quick, Draw! dataset by Google, CC BY 4.0" | Huấn luyện mô hình nhận diện |
| Nhân vật, boss, cảnh 2D | Tự vẽ bằng code (`Shapes.cs`, hình tròn/bo góc/lá/tam giác) | Thuộc dự án | Toàn bộ màn chơi |
| Mô hình 3D 5 sinh vật | Tự dựng bằng code từ khối cơ bản (`CreatureFactory.cs`) | Thuộc dự án | Bảo tàng |
| Âm thanh, nhạc | Tổng hợp bằng code khi chạy | Thuộc dự án | Toàn game |
| Hình cửa hàng (16 PNG: đồng xu, 6 vật phẩm, túi, quầy, áo, rương, đèn lồng, kệ, ánh sáng, lấp lánh, quả cầu) | Tự vẽ bằng code `Tools/GenerateShopArt.ps1` (System.Drawing) | Thuộc dự án | `Resources/ShopArt`, cửa hàng và thanh vật phẩm |
| Bác Cú, 6 trang phục, nhạc và tiếng cửa hàng | Tự dựng/tổng hợp bằng code (`ShopWidgets.cs`, `CharacterSkin.cs`, `ShopAudio.cs`) | Thuộc dự án | Cửa hàng, nhân vật |
| Logo game, màn khởi động, icon app (`logo/logo_game.png`, `logo_khoidong.png`, `app_icon.png`) | Do bạn cung cấp trong thư mục `logo` của dự án | **Bạn tự xác nhận quyền sử dụng** (ảnh có nhân vật, chưa rõ nguồn vẽ) | Logo màn hình chính, màn khởi động, icon Android. Bản dùng trong game do `Tools/PrepareLogos.ps1` tạo (tách nền trắng, thu nhỏ) vào `Resources/Branding` và `Assets/KnowledgeIsland/Branding` |

Không mua asset nào. Không dùng asset AR.

## 2. Phần vẫn là hình tạm (placeholder)

Theo yêu cầu "không báo hoàn thiện hình ảnh nếu nhân vật chính vẫn dùng hình tạm":
- **Nhân vật (nhà thám hiểm, thỏ), 5 boss và cảnh màn chơi vẫn là hình vẽ bằng khối đơn giản** (vector dựng từ code), không phải sprite họa sĩ. Phong cách thống nhất, có hoạt ảnh đầy đủ, nhưng đây là **hình tạm** cần thay nếu muốn chất lượng thương mại.
- **Mô hình 3D** trong bảo tàng là low-poly ghép khối – dùng được, nhẹ, nhưng đơn giản.
- Âm thanh tổng hợp bằng code – nên thay bằng hiệu ứng thu âm.
- Giao diện (nút, bảng, icon) đã dùng asset thật từ Jungle GUI.

Danh sách nên thay: sprite sheet nhà thám hiểm (chờ/đi/vui/đau), 5 boss (chờ, di chuyển, chuẩn bị, tấn công, trúng đòn, thắng, bại), nền nhiều lớp cho 6 màn, model 3D (FBX/GLB ≤ 5.000 tam giác, có rig) cho 5 sinh vật.

## 3. Thay asset mà không viết lại logic

### Thay ảnh giao diện
Đặt PNG cùng tên vào `Assets/KnowledgeIsland/Resources/JungleUI/` (ví dụ `btn_green.png`, `panel_wood.png`). `JungleUIImporter` tự đặt kiểu Sprite và viền 9-slice. Đổi viền trong `Editor/JungleUIImporter.cs` nếu ảnh mới có kích thước khác.

### Thay model 3D trong bảo tàng
1. Import model (FBX/GLB qua package glTFast nếu cần) vào `Assets/`, tạo prefab, quay mặt con vật theo trục **+X**.
2. Mở `Assets/Scenes/Museum.unity`, chọn `Museum Screen`, kéo prefab vào `Model Overrides` theo thứ tự: 0 cá sấu, 1 nhện, 2 tinh tinh, 3 kiến chúa, 4 kền kền.
3. Game tự co giãn model (cạnh lớn nhất 1,55 m), đặt lên bục, dùng màu đen làm bóng khi còn khóa. Nếu prefab có `Animator` thì animation của nó tự chạy.

### Thay nhân vật/boss 2D
Mỗi nhân vật là một `RectTransform` gốc (`explorer`, `bossRoot`, `bossBody`) với các phần con. Có thể thay phần con bằng một `Image` dùng sprite của bạn (giữ nguyên tên gốc) – các hoạt ảnh (di chuyển, báo trước, tấn công, trúng đòn, rung) tác động lên gốc nên vẫn chạy. Code dựng hình ở `BuildExplorer` (`.Stages.cs`) và `BuildCrocodile/Spider/...` (`.Boss.cs`).

### Thay âm thanh
Các clip được tạo trong `SetupAudio()` (`ForestBridgeScreen.cs`). Thay bằng `Resources.Load<AudioClip>("Audio/ten")` cho từng biến clip.
