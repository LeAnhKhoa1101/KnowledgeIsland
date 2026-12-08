using System;

namespace KnowledgeIsland
{
    // Gold rewards. Normal rewards add up; one-time rewards ("first:*") are claimed once per profile,
    // here and again on the server. Numbers: EconomyConfig (Resources/Shop/Economy.asset).
    public static class RewardManager
    {
        // amount, short label (shown next to the flying coins)
        public static event Action<int, string> GoldAwarded;

        private static int streak;

        public static int Streak => streak;

        // Call when a round starts so a streak never carries over between rounds.
        public static void StartRound() => streak = 0;

        // A question answered correctly: +10, and +20 more on every 3rd correct answer in a row.
        public static int CorrectAnswer()
        {
            var e = ItemDatabase.Economy;
            streak++;
            int total = e.goldPerCorrect;
            CurrencyManager.Earn(e.goldPerCorrect);
            GoldAwarded?.Invoke(e.goldPerCorrect, "+" + e.goldPerCorrect);
            if (EconomyRules.StreakBonusDue(streak, e.streakLength) && e.streakBonus > 0)
            {
                CurrencyManager.Earn(e.streakBonus);
                GoldAwarded?.Invoke(e.streakBonus, "Chuỗi " + e.streakLength + " câu đúng! +" + e.streakBonus);
                total += e.streakBonus;
            }
            return total;
        }

        public static void WrongAnswer() => streak = 0;

        public struct StageReward
        {
            public int stageGold, charmBonus, firstClear, finalBoss;
            public int Total => stageGold + charmBonus + firstClear + finalBoss;
        }

        // A won round (called once per round from RecordWin). charm = lucky charm active this round.
        public static StageReward StageCleared(int stage, int stars, bool charm)
        {
            var e = ItemDatabase.Economy;
            var r = new StageReward();
            r.stageGold = EconomyRules.StageGold(stars, e.stageGoldOneStar, e.stageGoldTwoStars, e.stageGoldThreeStars);
            r.charmBonus = EconomyRules.CharmedStageGold(r.stageGold, charm) - r.stageGold;
            if (r.stageGold + r.charmBonus > 0) CurrencyManager.Earn(r.stageGold + r.charmBonus);
            r.firstClear = Claim(EconomyRules.FirstClearId(stage), e.firstClearBonus);
            if (stage == e.finalBossStage) r.finalBoss = Claim(EconomyRules.FinalBossId, e.finalBossBonus);
            if (r.Total > 0) GoldAwarded?.Invoke(r.Total, "+" + r.Total);
            return r;
        }

        // First time the museum recognises a drawing of this creature (replaces "AR discovery").
        public static int CreatureDiscovered(string creature)
        {
            int gold = Claim(EconomyRules.FirstDrawingId(creature), ItemDatabase.Economy.firstDiscoveryBonus);
            if (gold > 0) GoldAwarded?.Invoke(gold, "Khám phá mới! +" + gold);
            return gold;
        }

        private static int Claim(string id, int amount)
        {
            if (amount <= 0 || SaveData.HasClaimed(id)) return 0;
            SaveData.ClaimLocal(id);
            CurrencyManager.Earn(amount, id);
            return amount;
        }

        // Items taken out of the shop (id → gold per piece). Must match RetiredPrices in Server/ProgressApi/Economy.cs.
        public static readonly System.Collections.Generic.Dictionary<string, int> RetiredItems = new System.Collections.Generic.Dictionary<string, int> { { "clock", 50 } };

        // Pieces of retired items still in the bag are sold back for their full price, once. Returns the gold given.
        public static int RefundRetiredItems(out int pieces)
        {
            int total = 0;
            pieces = 0;
            foreach (var pair in RetiredItems)
            {
                int have = SaveData.ItemCount(pair.Key);
                if (have <= 0) continue;
                pieces += have;
                total += have * pair.Value;
                SaveData.SetItemCount(pair.Key, 0);
                SaveData.AddGoldLocal((long)have * pair.Value, earned: false);
                SaveData.QueueOp("refund", have, pair.Key, pair.Value);
            }
            if (total > 0) { SaveData.CommitEconomy(); CurrencyManager.RaiseChanged(); }
            return total;
        }

        // Saves from before the shop existed: stages already cleared and creatures already drawn get their
        // one-time rewards once, so upgrading never loses anything (the server still pays each id only once).
        public static int MigrateLegacySave()
        {
            if (SaveData.EconomyMigrated) return 0;
            var e = ItemDatabase.Economy;
            int total = 0;
            for (int stage = 0; stage < SaveData.Stages; stage++)
            {
                if (SaveData.Stars(stage) <= 0) continue;
                total += Claim(EconomyRules.FirstClearId(stage), e.firstClearBonus);
                if (stage == e.finalBossStage) total += Claim(EconomyRules.FinalBossId, e.finalBossBonus);
            }
            foreach (var creature in SaveData.CreatureIds)
                if (SaveData.HasBadge("artist_" + creature)) total += Claim(EconomyRules.FirstDrawingId(creature), e.firstDiscoveryBonus);
            SaveData.EconomyMigrated = true;
            SaveData.CommitEconomy();
            return total;
        }
    }
}
