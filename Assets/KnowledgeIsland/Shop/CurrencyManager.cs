using System;

namespace KnowledgeIsland
{
    // Gold (Vàng): earned by playing (RewardManager), spent only in the shop (ShopManager).
    // Separate from XP (levels, ProgressRules) and stars (stage results).
    public static class CurrencyManager
    {
        public static event Action<long> GoldChanged;

        public static long Gold => SaveData.Gold;

        public static bool CanAfford(long cost) => cost >= 0 && Gold >= cost;

        // rewardId "first:..." marks a one-time reward (the server pays each id once per profile).
        internal static void Earn(int amount, string rewardId = null)
        {
            if (amount <= 0) return;
            SaveData.AddGoldLocal(amount);
            SaveData.QueueOp("gold", amount, rewardId, 0);
            SaveData.CommitEconomy();
            RaiseChanged();
        }

        internal static void RaiseChanged() => GoldChanged?.Invoke(Gold);

        public static string Format(long gold) => gold.ToString("#,0").Replace(',', '.');
    }
}
