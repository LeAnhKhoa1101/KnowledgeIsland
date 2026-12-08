using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace KnowledgeIsland
{
    // Pure economy rules (C# 5 syntax, no UnityEngine) so Tests/Check-ShopRules.ps1 can compile and
    // check them offline. Numbers come from EconomyConfig (Resources/Shop/ItemDatabase.asset).
    public static class EconomyRules
    {
        public const int MaxQuantityPerPurchase = 5;
        public const int MaxStack = 99;

        // Completion gold for a won round: 1 star / 2 stars / 3 stars.
        public static int StageGold(int stars, int oneStar, int twoStars, int threeStars)
        {
            if (stars <= 0) return 0;
            if (stars == 1) return Math.Max(0, oneStar);
            if (stars == 2) return Math.Max(0, twoStars);
            return Math.Max(0, threeStars);
        }

        // Lucky charm: doubles only the normal completion gold (never XP, stars or first-time rewards).
        public static int CharmedStageGold(int stageGold, bool charmActive)
        {
            return charmActive ? stageGold * 2 : stageGold;
        }

        // "3 correct in a row" bonus: due on the 3rd, 6th, 9th... consecutive correct answer.
        public static bool StreakBonusDue(int streak, int every)
        {
            return every > 0 && streak > 0 && streak % every == 0;
        }

        // Gold can never go below zero.
        public static long AddGold(long gold, long delta)
        {
            long result = gold + delta;
            return result < 0 ? 0 : result;
        }

        public static bool ValidQuantity(int quantity)
        {
            return quantity >= 1 && quantity <= MaxQuantityPerPurchase;
        }

        public static long Cost(int unitPrice, int quantity)
        {
            return (long)Math.Max(0, unitPrice) * Math.Max(0, quantity);
        }

        public static bool CanAfford(long gold, int unitPrice, int quantity)
        {
            return ValidQuantity(quantity) && unitPrice >= 0 && gold >= Cost(unitPrice, quantity);
        }

        // Stacks are capped so a bag never overflows (and the server applies the same cap).
        public static bool FitsInBag(int owned, int quantity)
        {
            return owned + quantity <= MaxStack;
        }

        // Restoring potion: only after losing a turn/heart, never above the maximum, at most N per round.
        public static bool PotionAllowed(int lost, int usedThisRound, int maxPerRound)
        {
            return lost > 0 && usedThisRound < maxPerRound;
        }

        // Reward ids that may be claimed once per profile (the server keeps the same set).
        public static string FirstClearId(int stage) { return "first:stage_" + (stage + 1); }
        public const string FinalBossId = "first:final_boss";
        public static string FirstDrawingId(string creature) { return "first:draw_" + creature; }
    }

    // "Sách thông thái": a way to solve the current question, never the answer itself.
    public static class HintBook
    {
        private static readonly Regex Add = new Regex(@"^(\d+) \+ (\d+) = \?$");
        private static readonly Regex Sub = new Regex(@"^(\d+) - (\d+) = \?$");
        private static readonly Regex Mul = new Regex(@"^(\d+) × (\d+) = \?$");
        private static readonly Regex Div = new Regex(@"^(\d+) : (\d+) = \?$");
        private static readonly Regex MissingAddendRight = new Regex(@"^(\d+) \+ \? = (\d+)$");
        private static readonly Regex MissingAddendLeft = new Regex(@"^\? \+ (\d+) = (\d+)$");
        private static readonly Regex MissingSubtrahend = new Regex(@"^(\d+) - \? = (\d+)$");
        private static readonly Regex MissingMinuend = new Regex(@"^\? - (\d+) = (\d+)$");
        private static readonly Regex MissingFactor = new Regex(@"^\? × (\d+) = (\d+)$");
        private static readonly Regex Numbers = new Regex(@"\d+");

        public static string Strategy(string prompt, string answer, string fallback)
        {
            var candidates = new List<string>();
            Collect(prompt ?? "", candidates);
            if (!string.IsNullOrEmpty(fallback)) candidates.Add(fallback);
            candidates.Add("Làm từng bước nhỏ, rồi thử lại bằng phép tính ngược để kiểm tra nhé.");
            foreach (string hint in candidates)
                if (!RevealsAnswer(hint, answer)) return hint;
            return candidates[candidates.Count - 1];
        }

        // True when the hint contains the answer as a whole number (or the answer text itself).
        public static bool RevealsAnswer(string hint, string answer)
        {
            if (string.IsNullOrEmpty(hint) || string.IsNullOrEmpty(answer)) return false;
            int dummy;
            if (!int.TryParse(answer, out dummy)) return hint.Contains(answer);
            foreach (Match m in Numbers.Matches(hint))
                if (m.Value == answer) return true;
            return false;
        }

        private static void Collect(string prompt, List<string> list)
        {
            Match m;
            if ((m = Add.Match(prompt)).Success) { Addition(N(m, 1), N(m, 2), list); return; }
            if ((m = Sub.Match(prompt)).Success) { Subtraction(N(m, 1), N(m, 2), list); return; }
            if ((m = Mul.Match(prompt)).Success) { Multiplication(N(m, 1), N(m, 2), list); return; }
            if ((m = Div.Match(prompt)).Success) { Division(N(m, 1), N(m, 2), list); return; }
            if ((m = MissingAddendRight.Match(prompt)).Success || (m = MissingAddendLeft.Match(prompt)).Success)
            {
                int known = N(m, 1), total = N(m, 2);
                list.Add("Số cần tìm cộng với " + known + " thì được " + total + ". Hãy lấy " + total + " trừ đi " + known + ".");
                list.Add("Từ " + known + ", đếm thêm từng bước cho tới " + total + " và đếm xem đã thêm bao nhiêu.");
                return;
            }
            if ((m = MissingSubtrahend.Match(prompt)).Success)
            {
                int start = N(m, 1), rest = N(m, 2);
                list.Add("Từ " + rest + " đếm lên tới " + start + ": khoảng cách giữa hai số chính là số cần tìm.");
                return;
            }
            if ((m = MissingMinuend.Match(prompt)).Success)
            {
                int taken = N(m, 1), rest = N(m, 2);
                list.Add("Số ban đầu bị bớt " + taken + " còn " + rest + ". Hãy cộng " + rest + " với " + taken + " để tìm lại.");
                return;
            }
            if ((m = MissingFactor.Match(prompt)).Success)
            {
                int factor = N(m, 1), product = N(m, 2);
                list.Add("Đọc bảng nhân " + factor + ": " + factor + " nhân với mấy thì được " + product + "? Hoặc lấy " + product + " chia cho " + factor + ".");
                return;
            }
            if (prompt.Contains("x ="))
            {
                list.Add("Tìm x: trước tiên bớt số được cộng thêm ở cả hai vế, sau đó chia cho số đứng trước x.");
                return;
            }
            if (prompt.Contains("%"))
            {
                list.Add("Tìm 10% trước (chia cho 10), rồi nhân lên cho đủ số phần trăm cần tìm.");
                return;
            }
            if (prompt.Contains("("))
            {
                list.Add("Làm phép tính trong ngoặc trước, sau đó mới tính phần còn lại.");
                return;
            }
            if (prompt.Contains("×") || prompt.Contains(":"))
            {
                list.Add("Nhân, chia trước; cộng, trừ sau. Tính từng phần rồi ghép lại.");
                return;
            }
        }

        private static int N(Match m, int group) { return int.Parse(m.Groups[group].Value); }

        private static void Addition(int a, int b, List<string> list)
        {
            if (b % 10 == 9) list.Add("Hãy cộng " + a + " với " + (b + 1) + ", sau đó trừ đi 1.");
            if (a % 10 == 9) list.Add("Hãy cộng " + (a + 1) + " với " + b + ", sau đó trừ đi 1.");
            if (b % 10 == 8) list.Add("Hãy cộng " + a + " với " + (b + 2) + ", sau đó trừ đi 2.");
            if (a % 10 == 8) list.Add("Hãy cộng " + (a + 2) + " với " + b + ", sau đó trừ đi 2.");
            int need = 10 - a % 10;
            if (a % 10 != 0 && a % 10 + b % 10 >= 10 && b > need)
                list.Add("Tách " + b + " thành " + need + " và " + (b - need) + ": " + a + " + " + need + " được số tròn chục, rồi cộng tiếp " + (b - need) + ".");
            if (a >= 10 && b >= 10 && (a % 10 + b % 10) % 10 != 0)
                list.Add("Cộng hàng chục trước (" + (a / 10 * 10) + " + " + (b / 10 * 10) + "), sau đó cộng hàng đơn vị (" + (a % 10) + " + " + (b % 10) + ").");
            list.Add("Giữ số " + Math.Max(a, b) + " trong đầu, rồi đếm thêm " + Math.Min(a, b) + " bước nữa.");
        }

        private static void Subtraction(int a, int b, List<string> list)
        {
            if (b % 10 == 9) list.Add("Hãy lấy " + a + " trừ " + (b + 1) + ", sau đó cộng thêm 1.");
            if (b % 10 == 8) list.Add("Hãy lấy " + a + " trừ " + (b + 2) + ", sau đó cộng thêm 2.");
            if (b < 10 && a % 10 < b && a % 10 != 0)
                list.Add("Trừ " + (a % 10) + " trước để được số tròn chục, rồi trừ tiếp " + (b - a % 10) + ".");
            if (b < 10 && a % 10 == 0 && a >= 10)
                list.Add("Lấy 10 trừ " + b + ", rồi cộng kết quả với " + (a - 10) + ".");
            if (b >= 10 && b % 10 != 0)
                list.Add("Trừ hàng chục trước: " + a + " - " + (b / 10 * 10) + ", sau đó trừ tiếp " + (b % 10) + ".");
            list.Add("Nghĩ ngược lại: " + b + " cộng với số nào thì được " + a + "?");
        }

        private static void Multiplication(int a, int b, List<string> list)
        {
            int big = Math.Max(a, b), small = Math.Min(a, b);
            if (small == 9 || big == 9) { int k = small == 9 ? big : small; list.Add("Tính " + k + " × 10 rồi trừ đi " + k + "."); }
            if (small == 5 || big == 5) { int k = small == 5 ? big : small; list.Add("Tính " + k + " × 10 rồi chia đôi kết quả."); }
            if (small == 4) list.Add("Nhân đôi " + big + ", rồi nhân đôi thêm một lần nữa.");
            if (small == 2) list.Add("Nhân với 2 nghĩa là gấp đôi: lấy " + big + " cộng " + big + ".");
            if (big >= 10)
            {
                if (big % 10 == 0) list.Add("Tính " + (big / 10) + " × " + small + " rồi viết thêm một chữ số 0.");
                else list.Add("Tách " + big + " = " + (big / 10 * 10) + " + " + (big % 10) + ": nhân từng phần với " + small + " rồi cộng lại.");
            }
            if (small >= 3) list.Add("Nhớ " + big + " × " + (small - 1) + " trong bảng nhân, rồi cộng thêm " + big + ".");
            list.Add(big + " × " + small + " là " + small + " nhóm, mỗi nhóm " + big + ": cộng " + big + " liên tiếp " + small + " lần.");
        }

        private static void Division(int p, int a, List<string> list)
        {
            list.Add("Nghĩ phép nhân ngược: " + a + " nhân với số nào thì được " + p + "? Đọc lại bảng nhân " + a + ".");
            if (p >= 100) list.Add("Tách " + p + " thành các phần dễ chia cho " + a + ", chia từng phần rồi cộng lại.");
        }
    }
}
