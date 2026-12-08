using System;

namespace KnowledgeIsland
{
    // Outfits: owned list + the one being worn. Purely cosmetic, every stage reads Equipped when it
    // builds the explorer (CharacterSkin.Apply).
    public static class SkinManager
    {
        public static event Action<SkinData> SkinChanged;

        public static SkinData Equipped => ItemDatabase.Current.Skin(SaveData.EquippedSkin);

        public static bool Owns(SkinData skin) => skin != null && SaveData.OwnsSkin(skin.id);

        public static bool IsWorn(SkinData skin) => skin != null && SaveData.EquippedSkin == skin.id;

        // Requirement met (the dragon outfit needs the final boss beaten). Price is checked by ShopManager.
        public static bool IsUnlocked(SkinData skin)
        {
            if (skin == null) return false;
            if (skin.requirement == SkinRequirement.None) return true;
            int stage = ItemDatabase.Economy.finalBossStage;
            return SaveData.Stars(stage) > 0 || SaveData.HasClaimed(EconomyRules.FinalBossId);
        }

        public static string RequirementText(SkinData skin) =>
            skin != null && skin.requirement == SkinRequirement.FinalBoss ? "Đánh bại Boss cuối (Kền kền mẹ, Màn 5) để mở khóa" : "";

        public static bool Equip(SkinData skin)
        {
            if (!Owns(skin)) return false;
            if (IsWorn(skin)) return true;
            SaveData.SetEquippedSkin(skin.id);
            SkinChanged?.Invoke(skin);
            return true;
        }

        internal static void RaiseChanged() => SkinChanged?.Invoke(Equipped);
    }
}
