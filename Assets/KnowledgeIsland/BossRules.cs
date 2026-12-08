using System;

namespace KnowledgeIsland
{
    // Learning-linked boss combat, pure C# 5 so it can be tested offline.
    // Correct answer = the explorer attacks; wrong answer or timeout = the boss attacks.
    public sealed class BossFight
    {
        public readonly int MaxBossHp;
        public readonly int MaxHearts;
        public int BossHp;
        public int Hearts;
        public int Streak;
        public int Asked;
        public int Correct;
        private readonly int damagePerCorrect;
        private readonly int comboBonus;

        public BossFight(int bossHp, int hearts, int damagePerCorrect, int comboBonus)
        {
            MaxBossHp = BossHp = Math.Max(1, bossHp);
            MaxHearts = Hearts = Math.Max(1, hearts);
            this.damagePerCorrect = Math.Max(1, damagePerCorrect);
            this.comboBonus = Math.Max(0, comboBonus);
        }

        public bool BossDefeated { get { return BossHp <= 0; } }
        public bool PlayerDefeated { get { return Hearts <= 0; } }
        public bool Over { get { return BossDefeated || PlayerDefeated; } }

        // Damage the next correct answer would deal (combo bonus from the second correct in a row).
        public int NextDamage
        {
            get { return damagePerCorrect + (comboBonus > 0 && Streak >= 1 ? comboBonus : 0); }
        }

        public int AnswerCorrect()
        {
            return AnswerCorrect(1);
        }

        // multiplier 2 = power crystal (Shop item): the next correct answer deals double damage.
        public int AnswerCorrect(int multiplier)
        {
            if (Over) return 0;
            int damage = NextDamage * Math.Max(1, Math.Min(3, multiplier));
            Streak++;
            Asked++;
            Correct++;
            BossHp = Math.Max(0, BossHp - damage);
            return damage;
        }

        // Wrong answer or timeout: the boss counter-attacks for one heart.
        public void AnswerWrong()
        {
            if (Over) return;
            Streak = 0;
            Asked++;
            Hearts = Math.Max(0, Hearts - 1);
        }

        // Protection shield (Shop item): the wrong answer still counts (streak lost) but no heart is lost.
        public void AnswerWrongBlocked()
        {
            if (Over) return;
            Streak = 0;
            Asked++;
        }

        // Restoring potion (Shop item): one heart back, never above the maximum.
        public bool RestoreHeart()
        {
            if (Over || Hearts >= MaxHearts) return false;
            Hearts++;
            return true;
        }
    }

    public static class BossRules
    {
        // Ant Queen: each hit the explorer takes makes the next march faster, reset by a correct answer.
        public static float AntMarchSeconds(float baseSeconds, int hitsInRow, float speedupPerHit, float minimumSeconds)
        {
            float seconds = baseSeconds * (float)Math.Pow(1 - Math.Max(0f, Math.Min(.8f, speedupPerHit)), Math.Max(0, hitsInRow));
            return Math.Max(minimumSeconds, seconds);
        }

        // Vulture: every Nth question she flies high and the answer time is scaled down.
        public static bool VultureHighFlight(int questionNumber, int every)
        {
            return every > 1 && questionNumber > 0 && questionNumber % every == 0;
        }
    }
}
