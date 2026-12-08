using System.IO;
using UnityEditor;
using UnityEngine;

namespace KnowledgeIsland.Editor
{
    // Menu "Knowledge Island/Create Shop Data": writes the shop ScriptableObjects from the defaults in
    // ItemDatabase.cs into Assets/KnowledgeIsland/Resources/Shop (Economy, Items/*, Skins/*, ItemDatabase).
    // Existing assets are kept (so tuned prices are never overwritten); missing ones are added.
    public static class ShopSetup
    {
        private const string Root = "Assets/KnowledgeIsland/Resources/Shop";

        [MenuItem("Knowledge Island/Create Shop Data")]
        public static void CreateShopData() => Debug.Log(Run());

        public static string Run()
        {
            Directory.CreateDirectory(Root + "/Items");
            Directory.CreateDirectory(Root + "/Skins");
            AssetDatabase.Refresh();
            int created = 0;

            var economy = AssetDatabase.LoadAssetAtPath<EconomyConfig>(Root + "/Economy.asset");
            if (economy == null)
            {
                economy = ScriptableObject.CreateInstance<EconomyConfig>();
                AssetDatabase.CreateAsset(economy, Root + "/Economy.asset");
                created++;
            }

            string dbPath = Root + "/ItemDatabase.asset";
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(dbPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<ItemDatabase>();
                AssetDatabase.CreateAsset(db, dbPath);
                created++;
            }
            db.economy = economy;

            db.items.RemoveAll(i => i == null);
            foreach (var item in ItemDatabase.DefaultItems())
            {
                string path = Root + "/Items/" + item.id + ".asset";
                var asset = AssetDatabase.LoadAssetAtPath<ItemData>(path);
                if (asset == null) { AssetDatabase.CreateAsset(item, path); asset = item; created++; }
                if (!db.items.Contains(asset)) db.items.Add(asset);
            }
            db.skins.RemoveAll(s => s == null);
            foreach (var skin in ItemDatabase.DefaultSkins())
            {
                string path = Root + "/Skins/" + skin.id + ".asset";
                var asset = AssetDatabase.LoadAssetAtPath<SkinData>(path);
                if (asset == null) { AssetDatabase.CreateAsset(skin, path); asset = skin; created++; }
                if (!db.skins.Contains(asset)) db.skins.Add(asset);
            }
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            return "Shop data: " + created + " asset(s) created, " + db.items.Count + " items, " + db.skins.Count + " skins in " + dbPath;
        }
    }
}
