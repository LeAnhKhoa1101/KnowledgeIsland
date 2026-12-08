using System.Text.RegularExpressions;

namespace KnowledgeIsland.ProgressApi;

// Shop economy on the server: gold, bag items, outfits and one-time rewards.
// Every change arrives as an op with a unique id (applied once, table applied_ops), in the order the
// device made it. Gold and items are never copied from a snapshot, so loading or syncing many times
// can never duplicate them, and two devices spending the same gold cannot both succeed.
// Prices must match the game (Assets/KnowledgeIsland/Resources/Shop/*.asset, defaults in ItemDatabase.cs).
public static class Economy
{
    public const int Version = 1;
    public const string DefaultSkin = "explorer";
    public const int MaxStack = 99;
    public const int MaxQuantity = 5;
    public const int MaxGoldPerOp = 1000;
    public const string FinalBossReward = "first:final_boss";
    public const int FinalBossStage = 4;   // stage 5, Kền kền mẹ

    // The time clock ("clock") was removed from the shop: every learning stage now has its own timer.
    // It is no longer sold (a buy is rejected as an unknown item); clocks bought earlier stay harmless in the save.
    public static readonly IReadOnlyDictionary<string, int> ItemPrices = new Dictionary<string, int>
    {
        ["shield"] = 80, ["book"] = 60, ["charm"] = 100, ["potion"] = 120, ["crystal"] = 150,
    };

    // Items no longer sold, with the gold given back per piece when a player still owns some (op "refund").
    public static readonly IReadOnlyDictionary<string, int> RetiredPrices = new Dictionary<string, int>
    {
        ["clock"] = 50,
    };

    public static readonly IReadOnlyDictionary<string, int> SkinPrices = new Dictionary<string, int>
    {
        [DefaultSkin] = 0, ["forest_guard"] = 450, ["light_knight"] = 500, ["captain"] = 600, ["sage"] = 750, ["dragon_warrior"] = 1500,
    };

    private static readonly Regex RewardId = new Regex("^first:[a-z0-9_]{1,40}$");

    public enum Result { Applied, Ignored, Rejected }

    public static void Normalize(ProgressState s)
    {
        s.economy = Version;
        s.gold = Math.Max(0, s.gold);
        s.goldEarned = Math.Max(0, s.goldEarned);
        s.items = (s.items ?? new List<ItemStack>())
            .Where(i => i != null && i.id != null && (ItemPrices.ContainsKey(i.id) || RetiredPrices.ContainsKey(i.id)))
            .GroupBy(i => i.id)
            .Select(g => new ItemStack { id = g.Key, count = Math.Clamp(g.Sum(i => i.count), 0, MaxStack) })
            .Where(i => i.count > 0)
            .OrderBy(i => i.id, StringComparer.Ordinal).ToList();
        s.skins = (s.skins ?? new List<string>()).Where(k => k != null && SkinPrices.ContainsKey(k)).Append(DefaultSkin).Distinct()
            .OrderBy(k => SkinPrices[k]).ToList();
        if (string.IsNullOrEmpty(s.equippedSkin) || !s.skins.Contains(s.equippedSkin)) s.equippedSkin = DefaultSkin;
        s.claimed = (s.claimed ?? new List<string>()).Where(c => c != null && RewardId.IsMatch(c)).Distinct()
            .OrderBy(c => c, StringComparer.Ordinal).Take(200).ToList();
    }

    public static int Count(ProgressState s, string item) => s.items.FirstOrDefault(i => i.id == item)?.count ?? 0;

    private static void SetCount(ProgressState s, string item, int count)
    {
        s.items.RemoveAll(i => i.id == item);
        if (count > 0) s.items.Add(new ItemStack { id = item, count = Math.Min(MaxStack, count) });
        s.items.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
    }

    public static Result Apply(ProgressState s, CounterOp op)
    {
        switch (op.key)
        {
            case "gold": return Earn(s, op);
            case "buy": return Buy(s, op);
            case "use": return Use(s, op);
            case "refund": return Refund(s, op);
            default: return Result.Ignored;
        }
    }

    // Rewards. "first:*" ids are paid once per profile, even if two devices both earned them offline.
    private static Result Earn(ProgressState s, CounterOp op)
    {
        if (op.delta <= 0 || op.delta > MaxGoldPerOp) return Result.Rejected;
        if (!string.IsNullOrEmpty(op.item) && op.item.StartsWith("first:"))
        {
            if (!RewardId.IsMatch(op.item) || s.claimed.Contains(op.item)) return Result.Ignored;
            s.claimed.Add(op.item);
            s.claimed.Sort(StringComparer.Ordinal);
        }
        s.gold += op.delta;
        s.goldEarned += op.delta;
        return Result.Applied;
    }

    private static Result Buy(ProgressState s, CounterOp op)
    {
        string item = op.item ?? "";
        if (item.StartsWith("skin:"))
        {
            string skin = item.Substring(5);
            if (op.delta != 1 || !SkinPrices.TryGetValue(skin, out int skinPrice) || skin == DefaultSkin) return Result.Rejected;
            if (s.skins.Contains(skin) || op.cost != skinPrice || s.gold < skinPrice) return Result.Rejected;
            if (skin == "dragon_warrior" && !s.claimed.Contains(FinalBossReward) && s.stars[FinalBossStage] <= 0) return Result.Rejected;
            s.gold -= skinPrice;
            s.skins.Add(skin);
            Normalize(s);
            return Result.Applied;
        }
        if (!ItemPrices.TryGetValue(item, out int price)) return Result.Rejected;
        if (op.delta < 1 || op.delta > MaxQuantity || op.cost != price * op.delta) return Result.Rejected;
        if (s.gold < op.cost || Count(s, item) + op.delta > MaxStack) return Result.Rejected;
        s.gold -= op.cost;
        SetCount(s, item, Count(s, item) + op.delta);
        return Result.Applied;
    }

    // Gives back the price of every piece of a retired item the profile still owns (uses the server count, so a
    // retried or duplicated refund pays nothing more).
    private static Result Refund(ProgressState s, CounterOp op)
    {
        string item = op.item ?? "";
        if (!RetiredPrices.TryGetValue(item, out int price)) return Result.Rejected;
        int have = Count(s, item);
        if (have <= 0) return Result.Ignored;
        s.gold += (long)have * price;
        SetCount(s, item, 0);
        return Result.Applied;
    }

    private static Result Use(ProgressState s, CounterOp op)
    {
        string item = op.item ?? "";
        if (!ItemPrices.ContainsKey(item) || op.delta < 1 || op.delta > MaxStack) return Result.Rejected;
        int have = Count(s, item);
        if (have < op.delta) return Result.Rejected;
        SetCount(s, item, have - op.delta);
        return Result.Applied;
    }
}
