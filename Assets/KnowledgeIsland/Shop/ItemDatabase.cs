using System.Collections.Generic;
using UnityEngine;

namespace KnowledgeIsland
{
    // Every item, outfit and reward number of the shop. Loaded from Resources/Shop/ItemDatabase.asset
    // (menu Knowledge Island/Create Shop Data writes the assets from the defaults below); if the asset
    // is missing the same defaults are built in memory, so the game always works.
    [CreateAssetMenu(fileName = "ItemDatabase", menuName = "Knowledge Island/Item Database")]
    public sealed class ItemDatabase : ScriptableObject
    {
        public EconomyConfig economy;
        public List<ItemData> items = new List<ItemData>();
        public List<SkinData> skins = new List<SkinData>();

        private static ItemDatabase current;

        public static ItemDatabase Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<ItemDatabase>("Shop/ItemDatabase");
                if (current == null || current.economy == null || current.items.Count == 0 || current.skins.Count == 0)
                    current = CreateDefault();
                return current;
            }
        }

        public static EconomyConfig Economy => Current.economy;

        public ItemData Item(string id) => items.Find(i => i != null && i.id == id);
        public ItemData Item(ItemKind kind) => items.Find(i => i != null && i.kind == kind);
        public SkinData Skin(string id) => skins.Find(s => s != null && s.id == id) ?? skins[0];

        // ------------------------------------------------------------ defaults (= the design document)

        public static ItemDatabase CreateDefault()
        {
            var db = CreateInstance<ItemDatabase>();
            db.name = "ItemDatabase (defaults)";
            db.economy = CreateInstance<EconomyConfig>();
            db.economy.name = "Economy";
            db.items = DefaultItems();
            db.skins = DefaultSkins();
            return db;
        }

        public static List<ItemData> DefaultItems()
        {
            return new List<ItemData>
            {
                Item("shield", ItemKind.Shield, "Khiên bảo vệ", 80, "shield", new Color(.5f, .8f, 1f),
                    "Chặn một lần trả lời sai hoặc hết giờ.",
                    "Bật khiên rồi trả lời: lần sai tiếp theo khiên vỡ thay em, không mất lượt. Trận boss: chặn một đòn phản công. Chèo thuyền: chặn một lần va chạm. Mỗi lúc chỉ bật 1 khiên; khiên chỉ bị trừ khi thực sự vỡ.",
                    perQuestion: 0, waits: true),
                Item("book", ItemKind.Book, "Sách thông thái", 60, "book", new Color(.85f, .6f, 1f),
                    "Gợi ý cách giải câu hỏi hiện tại, không cho đáp án.",
                    "Ví dụ 18 + 9 = ?: \"Hãy cộng 18 với 10, sau đó trừ đi 1.\" Hỗ trợ cộng, trừ, nhân, chia. Mỗi câu hỏi dùng 1 lần.",
                    perQuestion: 1),
                Item("charm", ItemKind.Charm, "Bùa may mắn", 100, "charm", new Color(.6f, 1f, .5f),
                    "Nhân đôi vàng hoàn thành màn của lượt chơi này.",
                    "Không nhân đôi XP, sao hay phần thưởng lần đầu. Không cộng dồn nhiều bùa. Bùa chỉ bị trừ khi em thắng màn và vàng được nhân đôi.",
                    perQuestion: 0, perRound: 1, waits: true),
                Item("potion", ItemKind.Potion, "Bình hồi phục", 120, "potion", new Color(.45f, 1f, .55f),
                    "Khôi phục một lượt sai đã mất.",
                    "Chỉ dùng khi em đã mất lượt (tim, mạng); không vượt quá mức tối đa của màn. Tối đa 2 bình mỗi màn.",
                    perQuestion: 0, perRound: 2),
                Item("crystal", ItemKind.Crystal, "Tinh thể sức mạnh", 150, "crystal", new Color(1f, .55f, 1f),
                    "Câu đúng tiếp theo gây gấp đôi sát thương lên Boss.",
                    "Chỉ dùng trong trận boss. Phải trả lời đúng mới tấn công; trả lời sai thì tinh thể vẫn chờ. Mỗi lúc chỉ bật 1 tinh thể.",
                    value: 2, perQuestion: 0, bossOnly: true, waits: true, unlock: 0),
            };
        }

        private static ItemData Item(string id, ItemKind kind, string title, int price, string icon, Color glow, string description, string details,
            int value = 0, int perQuestion = 1, int perRound = 0, bool bossOnly = false, bool waits = false, int unlock = -1)
        {
            var item = CreateInstance<ItemData>();
            item.name = id;
            item.id = id; item.kind = kind; item.displayName = title; item.price = price; item.icon = icon; item.glow = glow;
            item.description = description; item.details = details; item.value = value;
            item.maxPerQuestion = perQuestion; item.maxPerRound = perRound; item.bossOnly = bossOnly; item.waitsForTrigger = waits;
            item.unlockAfterStage = unlock;
            return item;
        }

        public static List<SkinData> DefaultSkins()
        {
            var explorer = Skin("explorer", "Nhà thám hiểm", "Bộ đồ quen thuộc của nhà thám hiểm nhí: mũ rộng vành, áo vàng, ba lô da.", 0);

            var guard = Skin("forest_guard", "Hộ vệ rừng xanh", "Áo lá rừng, mũ trùm lá và áo choàng xanh rêu — bạn thân của muông thú.", 450);
            guard.shirt = new Color32(70, 160, 72, 255); guard.trousers = new Color32(110, 78, 48, 255); guard.boots = new Color32(84, 58, 36, 255);
            guard.backpack = new Color32(120, 86, 50, 255); guard.headMain = new Color32(60, 140, 62, 255); guard.headTrim = new Color32(150, 210, 90, 255);
            guard.accent = new Color32(170, 230, 110, 255); guard.headgear = SkinHeadgear.LeafHood; guard.cape = true; guard.capeColor = new Color32(40, 104, 52, 255);

            var knight = Skin("light_knight", "Hiệp sĩ ánh sáng", "Giáp bạc sáng lấp lánh, mũ giáp viền vàng và áo choàng xanh trời.", 500);
            knight.shirt = new Color32(214, 222, 236, 255); knight.trousers = new Color32(70, 96, 170, 255); knight.boots = new Color32(130, 140, 160, 255);
            knight.backpack = new Color32(170, 130, 60, 255); knight.headMain = new Color32(200, 210, 226, 255); knight.headTrim = new Color32(255, 210, 80, 255);
            knight.accent = new Color32(255, 214, 90, 255); knight.headgear = SkinHeadgear.KnightHelmet; knight.cape = true; knight.capeColor = new Color32(60, 120, 210, 255);
            knight.aura = new Color(1f, .95f, .6f, .35f);

            var captain = Skin("captain", "Thuyền trưởng", "Áo khoác hải quân, mũ thuyền trưởng và cúc vàng — sẵn sàng vượt sông!", 600);
            captain.shirt = new Color32(40, 64, 124, 255); captain.trousers = new Color32(236, 236, 228, 255); captain.boots = new Color32(40, 36, 40, 255);
            captain.backpack = new Color32(150, 100, 60, 255); captain.headMain = new Color32(30, 46, 96, 255); captain.headTrim = new Color32(255, 214, 90, 255);
            captain.accent = new Color32(255, 214, 90, 255); captain.headgear = SkinHeadgear.CaptainHat;

            var sage = Skin("sage", "Pháp sư tri thức", "Áo choàng tím thêu sao, mũ phù thủy và bụi sao lấp lánh của tri thức.", 750);
            sage.shirt = new Color32(124, 64, 176, 255); sage.trousers = new Color32(70, 40, 110, 255); sage.boots = new Color32(60, 40, 80, 255);
            sage.backpack = new Color32(110, 70, 150, 255); sage.headMain = new Color32(110, 56, 166, 255); sage.headTrim = new Color32(255, 214, 90, 255);
            sage.accent = new Color32(255, 230, 120, 255); sage.headgear = SkinHeadgear.WizardHat; sage.sparkles = true;
            sage.aura = new Color(.8f, .6f, 1f, .35f);

            var dragon = Skin("dragon_warrior", "Chiến binh rồng", "Giáp vảy rồng đỏ, mũ sừng rồng và áo choàng lửa. Phần thưởng cho người chinh phục Boss cuối!", 1500);
            dragon.shirt = new Color32(200, 54, 40, 255); dragon.trousers = new Color32(70, 40, 36, 255); dragon.boots = new Color32(50, 30, 26, 255);
            dragon.backpack = new Color32(120, 40, 30, 255); dragon.headMain = new Color32(186, 44, 36, 255); dragon.headTrim = new Color32(255, 200, 70, 255);
            dragon.accent = new Color32(255, 196, 60, 255); dragon.headgear = SkinHeadgear.DragonHelm; dragon.cape = true; dragon.capeColor = new Color32(140, 24, 20, 255);
            dragon.sparkles = true; dragon.aura = new Color(1f, .5f, .2f, .4f); dragon.requirement = SkinRequirement.FinalBoss;

            return new List<SkinData> { explorer, guard, knight, captain, sage, dragon };
        }

        private static SkinData Skin(string id, string title, string description, int price)
        {
            var skin = CreateInstance<SkinData>();
            skin.name = id;
            skin.id = id; skin.displayName = title; skin.description = description; skin.price = price;
            return skin;
        }
    }
}
