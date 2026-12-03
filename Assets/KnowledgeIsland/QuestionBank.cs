using System;
using System.Collections.Generic;

namespace KnowledgeIsland
{
    // Pure C# (C# 5 syntax, no UnityEngine) so Tests/*.ps1 can compile and check it offline.
    public sealed class Question
    {
        public string Prompt;
        public string[] Options;
        public int CorrectIndex;
        public string Hint;
        public int Difficulty;

        public string CorrectText { get { return Options[CorrectIndex]; } }
    }

    // Shared difficulty scale for ages 6–13. Boss questions always use the stage level + 2.
    public static class QuestionBank
    {
        public const int MinDifficulty = 1;
        public const int MaxDifficulty = 10;
        public const int BossOffset = 2;

        private static readonly string[] Names =
        {
            "",
            "Cộng trong phạm vi 10",
            "Cộng, trừ trong phạm vi 10",
            "Cộng, trừ qua 10 (phạm vi 20)",
            "Tìm số còn thiếu (phạm vi 20)",
            "Cộng, trừ có nhớ (phạm vi 100)",
            "Bảng nhân, chia 2–5",
            "Bảng nhân, chia 6–9; tìm thừa số",
            "Nhân, chia số lớn; cộng, trừ phạm vi 1000",
            "Biểu thức nhiều phép tính, có ngoặc",
            "Phân số, phần trăm, tìm x"
        };

        private static readonly string[] Ages = { "", "6 tuổi", "6–7 tuổi", "7 tuổi", "7 tuổi", "7–8 tuổi", "8 tuổi", "8–9 tuổi", "9–10 tuổi", "10–11 tuổi", "11–13 tuổi" };

        public static int Clamp(int difficulty)
        {
            return Math.Max(MinDifficulty, Math.Min(MaxDifficulty, difficulty));
        }

        // Stage levels are capped so the boss level can always be exactly +2 on this scale.
        public static int ClampStageDifficulty(int difficulty)
        {
            return Math.Max(MinDifficulty, Math.Min(MaxDifficulty - BossOffset, difficulty));
        }

        public static int BossDifficulty(int stageDifficulty)
        {
            return ClampStageDifficulty(stageDifficulty) + BossOffset;
        }

        public static string Describe(int difficulty)
        {
            return Names[Clamp(difficulty)];
        }

        public static string AgeHint(int difficulty)
        {
            return Ages[Clamp(difficulty)];
        }

        public static Question Generate(int difficulty, Random rng, int optionCount)
        {
            difficulty = Clamp(difficulty);
            optionCount = Math.Max(2, Math.Min(4, optionCount));
            Draft d;
            switch (difficulty)
            {
                case 1: d = Level1(rng); break;
                case 2: d = Level2(rng); break;
                case 3: d = Level3(rng); break;
                case 4: d = Level4(rng); break;
                case 5: d = Level5(rng); break;
                case 6: d = Level6(rng); break;
                case 7: d = Level7(rng); break;
                case 8: d = Level8(rng); break;
                case 9: d = Level9(rng); break;
                default: d = Level10(rng); break;
            }
            return Build(d, difficulty, optionCount, rng);
        }

        // ---------------------------------------------------------------- drafts

        private sealed class Draft
        {
            public string Prompt;
            public string Answer;
            public string Hint;
            public List<string> Distractors = new List<string>();
        }

        private static Draft Numeric(string prompt, int answer, string hint, params int[] distractors)
        {
            var d = new Draft();
            d.Prompt = prompt;
            d.Answer = answer.ToString();
            d.Hint = hint;
            foreach (int value in distractors)
                if (value >= 0 && value != answer) d.Distractors.Add(value.ToString());
            // Generic near misses keep every level able to fill up to four options.
            int[] near = { 1, -1, 2, -2, 3, -3, 10, -10, 4, -4, 5, -5 };
            foreach (int offset in near)
                if (answer + offset >= 0) d.Distractors.Add((answer + offset).ToString());
            return d;
        }

        private static Question Build(Draft d, int difficulty, int optionCount, Random rng)
        {
            var options = new List<string>();
            options.Add(d.Answer);
            // Keep the first (most instructive) distractors, then pick the rest at random.
            var pool = new List<string>();
            foreach (string s in d.Distractors)
                if (s != d.Answer && !pool.Contains(s)) pool.Add(s);
            int preferred = Math.Min(2, pool.Count);
            for (int i = 0; i < preferred && options.Count < optionCount; i++) options.Add(pool[i]);
            pool.RemoveRange(0, preferred);
            while (options.Count < optionCount && pool.Count > 0)
            {
                int pick = rng.Next(pool.Count);
                options.Add(pool[pick]);
                pool.RemoveAt(pick);
            }
            // Shuffle so the correct answer can be in any position.
            for (int i = options.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                string tmp = options[i]; options[i] = options[j]; options[j] = tmp;
            }
            var q = new Question();
            q.Prompt = d.Prompt;
            q.Options = options.ToArray();
            q.CorrectIndex = options.IndexOf(d.Answer);
            q.Hint = d.Hint;
            q.Difficulty = difficulty;
            return q;
        }

        // ---------------------------------------------------------------- levels

        private static Draft Level1(Random r)
        {
            int a = r.Next(1, 10);
            int b = r.Next(1, 11 - a);
            return Numeric(a + " + " + b + " = ?", a + b, "Đếm thêm " + b + " từ số " + a + ".");
        }

        private static Draft Level2(Random r)
        {
            if (r.Next(2) == 0) return Level1(r);
            int a = r.Next(3, 11);
            int b = r.Next(1, a);
            return Numeric(a + " - " + b + " = ?", a - b, "Đếm lùi " + b + " bước từ số " + a + ".");
        }

        private static Draft Level3(Random r)
        {
            if (r.Next(2) == 0)
            {
                int a = r.Next(2, 10);
                int b = r.Next(11 - a, 10);
                int toTen = 10 - a;
                return Numeric(a + " + " + b + " = ?", a + b,
                    "Tách " + b + " thành " + toTen + " và " + (b - toTen) + ": " + a + " + " + toTen + " = 10, rồi thêm " + (b - toTen) + ".");
            }
            int x = r.Next(11, 19);
            int y = r.Next(x - 9, 10);
            int down = x - 10;
            return Numeric(x + " - " + y + " = ?", x - y,
                "Bớt " + down + " để về 10, rồi bớt tiếp " + (y - down) + ".");
        }

        private static Draft Level4(Random r)
        {
            int form = r.Next(4);
            if (form == 0)
            {
                int a = r.Next(2, 12), c = r.Next(a + 2, 21);
                return Numeric(a + " + ? = " + c, c - a, "Từ " + a + ", đếm thêm bao nhiêu để tới " + c + "? Hoặc tính " + c + " - " + a + ".");
            }
            if (form == 1)
            {
                int b = r.Next(2, 12), c = r.Next(b + 2, 21);
                return Numeric("? + " + b + " = " + c, c - b, "Lấy " + c + " bớt " + b + " để tìm số còn thiếu.");
            }
            if (form == 2)
            {
                int c = r.Next(10, 21), res = r.Next(2, c - 1);
                return Numeric(c + " - ? = " + res, c - res, "Từ " + res + " tới " + c + " cách nhau bao nhiêu?");
            }
            int b2 = r.Next(2, 10), res2 = r.Next(2, 11);
            return Numeric("? - " + b2 + " = " + res2, res2 + b2, "Thêm lại " + b2 + " vào " + res2 + " để tìm số ban đầu.");
        }

        private static Draft Level5(Random r)
        {
            if (r.Next(2) == 0)
            {
                int ua = r.Next(2, 10), ub = r.Next(11 - ua, 10);        // units carry
                int ta = r.Next(1, 7), tb = r.Next(1, 8 - ta);           // sum stays below 100
                int a = ta * 10 + ua, b = tb * 10 + ub;
                return Numeric(a + " + " + b + " = ?", a + b,
                    "Cộng hàng đơn vị trước: " + ua + " + " + ub + " = " + (ua + ub) + ", viết " + (ua + ub - 10) + " nhớ 1 sang hàng chục.",
                    a + b - 10, a + b + 10);
            }
            int ux = r.Next(0, 8), uy = r.Next(ux + 1, 10);              // units borrow
            int tx = r.Next(3, 10), ty = r.Next(1, tx - 1);
            int x = tx * 10 + ux, y = ty * 10 + uy;
            return Numeric(x + " - " + y + " = ?", x - y,
                ux + " không trừ được " + uy + ": mượn 1 chục thành " + (ux + 10) + " - " + uy + ", rồi hàng chục bớt thêm 1.",
                x - y + 10, x - y - 10);
        }

        private static Draft Level6(Random r)
        {
            int a = r.Next(2, 6), b = r.Next(2, 11);
            if (r.Next(2) == 0)
                return Numeric(a + " × " + b + " = ?", a * b,
                    a + " × " + b + " nghĩa là " + b + " được lấy " + a + " lần. Nhớ lại bảng nhân " + a + ".",
                    a * b - a, a * b + a, a * (b + 1) - 1);
            int p = a * b;
            return Numeric(p + " : " + a + " = ?", b,
                "Nhớ bảng nhân " + a + ": " + a + " nhân mấy thì được " + p + "?",
                b + 1, b - 1, b + 2);
        }

        private static Draft Level7(Random r)
        {
            int a = r.Next(6, 10), b = r.Next(2, 11);
            int p = a * b;
            int form = r.Next(3);
            if (form == 0)
                return Numeric(a + " × " + b + " = ?", p,
                    "Bảng nhân " + a + ": " + a + " × " + (b - 1) + " = " + (a * (b - 1)) + ", thêm " + a + " nữa.",
                    p - a, p + a, p - b);
            if (form == 1)
                return Numeric(p + " : " + a + " = ?", b,
                    a + " nhân mấy bằng " + p + "? Dùng bảng nhân " + a + ".",
                    b + 1, b - 1, a);
            return Numeric("? × " + a + " = " + p, b,
                "Tìm thừa số: lấy " + p + " chia cho " + a + ".",
                b + 1, b - 1, p - a);
        }

        private static Draft Level8(Random r)
        {
            int form = r.Next(3);
            if (form == 0)
            {
                int a = r.Next(12, 100), b = r.Next(2, 10);
                if (a * b > 999) a = 999 / b;
                return Numeric(a + " × " + b + " = ?", a * b,
                    "Nhân hàng đơn vị trước, rồi hàng chục: " + (a % 10) + " × " + b + " và " + (a / 10 * 10) + " × " + b + ".",
                    a * b - b, a * b + b, a * b + 10);
            }
            if (form == 1)
            {
                int q = r.Next(12, 100), b = r.Next(2, 10);
                return Numeric((q * b) + " : " + b + " = ?", q,
                    "Chia từ hàng cao nhất: thử nhân ngược " + b + " × ? = " + (q * b) + ".",
                    q + 1, q - 1, q + 10);
            }
            int x = r.Next(125, 700), y = r.Next(105, 999 - x);
            if (r.Next(2) == 0)
                return Numeric(x + " + " + y + " = ?", x + y,
                    "Đặt tính thẳng cột: cộng đơn vị, chục, trăm và nhớ khi tổng từ 10 trở lên.",
                    x + y - 10, x + y + 100, x + y - 1);
            int big = x + y;
            return Numeric(big + " - " + y + " = ?", x,
                "Đặt tính thẳng cột, trừ từ hàng đơn vị; mượn 1 khi số trên nhỏ hơn số dưới.",
                x + 10, x - 100, x + 1);
        }

        private static Draft Level9(Random r)
        {
            int form = r.Next(5);
            if (form == 0)
            {
                int a = r.Next(2, 20), b = r.Next(2, 10), c = r.Next(2, 10);
                return Numeric(a + " + " + b + " × " + c + " = ?", a + b * c,
                    "Nhân trước, cộng sau: " + b + " × " + c + " = " + (b * c) + ".", (a + b) * c);
            }
            if (form == 1)
            {
                int a = r.Next(3, 10), b = r.Next(3, 10), c = r.Next(1, a * b);
                return Numeric(a + " × " + b + " - " + c + " = ?", a * b - c,
                    "Nhân trước: " + a + " × " + b + " = " + (a * b) + ", rồi trừ " + c + ".", a * (b - c) >= 0 ? a * (b - c) : a * b + c);
            }
            if (form == 2)
            {
                int a = r.Next(2, 12), b = r.Next(2, 12), c = r.Next(2, 6);
                return Numeric("(" + a + " + " + b + ") × " + c + " = ?", (a + b) * c,
                    "Tính trong ngoặc trước: " + a + " + " + b + " = " + (a + b) + ".", a + b * c);
            }
            if (form == 3)
            {
                int c = r.Next(2, 6), q = r.Next(2, 10), b = r.Next(1, 10);
                int a = q * c + b;
                return Numeric("(" + a + " - " + b + ") : " + c + " = ?", q,
                    "Tính trong ngoặc trước: " + a + " - " + b + " = " + (a - b) + ", rồi chia " + c + ".", q + 1, q - 1);
            }
            int m = r.Next(2, 8), n = r.Next(2, 8), o = r.Next(2, 8), p = r.Next(2, 8);
            return Numeric(m + " × " + n + " + " + o + " × " + p + " = ?", m * n + o * p,
                "Tính hai phép nhân trước: " + (m * n) + " và " + (o * p) + ", rồi cộng lại.", (m * n + o) * p);
        }

        private static Draft Level10(Random r)
        {
            int form = r.Next(3);
            if (form == 0) return Fraction(r);
            if (form == 1)
            {
                int[] percents = { 10, 20, 25, 50, 75 };
                int pct = percents[r.Next(percents.Length)];
                int unit = 100 / Gcd(pct, 100);
                int whole = unit * r.Next(2, 13);
                return Numeric(pct + "% của " + whole + " = ?", whole * pct / 100,
                    pct + "% nghĩa là " + pct + " phần trăm: lấy " + whole + " chia 100 rồi nhân " + pct + ".",
                    whole * pct / 10, whole - whole * pct / 100);
            }
            int k = r.Next(2, 10), x = r.Next(2, 13), c = r.Next(1, 20);
            return Numeric(k + " × x + " + c + " = " + (k * x + c) + ".  x = ?", x,
                "Bớt " + c + " ở cả hai vế: " + k + " × x = " + (k * x) + ", rồi chia cho " + k + ".",
                x + 1, x - 1, k * x);
        }

        private static Draft Fraction(Random r)
        {
            int[] dens = { 2, 3, 4, 5, 6, 8, 10 };
            int den = dens[r.Next(dens.Length)];
            int a = r.Next(1, den), b = r.Next(1, den);
            bool sameDen = r.Next(2) == 0 || den == 2;
            var d = new Draft();
            if (sameDen)
            {
                if (a + b > den) b = Math.Max(1, den - a);
                d.Prompt = a + "/" + den + " + " + b + "/" + den + " = ?";
                d.Answer = Simplify(a + b, den);
                d.Hint = "Cùng mẫu số: giữ mẫu " + den + ", cộng hai tử số " + a + " + " + b + ", rồi rút gọn nếu được.";
                d.Distractors.Add(Simplify(a + b, den * 2));
                d.Distractors.Add((a + b) + "/" + (den + den));
                d.Distractors.Add(Simplify(a + b + 1, den));
                d.Distractors.Add(Simplify(Math.Max(1, a + b - 1), den));
            }
            else
            {
                int den2 = den * 2;
                if (a >= den) a = den - 1;
                int b2 = r.Next(1, den2 - 2 * a > 1 ? den2 - 2 * a : 2);
                d.Prompt = a + "/" + den + " + " + b2 + "/" + den2 + " = ?";
                d.Answer = Simplify(2 * a + b2, den2);
                d.Hint = "Quy đồng mẫu số: " + a + "/" + den + " = " + (2 * a) + "/" + den2 + ", rồi cộng tử số.";
                d.Distractors.Add((a + b2) + "/" + (den + den2));
                d.Distractors.Add(Simplify(a + b2, den2));
                d.Distractors.Add(Simplify(2 * a + b2 + 1, den2));
                d.Distractors.Add(Simplify(2 * a + b2 + 2, den2));
            }
            return d;
        }

        public static string Simplify(int num, int den)
        {
            int g = Gcd(num, den);
            num /= g; den /= g;
            return den == 1 ? num.ToString() : num + "/" + den;
        }

        private static int Gcd(int a, int b)
        {
            a = Math.Abs(a); b = Math.Abs(b);
            while (b != 0) { int t = a % b; a = b; b = t; }
            return a == 0 ? 1 : a;
        }
    }

    // Avoids repeating a prompt within one round.
    public sealed class QuestionDeck
    {
        private readonly Random rng;
        private readonly HashSet<string> used = new HashSet<string>();

        public QuestionDeck(int seed) { rng = new Random(seed); }

        public Random Rng { get { return rng; } }

        public void Reset() { used.Clear(); }

        public Question Next(int difficulty, int optionCount)
        {
            Question q = null;
            for (int attempt = 0; attempt < 30; attempt++)
            {
                q = QuestionBank.Generate(difficulty, rng, optionCount);
                if (used.Add(q.Prompt)) return q;
            }
            return q;
        }
    }
}
