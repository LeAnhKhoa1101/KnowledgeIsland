using System;

namespace KnowledgeIsland
{
    // Pure rules (C# 5 syntax, no UnityEngine or storage) so rewards can be tested offline.
    public static class ProgressRules
    {
        public const int FirstClearXp = 100;
        public const int XpPerLevel = 300;
        public const int StageCount = 6;
        public const int PlannedStageCount = StageCount;

        // Kept for the five-question rule: 5/5 = 3 stars, 3–4/5 = 2, 0–2/5 = 1, loss = 0.
        public static int Stars(bool won, int firstTryCorrect)
        {
            return Stars(won, firstTryCorrect, 5);
        }

        // Same thresholds as a ratio, so stages with a boss phase use one rule:
        // at least 90% first-try correct = 3 stars, at least 60% = 2, otherwise 1.
        public static int Stars(bool won, int firstTryCorrect, int totalQuestions)
        {
            if (!won) return 0;
            if (totalQuestions <= 0) return 1;
            firstTryCorrect = Math.Max(0, Math.Min(firstTryCorrect, totalQuestions));
            if (firstTryCorrect * 10 >= totalQuestions * 9) return 3;
            if (firstTryCorrect * 10 >= totalQuestions * 6) return 2;
            return 1;
        }

        // Boat stage: accuracy stars, capped by the lives left (3 lives and all correct = 3 stars).
        public static int BoatStars(bool won, int firstTryCorrect, int totalQuestions, int livesLeft)
        {
            if (!won) return 0;
            return Math.Max(1, Math.Min(Stars(true, firstTryCorrect, totalQuestions), livesLeft));
        }

        public static int TotalXp(int[] bestStars)
        {
            int total = 0;
            foreach (int stars in bestStars)
                if (stars > 0) total += FirstClearXp;
            return total;
        }

        public static int Level(int totalXp)
        {
            return 1 + Math.Max(0, totalXp) / XpPerLevel;
        }

        public static bool IsUnlocked(int[] bestStars, int stage, int availableStages)
        {
            if (stage < 0 || stage >= availableStages || stage >= bestStars.Length) return false;
            return stage == 0 || bestStars[stage] > 0 || bestStars[stage - 1] > 0;
        }

        public static bool AllCleared(int[] bestStars)
        {
            foreach (int stars in bestStars)
                if (stars <= 0) return false;
            return bestStars.Length > 0;
        }

        // Returns the XP awarded: 100 the first time a stage is cleared, 0 afterwards.
        public static int RecordStars(int[] bestStars, int stage, int stars)
        {
            if (stars <= 0) return 0;
            int reward = bestStars[stage] > 0 ? 0 : FirstClearXp;
            bestStars[stage] = Math.Max(bestStars[stage], Math.Min(3, stars));
            return reward;
        }

        public static int RecordResult(int[] bestStars, int stage, bool won, int firstTryCorrect)
        {
            return RecordStars(bestStars, stage, Stars(won, firstTryCorrect));
        }
    }
}
