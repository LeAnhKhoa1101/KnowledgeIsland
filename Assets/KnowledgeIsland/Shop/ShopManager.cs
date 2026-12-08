using UnityEngine;

namespace KnowledgeIsland
{
    public enum PurchaseResult { Ok, NotEnoughGold, AlreadyOwned, Locked, BagFull, InvalidQuantity, Busy, Unknown }

    // Transactions of "Tiệm đồ nhà thám hiểm". Gold and the item change together in one step, are saved
    // at once and queued as a single "buy" op (the server re-checks the price and the balance).
    // A short lock after each purchase means a double tap can never charge twice.
    public static class ShopManager
    {
        private static float lastPurchase = -100;

        private static bool Busy => Time.unscaledTime - lastPurchase < ItemDatabase.Economy.purchaseCooldown;

        public static bool IsUnlocked(ItemData item) => item != null && (item.unlockAfterStage < 0 || SaveData.Stars(item.unlockAfterStage) > 0);

        public static string UnlockText(ItemData item) =>
            item == null || item.unlockAfterStage < 0 ? "" : "Thắng Màn " + (item.unlockAfterStage + 1) + " để mở khóa";

        public static PurchaseResult CheckItem(ItemData item, int quantity)
        {
            if (item == null) return PurchaseResult.Unknown;
            if (!EconomyRules.ValidQuantity(quantity)) return PurchaseResult.InvalidQuantity;
            if (!IsUnlocked(item)) return PurchaseResult.Locked;
            if (!EconomyRules.FitsInBag(InventoryManager.Count(item), quantity)) return PurchaseResult.BagFull;
            if (!EconomyRules.CanAfford(CurrencyManager.Gold, item.price, quantity)) return PurchaseResult.NotEnoughGold;
            return PurchaseResult.Ok;
        }

        public static PurchaseResult BuyItem(ItemData item, int quantity)
        {
            if (Busy) return PurchaseResult.Busy;
            var check = CheckItem(item, quantity);
            if (check != PurchaseResult.Ok) return check;
            lastPurchase = Time.unscaledTime;
            int cost = (int)EconomyRules.Cost(item.price, quantity);
            SaveData.AddGoldLocal(-cost);
            SaveData.SetItemCount(item.id, InventoryManager.Count(item) + quantity);
            SaveData.QueueOp("buy", quantity, item.id, cost);
            SaveData.CommitEconomy();
            CurrencyManager.RaiseChanged();
            InventoryManager.Received(item, quantity);
            return PurchaseResult.Ok;
        }

        public static PurchaseResult CheckSkin(SkinData skin)
        {
            if (skin == null) return PurchaseResult.Unknown;
            if (SkinManager.Owns(skin)) return PurchaseResult.AlreadyOwned;
            if (!SkinManager.IsUnlocked(skin)) return PurchaseResult.Locked;
            if (!CurrencyManager.CanAfford(skin.price)) return PurchaseResult.NotEnoughGold;
            return PurchaseResult.Ok;
        }

        public static PurchaseResult BuySkin(SkinData skin)
        {
            if (Busy) return PurchaseResult.Busy;
            var check = CheckSkin(skin);
            if (check != PurchaseResult.Ok) return check;
            lastPurchase = Time.unscaledTime;
            SaveData.AddGoldLocal(-skin.price);
            SaveData.AddSkinLocal(skin.id);
            SaveData.QueueOp("buy", 1, "skin:" + skin.id, skin.price);
            SaveData.CommitEconomy();
            CurrencyManager.RaiseChanged();
            SkinManager.RaiseChanged();
            return PurchaseResult.Ok;
        }

        // Friendly Vietnamese message for a result (shown in the shop toast / NPC bubble).
        public static string Message(PurchaseResult result, long missingGold = 0)
        {
            switch (result)
            {
                case PurchaseResult.Ok: return "Cảm ơn em! Đồ đã vào túi rồi nhé.";
                case PurchaseResult.NotEnoughGold: return "Em còn thiếu " + CurrencyManager.Format(missingGold) + " vàng. Trả lời đúng thêm vài câu là đủ ngay!";
                case PurchaseResult.AlreadyOwned: return "Em đã có trang phục này rồi.";
                case PurchaseResult.Locked: return "Món này chưa mở khóa đâu.";
                case PurchaseResult.BagFull: return "Túi đồ đã đầy món này (tối đa " + EconomyRules.MaxStack + ").";
                case PurchaseResult.InvalidQuantity: return "Số lượng không hợp lệ.";
                case PurchaseResult.Busy: return "Chờ một chút nhé…";
                default: return "Có lỗi nhỏ, em thử lại nhé.";
            }
        }
    }
}
