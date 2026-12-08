using System;
using System.Collections.Generic;

namespace KnowledgeIsland
{
    // The bag: how many of each support item the player owns. Counts only go down through Consume,
    // which gameplay calls once an item's effect has really happened.
    public static class InventoryManager
    {
        public static event Action Changed;
        public static event Action<ItemData, int> ItemReceived;   // item, quantity (shop "receive" animation)

        public static int Count(string id) => SaveData.ItemCount(id);
        public static int Count(ItemData item) => item == null ? 0 : SaveData.ItemCount(item.id);

        public static List<ItemData> OwnedItems()
        {
            var list = new List<ItemData>();
            foreach (var item in ItemDatabase.Current.items)
                if (item != null && Count(item) > 0) list.Add(item);
            return list;
        }

        public static bool IsEmpty => OwnedItems().Count == 0;

        // Returns false (and changes nothing) when there is none left.
        public static bool Consume(ItemData item)
        {
            if (item == null) return false;
            int have = Count(item);
            if (have <= 0) return false;
            SaveData.SetItemCount(item.id, have - 1);
            SaveData.QueueOp("use", 1, item.id, 0);
            SaveData.CommitEconomy();
            Changed?.Invoke();
            return true;
        }

        internal static void Received(ItemData item, int quantity)
        {
            Changed?.Invoke();
            ItemReceived?.Invoke(item, quantity);
        }

        internal static void RaiseChanged() => Changed?.Invoke();
    }
}
