using UnityEngine;

namespace KnowledgeIsland
{
    public enum SkinHeadgear { ExplorerHat, LeafHood, KnightHelmet, CaptainHat, WizardHat, DragonHelm }
    public enum SkinRequirement { None, FinalBoss }

    // One outfit of the explorer (cosmetic only: no stat changes). The character is built from parts
    // (CharacterSkin.cs), so an outfit is a palette plus headgear/cape/accessory and works in every stage.
    [CreateAssetMenu(fileName = "Skin", menuName = "Knowledge Island/Shop Skin")]
    public sealed class SkinData : ScriptableObject
    {
        [Tooltip("Mã lưu trữ/đồng bộ. Không đổi sau khi phát hành.")]
        public string id = "";
        public string displayName = "";
        [TextArea(2, 4)] public string description = "";
        [Min(0)] public int price;
        public SkinRequirement requirement;

        [Header("Màu trang phục")]
        public Color shirt = new Color32(239, 179, 56, 255);
        public Color trousers = new Color32(55, 90, 100, 255);
        public Color boots = new Color32(70, 50, 42, 255);
        public Color backpack = new Color32(144, 95, 57, 255);
        public Color headMain = new Color32(204, 151, 80, 255);
        public Color headTrim = new Color32(240, 204, 128, 255);
        public Color accent = new Color32(255, 214, 90, 255);

        [Header("Phụ kiện")]
        public SkinHeadgear headgear;
        public bool cape;
        public Color capeColor = new Color32(180, 40, 50, 255);
        [Tooltip("Hiệu ứng lấp lánh quanh nhân vật (trang phục hiếm).")]
        public bool sparkles;
        public Color aura = new Color(1, 1, 1, 0);
    }
}
