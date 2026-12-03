namespace KnowledgeIsland
{
    // Pure rules, independent of Unity and storage, so rewards can be tested offline.
    public static class ProgressRules
    {
        public const int FirstClearXp = 100;
        public const int XpPerLevel = 300;
        public const int PlannedStageCount = 9;

        public static int Stars(bool won, int firstTryCorrect)
        {
            if (!won) return 0;
            return firstTryCorrect >= 5 ? 3 : firstTryCorrect >= 3 ? 2 : 1;
        }

        public static int TotalXp(int[] bestStars)
        {
            int total = 0;
            foreach (int stars in bestStars)
                if (stars > 0) total += FirstClearXp;
            return total;
        }

        public static int Level(int totalXp) => 1 + totalXp / XpPerLevel;

        public static bool IsUnlocked(int[] bestStars, int stage, int availableStages)
        {
            if (stage < 0 || stage >= availableStages || stage >= bestStars.Length) return false;
            return stage == 0 || bestStars[stage] > 0 || bestStars[stage - 1] > 0;
        }

        public static int RecordResult(int[] bestStars, int stage, bool won, int firstTryCorrect)
        {
            if (!won) return 0;
            int reward = bestStars[stage] > 0 ? 0 : FirstClearXp;
            bestStars[stage] = System.Math.Max(bestStars[stage], Stars(true, firstTryCorrect));
            return reward;
        }
    }
}
