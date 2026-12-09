using System.Text.RegularExpressions;

namespace KnowledgeIsland.ProgressApi;

// Field names match the Unity client's JsonUtility classes (CloudModels.cs) exactly.
public sealed class ProgressState
{
    public const int Stages = 6;
    public static readonly string[] CreatureIds = { "crocodile", "spider", "chimpanzee", "queen_ant", "vulture" };
    private static readonly Regex BadgePattern = new Regex("^[a-z0-9_]{1,40}$");

    public int[] stars { get; set; } = new int[Stages];
    public int[] bestScore { get; set; } = new int[Stages];
    public int[] checkpoints { get; set; } = new int[Stages];
    public long correct { get; set; }
    public long wrong { get; set; }
    public long drawings { get; set; }
    // Museum drawings the machine accepted: guessed the creature the child chose to draw (match) or another one (miss).
    public long aiMatch { get; set; }
    public long aiMiss { get; set; }
    public List<string> creatures { get; set; } = new List<string>();
    public List<string> badges { get; set; } = new List<string>();
    public int unlockedStages { get; set; } = 1;

    // Shop economy (v1). Gold and bag contents only change through ops (see Economy.cs), never via the snapshot.
    public int economy { get; set; } = Economy.Version;
    public long gold { get; set; }
    public long goldEarned { get; set; }
    public List<ItemStack> items { get; set; } = new List<ItemStack>();
    public List<string> skins { get; set; } = new List<string> { Economy.DefaultSkin };
    // null when a client did not send it (older app versions): then the stored choice is kept. Normalize() fills the default.
    public string equippedSkin { get; set; }
    public List<string> claimed { get; set; } = new List<string>();

    public void Normalize()
    {
        stars = Fix(stars, 0, 3);
        bestScore = Fix(bestScore, 0, 1_000_000);
        checkpoints = Fix(checkpoints, 0, 1000);
        creatures = (creatures ?? new List<string>()).Where(c => CreatureIds.Contains(c)).Distinct().OrderBy(c => Array.IndexOf(CreatureIds, c)).ToList();
        badges = (badges ?? new List<string>()).Where(b => b != null && BadgePattern.IsMatch(b)).Distinct().OrderBy(b => b, StringComparer.Ordinal).Take(64).ToList();
        correct = Math.Max(0, correct); wrong = Math.Max(0, wrong); drawings = Math.Max(0, drawings);
        aiMatch = Math.Max(0, aiMatch); aiMiss = Math.Max(0, aiMiss);
        // Same rule as ProgressRules.IsUnlocked in the game: stage n opens once stage n-1 has a star.
        int open = 1;
        for (int i = 1; i < Stages; i++) if (stars[i] > 0 || stars[i - 1] > 0) open = i + 1;
        unlockedStages = open;
        Economy.Normalize(this);
    }

    private static int[] Fix(int[] values, int min, int max)
    {
        var result = new int[Stages];
        for (int i = 0; i < Stages && values != null && i < values.Length; i++) result[i] = Math.Clamp(values[i], min, max);
        return result;
    }

    // Conflict rule 1: progress only ever grows. Best values take the maximum, collections take the union.
    // Merging is commutative and idempotent, so two devices can sync in any order without losing anything.
    public bool MergeSnapshot(ProgressState s)
    {
        if (s == null) return false;
        string wantedSkin = s.equippedSkin;   // read before Normalize (which fills in the default)
        s.Normalize();
        bool changed = false;
        // The skin the player chose last: the client only sends it after changing it on that device.
        if (!string.IsNullOrEmpty(wantedSkin) && wantedSkin != equippedSkin && skins.Contains(wantedSkin)) { equippedSkin = wantedSkin; changed = true; }
        for (int i = 0; i < Stages; i++)
        {
            if (s.stars[i] > stars[i]) { stars[i] = s.stars[i]; changed = true; }
            if (s.bestScore[i] > bestScore[i]) { bestScore[i] = s.bestScore[i]; changed = true; }
            if (s.checkpoints[i] > checkpoints[i]) { checkpoints[i] = s.checkpoints[i]; changed = true; }
        }
        foreach (var c in s.creatures) if (!creatures.Contains(c)) { creatures.Add(c); changed = true; }
        foreach (var b in s.badges) if (!badges.Contains(b)) { badges.Add(b); changed = true; }
        Normalize();
        return changed;
    }

    // Conflict rule 2: counters (correct/wrong answers, drawings) are additive events with unique ids;
    // the server applies each id once (table applied_ops), so a retried request never counts twice.
    public bool ApplyCounter(string key, int delta)
    {
        if (delta <= 0 || delta > 1000) return false;
        switch (key)
        {
            case "correct": correct += delta; return true;
            case "wrong": wrong += delta; return true;
            case "drawings": drawings += delta; return true;
            case "ai_match": aiMatch += delta; return true;
            case "ai_miss": aiMiss += delta; return true;
            default: return false;
        }
    }
}

public sealed class CounterOp
{
    public string id { get; set; }
    public string key { get; set; }
    public int delta { get; set; }
    public string item { get; set; }   // shop ops: item or "skin:<id>"; gold ops: reward id
    public int cost { get; set; }      // buy ops: total gold, checked against the server price list
}

public sealed class ItemStack
{
    public string id { get; set; }
    public int count { get; set; }
}

public sealed class SyncRequest
{
    public string deviceId { get; set; }
    public ProgressState snapshot { get; set; }
    public List<CounterOp> ops { get; set; } = new List<CounterOp>();
}

public sealed class SyncResponse
{
    public ProgressState state { get; set; }
    public long revision { get; set; }
    public List<string> acknowledged { get; set; } = new List<string>();
    public int duplicates { get; set; }
    public List<string> rejected { get; set; } = new List<string>();   // ops refused (e.g. not enough gold on the server)
    public string serverTime { get; set; }
    public string updatedAt { get; set; }   // GET /api/progress: when the server copy last changed
}

public sealed class AuthRequest
{
    public string username { get; set; }
    public string password { get; set; }
    public string displayName { get; set; }
}

public sealed class AuthResponse
{
    public string token { get; set; }
    public string username { get; set; }
    public string displayName { get; set; }
    public string expires { get; set; }
}

public sealed class ErrorResponse
{
    public string error { get; set; }
    public string message { get; set; }
    public ErrorResponse(string error, string message) { this.error = error; this.message = message; }
}

public sealed class AiStats
{
    public long requests { get; set; }      // drawings sent to the recognizer (all players)
    public long recognized { get; set; }    // the model ran (not empty / too small)
    public long accepted { get; set; }      // confidence above the threshold
    public double averageMs { get; set; }   // average processing time seen by the backend
}
