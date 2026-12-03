using System.Collections.Generic;
using MultiverseArcade.Core;

namespace MultiverseArcade.Nexus.Meta
{
    public enum PurchaseResult { Purchased, AlreadyOwned, NotEnoughShards, NotForSale, InvalidItem }

    /// <summary>
    /// Saldo, pembelian, dan equip kosmetik (GDD v3.0 bagian 4.5). Murni: hanya mengubah SaveData,
    /// penyimpanan ke disk diurus pemanggil, sehingga semua aturan bisa diuji EditMode.
    /// </summary>
    public static class WalletService
    {
        /// <summary>Item eksklusif hadiah 15 Sigil (Restorasi level 4).</summary>
        public const string NexusWardenId = "nexus_warden";

        public static bool IsOwned(SaveData data, SO_Cosmetic item) =>
            data != null && item != null && data.unlockedCosmetics != null && data.unlockedCosmetics.Contains(item.id);

        public static bool IsEquipped(SaveData data, SO_Cosmetic item) =>
            data != null && item != null && data.equippedCosmetics != null && data.equippedCosmetics.Contains(item.id);

        public static PurchaseResult TryBuy(SaveData data, SO_Cosmetic item)
        {
            if (data == null || item == null || string.IsNullOrEmpty(item.id)) return PurchaseResult.InvalidItem;
            if (IsOwned(data, item)) return PurchaseResult.AlreadyOwned;
            if (item.exclusive) return PurchaseResult.NotForSale;
            if (data.shards < item.price) return PurchaseResult.NotEnoughShards;

            data.shards -= item.price;
            (data.unlockedCosmetics ??= new List<string>()).Add(item.id);
            return PurchaseResult.Purchased;
        }

        /// <summary>Pakai item milik sendiri; item lain di kategori yang sama dilepas.</summary>
        public static bool Equip(SaveData data, CosmeticCatalog catalog, SO_Cosmetic item)
        {
            if (!IsOwned(data, item)) return false;
            data.equippedCosmetics ??= new List<string>();
            data.equippedCosmetics.RemoveAll(id =>
            {
                var other = catalog != null ? catalog.Get(id) : null;
                return other == null || other.category == item.category; // id usang ikut dibersihkan
            });
            data.equippedCosmetics.Add(item.id);
            return true;
        }

        public static bool Unequip(SaveData data, SO_Cosmetic item) =>
            data?.equippedCosmetics != null && item != null && data.equippedCosmetics.Remove(item.id);

        /// <summary>Item yang dipakai untuk satu kategori, atau null.</summary>
        public static SO_Cosmetic GetEquipped(SaveData data, CosmeticCatalog catalog, CosmeticCategory category)
        {
            if (data?.equippedCosmetics == null || catalog == null) return null;
            foreach (var id in data.equippedCosmetics)
            {
                var item = catalog.Get(id);
                if (item != null && item.category == category) return item;
            }
            return null;
        }

        /// <summary>Buka item eksklusif yang syaratnya sudah terpenuhi. True bila ada yang baru terbuka.</summary>
        public static bool GrantEarnedExclusives(SaveData data, CosmeticCatalog catalog)
        {
            if (data == null || catalog == null) return false;
            var warden = catalog.Get(NexusWardenId);
            if (warden == null || IsOwned(data, warden)) return false;
            if (RestorationRules.LevelFor(data.TotalSigils()) < RestorationRules.MaxLevel) return false;

            (data.unlockedCosmetics ??= new List<string>()).Add(warden.id);
            return true;
        }
    }
}
