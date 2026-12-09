using System;
using System.Collections.Generic;
using UnityEngine;

namespace KnowledgeIsland
{
    // Local progress shared by every scene (PlayerPrefs, keys "KnowledgeIsland.V2.*").
    // Works fully offline; CloudSync uploads it when a profile is signed in.
    //   - best values (stars, best score, boss checkpoint), creatures and badges only grow
    //   - counters (correct / wrong answers, recognised drawings) are also queued as ops with
    //     unique ids, so the server can apply each exactly once
    public static partial class SaveData
    {
        public const int Stages = ProgressRules.StageCount;
        public static readonly string[] CreatureIds = { "crocodile", "spider", "chimpanzee", "queen_ant", "vulture" };
        private const string P = "KnowledgeIsland.V2.";

        public static event Action Changed;

        // ------------------------------------------------------------ stars, scores, checkpoints

        public static int Stars(int stage) => Mathf.Clamp(PlayerPrefs.GetInt(P + "Stars" + stage, 0), 0, 3);

        public static int[] BestStars()
        {
            var values = new int[Stages];
            for (int i = 0; i < Stages; i++) values[i] = Stars(i);
            return values;
        }

        public static void SetStars(int stage, int stars)
        {
            if (stars <= Stars(stage)) return;
            PlayerPrefs.SetInt(P + "Stars" + stage, Mathf.Clamp(stars, 0, 3));
            Save();
        }

        public static int BestScore(int stage) => Mathf.Max(0, PlayerPrefs.GetInt(P + "BestScore" + stage, 0));

        // Returns true when this is a new best.
        public static bool RecordScore(int stage, int score)
        {
            if (score <= BestScore(stage)) return false;
            PlayerPrefs.SetInt(P + "BestScore" + stage, score);
            Save();
            return true;
        }

        // Boss checkpoint: first-try count + 1 (0 = learning phase not yet passed).
        public static int Checkpoint(int stage) => PlayerPrefs.GetInt(P + "Checkpoint" + stage, 0);

        public static void SaveCheckpoint(int stage, int value)
        {
            if (value <= Checkpoint(stage)) { PlayerPrefs.Save(); return; }
            PlayerPrefs.SetInt(P + "Checkpoint" + stage, value);
            Save();
        }

        // ------------------------------------------------------------ counters

        public static long Correct => ReadLong("Correct");
        public static long Wrong => ReadLong("Wrong");
        public static long Drawings => ReadLong("Drawings");
        public static long AiMatch => ReadLong("AiMatch");
        public static long AiMiss => ReadLong("AiMiss");

        private static long ReadLong(string key) => long.TryParse(PlayerPrefs.GetString(P + key, "0"), out var v) ? v : 0;
        private static void WriteLong(string key, long v) => PlayerPrefs.SetString(P + key, v.ToString());

        private static string CounterField(string key) => key switch
        {
            "correct" => "Correct", "wrong" => "Wrong", "drawings" => "Drawings", "ai_match" => "AiMatch", "ai_miss" => "AiMiss", _ => null,
        };

        public static void AddCounter(string key, int delta = 1)
        {
            if (delta <= 0) return;
            string field = CounterField(key);
            if (field == null) return;
            WriteLong(field, ReadLong(field) + delta);
            var pending = LoadPending();
            // Merge into an op that has not been sent yet; ops already in flight keep their id and size.
            var open = pending.ops.Find(o => o.key == key && !InFlight.Contains(o.id) && o.delta + delta <= 1000);
            if (open != null) open.delta += delta;
            else pending.ops.Add(new CounterOp { id = Guid.NewGuid().ToString("N"), key = key, delta = delta });
            SavePending(pending);
            Save();
        }

        // ------------------------------------------------------------ creatures & badges

        public static List<string> Creatures() => LoadList("Creatures");
        public static List<string> Badges() => LoadList("Badges");

        // A creature opens when its boss is beaten (stage i, i < 5). Older saves: a star on the stage counts.
        public static bool IsCreatureUnlocked(int index) =>
            index >= 0 && index < CreatureIds.Length && (Creatures().Contains(CreatureIds[index]) || Stars(index) > 0);

        public static bool UnlockCreature(int index)
        {
            if (index < 0 || index >= CreatureIds.Length) return false;
            return AddToList("Creatures", CreatureIds[index]);
        }

        public static bool HasBadge(string id) => Badges().Contains(id);
        public static bool AddBadge(string id) => AddToList("Badges", id);

        internal static List<string> LoadList(string key)
        {
            string json = PlayerPrefs.GetString(P + key, "");
            if (string.IsNullOrEmpty(json)) return new List<string>();
            try { return JsonUtility.FromJson<StringList>(json)?.items ?? new List<string>(); }
            catch { return new List<string>(); }
        }

        private static bool AddToList(string key, string value)
        {
            var list = LoadList(key);
            if (list.Contains(value)) return false;
            list.Add(value);
            PlayerPrefs.SetString(P + key, JsonUtility.ToJson(new StringList { items = list }));
            Save();
            return true;
        }

        // ------------------------------------------------------------ sync support

        internal static readonly HashSet<string> InFlight = new HashSet<string>();

        public static string DeviceId
        {
            get
            {
                string id = PlayerPrefs.GetString(P + "DeviceId", "");
                if (string.IsNullOrEmpty(id)) { id = Guid.NewGuid().ToString("N"); PlayerPrefs.SetString(P + "DeviceId", id); PlayerPrefs.Save(); }
                return id;
            }
        }

        // Username whose cloud data this device holds ("" = guest progress, not yet linked to a profile).
        public static string Owner
        {
            get => PlayerPrefs.GetString(P + "Owner", "");
            set { PlayerPrefs.SetString(P + "Owner", value ?? ""); PlayerPrefs.Save(); }
        }

        public static int PendingCount => LoadPending().ops.Count;

        internal static List<CounterOp> PendingOps() => LoadPending().ops;

        internal static PendingOps LoadPending()
        {
            string json = PlayerPrefs.GetString(P + "PendingOps", "");
            if (string.IsNullOrEmpty(json)) return new PendingOps();
            try { return JsonUtility.FromJson<PendingOps>(json) ?? new PendingOps(); }
            catch { return new PendingOps(); }
        }

        internal static void SavePending(PendingOps p) => PlayerPrefs.SetString(P + "PendingOps", JsonUtility.ToJson(p));

        internal static void Acknowledge(IEnumerable<string> ids)
        {
            if (ids == null) return;
            var done = new HashSet<string>(ids);
            var pending = LoadPending();
            pending.ops.RemoveAll(o => done.Contains(o.id));
            SavePending(pending);
            PlayerPrefs.Save();
        }

        public static ProgressSnapshot Snapshot()
        {
            var s = new ProgressSnapshot();
            for (int i = 0; i < Stages; i++) { s.stars[i] = Stars(i); s.bestScore[i] = BestScore(i); s.checkpoints[i] = Checkpoint(i); }
            s.correct = Correct; s.wrong = Wrong; s.drawings = Drawings; s.aiMatch = AiMatch; s.aiMiss = AiMiss;
            s.creatures = Creatures();
            for (int i = 0; i < CreatureIds.Length; i++) if (IsCreatureUnlocked(i) && !s.creatures.Contains(CreatureIds[i])) s.creatures.Add(CreatureIds[i]);
            s.badges = Badges();
            FillEconomySnapshot(s);
            return s;
        }

        // Applies the merged server state. Best values: max; sets: union; counters: the server total
        // plus whatever this device still has queued (not yet acknowledged).
        public static void ApplyServer(ProgressSnapshot s)
        {
            if (s == null) return;
            for (int i = 0; i < Stages; i++)
            {
                if (s.stars != null && i < s.stars.Length && s.stars[i] > Stars(i)) PlayerPrefs.SetInt(P + "Stars" + i, Mathf.Clamp(s.stars[i], 0, 3));
                if (s.bestScore != null && i < s.bestScore.Length && s.bestScore[i] > BestScore(i)) PlayerPrefs.SetInt(P + "BestScore" + i, s.bestScore[i]);
                if (s.checkpoints != null && i < s.checkpoints.Length && s.checkpoints[i] > Checkpoint(i)) PlayerPrefs.SetInt(P + "Checkpoint" + i, s.checkpoints[i]);
            }
            long pc = 0, pw = 0, pd = 0, pm = 0, px = 0;
            foreach (var op in LoadPending().ops)
            {
                switch (op.key)
                {
                    case "correct": pc += op.delta; break;
                    case "wrong": pw += op.delta; break;
                    case "drawings": pd += op.delta; break;
                    case "ai_match": pm += op.delta; break;
                    case "ai_miss": px += op.delta; break;
                }
            }
            WriteLong("Correct", s.correct + pc);
            WriteLong("Wrong", s.wrong + pw);
            WriteLong("Drawings", s.drawings + pd);
            WriteLong("AiMatch", s.aiMatch + pm);
            WriteLong("AiMiss", s.aiMiss + px);
            if (s.creatures != null) foreach (var c in s.creatures) if (Array.IndexOf(CreatureIds, c) >= 0) AddToListSilently("Creatures", c);
            if (s.badges != null) foreach (var b in s.badges) AddToListSilently("Badges", b);
            ApplyServerEconomy(s);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        private static void AddToListSilently(string key, string value)
        {
            var list = LoadList(key);
            if (list.Contains(value)) return;
            list.Add(value);
            PlayerPrefs.SetString(P + key, JsonUtility.ToJson(new StringList { items = list }));
        }

        // Used when a different profile signs in on this device: its progress replaces the local one.
        public static void ResetLocalProgress()
        {
            for (int i = 0; i < Stages; i++)
            {
                PlayerPrefs.DeleteKey(P + "Stars" + i);
                PlayerPrefs.DeleteKey(P + "BestScore" + i);
                PlayerPrefs.DeleteKey(P + "Checkpoint" + i);
            }
            foreach (var key in new[] { "Correct", "Wrong", "Drawings", "AiMatch", "AiMiss", "Creatures", "Badges", "PendingOps" }) PlayerPrefs.DeleteKey(P + key);
            ResetEconomy();
            InFlight.Clear();
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        private static void Save()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
