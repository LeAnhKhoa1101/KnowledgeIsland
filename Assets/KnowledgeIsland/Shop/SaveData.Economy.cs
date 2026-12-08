using System;
using System.Collections.Generic;
using UnityEngine;

namespace KnowledgeIsland
{
    // Shop part of the local save (the "SaveManager"): gold, bag, outfits, one-time rewards.
    // Every change is written to PlayerPrefs at once (works offline) AND queued as an op with a unique id
    // for CloudSync, exactly like the answer counters. The server applies each op once and in order, so
    // syncing again, retrying after a network error or loading on another device never duplicates gold
    // or items. ApplyServer then sets: local = server totals + ops still waiting on this device.
    public static partial class SaveData
    {
        // ------------------------------------------------------------ gold

        public static long Gold => ReadLong("Gold");
        public static long GoldEarned => ReadLong("GoldEarned");

        // earned = false for gold given back (refunds), which is not counted as gold earned by playing.
        internal static void AddGoldLocal(long delta, bool earned = true)
        {
            WriteLong("Gold", EconomyRules.AddGold(Gold, delta));
            if (delta > 0 && earned) WriteLong("GoldEarned", GoldEarned + delta);
        }

        // ------------------------------------------------------------ items

        public static int ItemCount(string id)
        {
            foreach (var stack in LoadItems()) if (stack.id == id) return Mathf.Max(0, stack.count);
            return 0;
        }

        internal static List<ItemStack> LoadItems()
        {
            string json = PlayerPrefs.GetString(P + "Items", "");
            if (string.IsNullOrEmpty(json)) return new List<ItemStack>();
            try { return JsonUtility.FromJson<ItemList>(json)?.items ?? new List<ItemStack>(); }
            catch { return new List<ItemStack>(); }
        }

        internal static void SetItemCount(string id, int count)
        {
            var list = LoadItems();
            list.RemoveAll(s => s.id == id);
            if (count > 0) list.Add(new ItemStack { id = id, count = Mathf.Min(EconomyRules.MaxStack, count) });
            PlayerPrefs.SetString(P + "Items", JsonUtility.ToJson(new ItemList { items = list }));
        }

        // ------------------------------------------------------------ outfits

        public const string DefaultSkin = "explorer";

        public static List<string> Skins()
        {
            var list = LoadList("Skins");
            if (!list.Contains(DefaultSkin)) list.Insert(0, DefaultSkin);
            return list;
        }

        public static bool OwnsSkin(string id) => id == DefaultSkin || LoadList("Skins").Contains(id);

        internal static void AddSkinLocal(string id) => AddToListSilently("Skins", id);

        public static string EquippedSkin
        {
            get
            {
                string id = PlayerPrefs.GetString(P + "Skin", DefaultSkin);
                return OwnsSkin(id) ? id : DefaultSkin;
            }
        }

        // Equipping is a choice, not a counter: the snapshot carries it, but only after a change on this
        // device (SkinDirty), so a fresh install never overwrites the outfit saved in the cloud.
        internal static void SetEquippedSkin(string id)
        {
            PlayerPrefs.SetString(P + "Skin", id);
            PlayerPrefs.SetInt(P + "SkinDirty", 1);
            Save();
        }

        private static bool SkinDirty => PlayerPrefs.GetInt(P + "SkinDirty", 0) == 1;

        // ------------------------------------------------------------ one-time rewards

        public static bool HasClaimed(string rewardId) => LoadList("Claimed").Contains(rewardId);
        internal static bool ClaimLocal(string rewardId) => AddToListSilently2("Claimed", rewardId);

        private static bool AddToListSilently2(string key, string value)
        {
            var list = LoadList(key);
            if (list.Contains(value)) return false;
            list.Add(value);
            PlayerPrefs.SetString(P + key, JsonUtility.ToJson(new StringList { items = list }));
            return true;
        }

        // The shop introduction popup (after the first won stage) is shown once per install.
        public static bool ShopIntroSeen
        {
            get => PlayerPrefs.GetInt(P + "ShopIntro", 0) == 1;
            set { PlayerPrefs.SetInt(P + "ShopIntro", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        internal static bool EconomyMigrated
        {
            get => PlayerPrefs.GetInt(P + "EconomyV1", 0) == 1;
            set => PlayerPrefs.SetInt(P + "EconomyV1", value ? 1 : 0);
        }

        // ------------------------------------------------------------ op queue

        public static bool IsEconomyOp(string key) => key == "gold" || key == "buy" || key == "use" || key == "refund";

        // Queues a shop op. Plain gold rewards and item uses merge into one waiting op (fewer requests);
        // purchases and one-time rewards always keep their own id.
        internal static void QueueOp(string key, int delta, string item, int cost)
        {
            if (delta <= 0) return;
            var pending = LoadPending();
            bool mergeable = (key == "gold" && string.IsNullOrEmpty(item)) || key == "use";
            CounterOp open = mergeable
                ? pending.ops.Find(o => o.key == key && (o.item ?? "") == (item ?? "") && !InFlight.Contains(o.id) && o.delta + delta <= 1000)
                : null;
            if (open != null) open.delta += delta;
            else pending.ops.Add(new CounterOp { id = Guid.NewGuid().ToString("N"), key = key, delta = delta, item = item ?? "", cost = cost });
            SavePending(pending);
        }

        // Whether the server we sync with understands shop ops (an older server would drop them).
        internal static bool ServerEconomyFor(string server) => PlayerPrefs.GetString(P + "ServerEconomy", "") == server;
        internal static void MarkServerEconomy(string server) => PlayerPrefs.SetString(P + "ServerEconomy", server ?? "");

        internal static void CommitEconomy() => Save();

        // ------------------------------------------------------------ sync hooks (called from SaveData.cs)

        private static void FillEconomySnapshot(ProgressSnapshot s)
        {
            s.equippedSkin = SkinDirty ? EquippedSkin : "";
        }

        private static void ApplyServerEconomy(ProgressSnapshot s)
        {
            if (s.economy < 1) return;   // older server: keep everything local, ops stay queued
            long gold = s.gold;
            var items = new Dictionary<string, int>();
            if (s.items != null) foreach (var stack in s.items) if (!string.IsNullOrEmpty(stack.id)) items[stack.id] = stack.count;
            var skins = new List<string>();
            if (s.skins != null) skins.AddRange(s.skins);
            var claimed = new List<string>();
            if (s.claimed != null) claimed.AddRange(s.claimed);
            // Ops not yet confirmed by the server still count on this device.
            foreach (var op in LoadPending().ops)
            {
                string item = op.item ?? "";
                switch (op.key)
                {
                    case "gold":
                        if (item.StartsWith("first:"))
                        {
                            if (claimed.Contains(item)) break;
                            claimed.Add(item);
                        }
                        gold += op.delta;
                        break;
                    case "buy":
                        gold -= op.cost;
                        if (item.StartsWith("skin:")) { if (!skins.Contains(item.Substring(5))) skins.Add(item.Substring(5)); }
                        else items[item] = (items.TryGetValue(item, out int have) ? have : 0) + op.delta;
                        break;
                    case "use":
                        items[item] = Mathf.Max(0, (items.TryGetValue(item, out int left) ? left : 0) - op.delta);
                        break;
                    case "refund":   // retired item: every piece the server still counts is paid back (cost = price per piece)
                        int owned = items.TryGetValue(item, out int n) ? n : 0;
                        gold += (long)owned * op.cost;
                        items[item] = 0;
                        break;
                }
            }
            WriteLong("Gold", Math.Max(0, gold));
            WriteLong("GoldEarned", Math.Max(GoldEarned, s.goldEarned));
            var list = new List<ItemStack>();
            foreach (var pair in items) if (pair.Value > 0) list.Add(new ItemStack { id = pair.Key, count = Mathf.Min(EconomyRules.MaxStack, pair.Value) });
            PlayerPrefs.SetString(P + "Items", JsonUtility.ToJson(new ItemList { items = list }));
            if (!skins.Contains(DefaultSkin)) skins.Insert(0, DefaultSkin);
            PlayerPrefs.SetString(P + "Skins", JsonUtility.ToJson(new StringList { items = skins }));
            PlayerPrefs.SetString(P + "Claimed", JsonUtility.ToJson(new StringList { items = claimed }));
            // Outfit: the server's choice wins unless this device changed it since the last sync.
            if (SkinDirty)
            {
                if (s.equippedSkin == PlayerPrefs.GetString(P + "Skin", DefaultSkin)) PlayerPrefs.SetInt(P + "SkinDirty", 0);
            }
            else if (!string.IsNullOrEmpty(s.equippedSkin) && skins.Contains(s.equippedSkin)) PlayerPrefs.SetString(P + "Skin", s.equippedSkin);
        }

        private static void ResetEconomy()
        {
            foreach (var key in new[] { "Gold", "GoldEarned", "Items", "Skins", "Skin", "SkinDirty", "Claimed", "EconomyV1", "ShopIntro" })
                PlayerPrefs.DeleteKey(P + key);
        }

        [Serializable]
        private sealed class ItemList
        {
            public List<ItemStack> items = new List<ItemStack>();
        }
    }
}
