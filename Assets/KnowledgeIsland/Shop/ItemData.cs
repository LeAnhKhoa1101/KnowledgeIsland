using UnityEngine;

namespace KnowledgeIsland
{
    public enum ItemKind { Clock, Shield, Book, Charm, Potion, Crystal }

    // One support item of "Tiệm đồ nhà thám hiểm". Edit the assets in Resources/Shop/Items
    // (created by the menu Knowledge Island/Create Shop Data) to rebalance without touching code.
    // If you change a price, change it in Server/ProgressApi/Economy.cs too (the server checks prices).
    [CreateAssetMenu(fileName = "Item", menuName = "Knowledge Island/Shop Item")]
    public sealed class ItemData : ScriptableObject
    {
        [Tooltip("Mã lưu trữ/đồng bộ. Không đổi sau khi phát hành.")]
        public string id = "";
        public ItemKind kind;
        public string displayName = "";
        [TextArea(2, 4)] public string description = "";
        [Tooltip("Cách dùng chi tiết trong bảng thông tin.")]
        [TextArea(2, 6)] public string details = "";
        [Min(0)] public int price = 50;
        [Tooltip("Tên ảnh trong Resources/ShopArt.")]
        public string icon = "";
        public Color glow = new Color(1, .9f, .4f, 1);

        [Header("Hiệu ứng")]
        [Tooltip("Đồng hồ: số giây cộng thêm. Tinh thể: hệ số sát thương.")]
        public int value;
        [Tooltip("Số lần dùng tối đa mỗi câu hỏi (0 = không giới hạn).")]
        [Min(0)] public int maxPerQuestion = 1;
        [Tooltip("Số lần dùng tối đa mỗi màn (0 = không giới hạn).")]
        [Min(0)] public int maxPerRound;
        [Tooltip("Chỉ dùng trong trận boss.")]
        public bool bossOnly;
        [Tooltip("Vật phẩm chờ kích hoạt (khiên, tinh thể, bùa): chỉ bị trừ khi hiệu ứng thực sự xảy ra.")]
        public bool waitsForTrigger;

        [Header("Mở khóa")]
        [Tooltip("Phải thắng màn này (0–5) mới mua được. -1 = mở sẵn.")]
        public int unlockAfterStage = -1;
    }
}
