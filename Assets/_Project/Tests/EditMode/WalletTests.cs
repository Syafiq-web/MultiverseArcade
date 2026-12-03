using System.Linq;
using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Meta;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MultiverseArcade.Tests
{
    /// <summary>Aturan Prize Counter GDD v3.0 bagian 4.5 + NX-12 + gate M4 (item pertama terbeli dalam 3 match).</summary>
    public class WalletTests
    {
        private const string CatalogPath = "Assets/_Project/Nexus/Data/CosmeticCatalog.asset";

        private CosmeticCatalog _catalog;
        private SO_Cosmetic _red, _blue, _crown, _warden;

        [SetUp]
        public void SetUp()
        {
            _red = Item("body_red", CosmeticCategory.BodyColor, 80);
            _blue = Item("body_blue", CosmeticCategory.BodyColor, 100);
            _crown = Item("head_crown", CosmeticCategory.Headgear, 400);
            _warden = Item(WalletService.NexusWardenId, CosmeticCategory.Headgear, 0, exclusive: true);
            _catalog = ScriptableObject.CreateInstance<CosmeticCatalog>();
            _catalog.items.AddRange(new[] { _red, _blue, _crown, _warden });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var i in _catalog.items) Object.DestroyImmediate(i);
            Object.DestroyImmediate(_catalog);
        }

        private static SO_Cosmetic Item(string id, CosmeticCategory cat, int price, bool exclusive = false)
        {
            var c = ScriptableObject.CreateInstance<SO_Cosmetic>();
            c.id = id;
            c.category = cat;
            c.price = price;
            c.exclusive = exclusive;
            return c;
        }

        [Test]
        public void Buy_DeductsShardsAndUnlocks()
        {
            var data = new SaveData { shards = 100 };
            Assert.AreEqual(PurchaseResult.Purchased, WalletService.TryBuy(data, _red));
            Assert.AreEqual(20, data.shards);
            Assert.IsTrue(WalletService.IsOwned(data, _red));
        }

        [Test] // NX-12
        public void Buy_NotEnoughShards_RejectedAndBalanceUnchanged()
        {
            var data = new SaveData { shards = 79 };
            Assert.AreEqual(PurchaseResult.NotEnoughShards, WalletService.TryBuy(data, _red));
            Assert.AreEqual(79, data.shards);
            Assert.IsFalse(WalletService.IsOwned(data, _red));
        }

        [Test]
        public void Buy_Twice_SecondIsAlreadyOwnedAndFree()
        {
            var data = new SaveData { shards = 200 };
            WalletService.TryBuy(data, _red);
            Assert.AreEqual(PurchaseResult.AlreadyOwned, WalletService.TryBuy(data, _red));
            Assert.AreEqual(120, data.shards);
        }

        [Test]
        public void Exclusive_CannotBeBought()
        {
            var data = new SaveData { shards = 9999 };
            Assert.AreEqual(PurchaseResult.NotForSale, WalletService.TryBuy(data, _warden));
            Assert.AreEqual(9999, data.shards);
        }

        [Test]
        public void Equip_ReplacesItemInSameCategoryOnly()
        {
            var data = new SaveData { shards = 1000 };
            WalletService.TryBuy(data, _red);
            WalletService.TryBuy(data, _blue);
            WalletService.TryBuy(data, _crown);

            WalletService.Equip(data, _catalog, _red);
            WalletService.Equip(data, _catalog, _crown);
            WalletService.Equip(data, _catalog, _blue);

            Assert.IsFalse(WalletService.IsEquipped(data, _red));
            Assert.IsTrue(WalletService.IsEquipped(data, _blue));
            Assert.IsTrue(WalletService.IsEquipped(data, _crown), "Headgear tidak boleh ikut terlepas");
            Assert.AreSame(_blue, WalletService.GetEquipped(data, _catalog, CosmeticCategory.BodyColor));
        }

        [Test]
        public void Equip_NotOwned_Refused()
        {
            var data = new SaveData();
            Assert.IsFalse(WalletService.Equip(data, _catalog, _crown));
            Assert.IsEmpty(data.equippedCosmetics);
        }

        [Test]
        public void Equip_RemovesStaleIdsFromOldSaves()
        {
            var data = new SaveData { shards = 100 };
            data.equippedCosmetics.Add("item_yang_sudah_dihapus");
            WalletService.TryBuy(data, _red);
            WalletService.Equip(data, _catalog, _red);
            CollectionAssert.AreEquivalent(new[] { "body_red" }, data.equippedCosmetics);
        }

        [Test]
        public void NexusWarden_GrantedOnlyAtFifteenSigils()
        {
            var data = new SaveData();
            foreach (var id in new[] { "a", "b", "c", "d" }) data.RaiseSigilTier(id, 3);
            data.RaiseSigilTier("e", 2); // 14 Sigil
            Assert.IsFalse(WalletService.GrantEarnedExclusives(data, _catalog));

            data.RaiseSigilTier("e", 3); // 15 Sigil
            Assert.IsTrue(WalletService.GrantEarnedExclusives(data, _catalog));
            Assert.IsTrue(WalletService.IsOwned(data, _warden));
            Assert.IsFalse(WalletService.GrantEarnedExclusives(data, _catalog), "Tidak diberikan dua kali");
        }

        [Test] // Gate M4: item termurah terbeli dalam <= 3 match biasa (GDD v3.0 bagian 4.1, kalibrasi 30-60 per match).
        public void ShippedCatalog_CheapestItemWithinThreeTypicalMatches()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CosmeticCatalog>(CatalogPath);
            Assert.IsNotNull(catalog, $"Katalog tidak ditemukan di {CatalogPath}. Jalankan Multiverse/Build Nexus.");
            Assert.That(catalog.items.Count(i => i != null && !i.exclusive), Is.InRange(6, 8), "MVP: 6-8 item dijual");
            Assert.AreEqual(catalog.items.Count, catalog.items.Select(i => i.id).Distinct().Count(), "ID kosmetik harus unik");

            // Match "biasa" = batas bawah kalibrasi: selesai, Silver, kalah, tanpa Resonansi.
            int typical = RewardService.Calculate(new GameResult
            {
                gameId = "x", score = 600, hasWinState = true, won = false, completed = true, durationSec = 180f
            }, new[] { 300, 600, 1000 }, false).total;
            int cheapest = catalog.items.Where(i => !i.exclusive).Min(i => i.price);
            Assert.LessOrEqual(cheapest, typical * 3, $"Item termurah {cheapest} > 3 x {typical} Shards");
        }
    }
}
