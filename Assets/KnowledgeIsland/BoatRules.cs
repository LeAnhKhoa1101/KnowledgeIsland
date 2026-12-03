using System;

namespace KnowledgeIsland
{
    public enum BoatCell { Empty = 0, Obstacle = 1, Correct = 2, Wrong = 3 }

    public sealed class BoatRow
    {
        public readonly BoatCell[] Lanes = new BoatCell[BoatRules.LaneCount];
        public bool IsAnswerRow;
    }

    // Plans the river rows for the boat stage (pure C# 5, testable offline).
    // Fairness rules: an obstacle row never blocks all three lanes; an answer row holds one correct
    // and one wrong answer plus an empty lane and never an obstacle, so answering never costs a life.
    public sealed class BoatPlanner
    {
        private readonly Random rng;
        private int obstacleRowsSinceAnswer;

        public BoatPlanner(int seed) { rng = new Random(seed); }

        // progress 0..1 raises the chance of two-obstacle rows.
        public BoatRow Next(bool answerRowAllowed, float progress)
        {
            var row = new BoatRow();
            bool wantAnswers = answerRowAllowed && obstacleRowsSinceAnswer >= 1 && (obstacleRowsSinceAnswer >= 2 || rng.Next(2) == 0);
            if (wantAnswers)
            {
                int correct = rng.Next(BoatRules.LaneCount);
                int wrong = (correct + 1 + rng.Next(BoatRules.LaneCount - 1)) % BoatRules.LaneCount;
                row.Lanes[correct] = BoatCell.Correct;
                row.Lanes[wrong] = BoatCell.Wrong;
                row.IsAnswerRow = true;
                obstacleRowsSinceAnswer = 0;
                return row;
            }
            float doubleChance = .15f + .45f * Math.Max(0f, Math.Min(1f, progress));
            int count = rng.NextDouble() < doubleChance ? 2 : 1;
            int free = rng.Next(BoatRules.LaneCount);
            if (count == 2)
            {
                for (int lane = 0; lane < BoatRules.LaneCount; lane++)
                    if (lane != free) row.Lanes[lane] = BoatCell.Obstacle;
            }
            else row.Lanes[(free + 1 + rng.Next(BoatRules.LaneCount - 1)) % BoatRules.LaneCount] = BoatCell.Obstacle;
            obstacleRowsSinceAnswer++;
            return row;
        }
    }

    public static class BoatRules
    {
        public const int LaneCount = 3;
        public const float ReactionSeconds = .55f;

        public static int CountOf(BoatRow row, BoatCell cell)
        {
            int n = 0;
            foreach (var c in row.Lanes) if (c == cell) n++;
            return n;
        }

        public static bool HasFreeLane(BoatRow row)
        {
            foreach (var c in row.Lanes) if (c != BoatCell.Obstacle) return true;
            return false;
        }

        // Rows must be far enough apart to react and cross two lanes before the next row arrives.
        public static float MinGapSeconds(float laneChangeSeconds)
        {
            return ReactionSeconds + 2 * Math.Max(.05f, laneChangeSeconds);
        }

        public static float Speed(float start, float perCorrect, float max, int correctAnswers)
        {
            return Math.Min(max, start + perCorrect * Math.Max(0, correctAnswers));
        }
    }
}
