using System;
using System.Collections.Generic;
using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Meta;
using NUnit.Framework;
using UnityEngine;

namespace MultiverseArcade.Tests
{
    /// <summary>Test matrix hub GDD v3.0 bagian 11 (NX-01..NX-07, NX-13).</summary>
    public class MetaEconomyTests
    {
        private static readonly int[] Thresholds = { 100, 300, 600 }; // Bronze, Silver, Gold
        private static readonly DateTime Today = new DateTime(2026, 12, 2);

        private static GameResult Result(string id = "jaya", int score = 0, bool win = false,
            bool hasWin = true, bool completed = true, float duration = 180f) =>
            new GameResult { gameId = id, score = score, won = win, hasWinState = hasWin, completed = completed, durationSec = duration };

        // ---------- RewardService ----------

        [Test] // NX-01
        public void Completed_BelowBronze_Lost_Gives10()
        {
            var r = RewardService.Calculate(Result(score: 50), Thresholds, false);
            Assert.AreEqual(10, r.total);
            Assert.AreEqual(0, r.sigilTier);
        }

        [Test] // NX-02
        public void Gold_Win_Resonating_IsCappedAt100()
        {
            var r = RewardService.Calculate(Result(score: 700, win: true), Thresholds, true);
            Assert.AreEqual(3, r.sigilTier);
            Assert.AreEqual(2, r.multiplier);
            Assert.AreEqual(100, r.total); // (10 + 35 + 15) * 2 = 120 -> cap 100
        }

        [Test] // NX-03
        public void EarlyQuit_GivesNothing()
        {
            var r = RewardService.Calculate(Result(score: 700, win: true, completed: false, duration: 10f), Thresholds, true);
            Assert.IsTrue(r.earlyQuit);
            Assert.AreEqual(0, r.total);
            Assert.AreEqual(0, r.sigilTier);
            Assert.IsFalse(r.resonanceApplied);
        }

        [Test]
        public void IncompleteButLong_GetsParticipationButNoWinBonus()
        {
            var r = RewardService.Calculate(Result(score: 150, win: true, completed: false, duration: 90f), Thresholds, false);
            Assert.AreEqual(10 + 10, r.total);
            Assert.AreEqual(0, r.winBonus);
        }

        [Test]
        public void ScoreOnlyGame_NeverGetsWinBonus()
        {
            var r = RewardService.Calculate(Result(score: 350, win: true, hasWin: false), Thresholds, false);
            Assert.AreEqual(10 + 20, r.total);
        }

        [TestCase(99, 0)]
        [TestCase(100, 1)]
        [TestCase(299, 1)]
        [TestCase(300, 2)]
        [TestCase(600, 3)]
        [TestCase(99999, 3)]
        public void SigilTier_Boundaries(int score, int expected) =>
            Assert.AreEqual(expected, RewardService.SigilTierFor(score, Thresholds));

        [Test]
        public void SigilTier_UnsetThresholds_IsZero()
        {
            Assert.AreEqual(0, RewardService.SigilTierFor(500, null));
            Assert.AreEqual(0, RewardService.SigilTierFor(500, new int[3]));
            Assert.AreEqual(1, RewardService.SigilTierFor(500, new[] { 100, 0, 0 })); // hanya Bronze diatur
        }

        // ---------- MetaLedger ----------

        [Test] // NX-04
        public void Sigil_IsHighWaterMark()
        {
            var data = new SaveData();
            MetaLedger.Apply(data, Result(score: 700), Thresholds, null, Today);
            var receipt = MetaLedger.Apply(data, Result(score: 350), Thresholds, null, Today);
            Assert.AreEqual(3, data.GetSigilTier("jaya"));
            Assert.IsFalse(receipt.SigilUpgraded);
        }

        [Test]
        public void Resonance_IsClaimedOncePerDay()
        {
            var data = new SaveData();
            var first = MetaLedger.Apply(data, Result(score: 50), Thresholds, "jaya", Today);
            var second = MetaLedger.Apply(data, Result(score: 50), Thresholds, "jaya", Today);
            var nextDay = MetaLedger.Apply(data, Result(score: 50), Thresholds, "jaya", Today.AddDays(1));

            Assert.AreEqual(20, first.breakdown.total);
            Assert.AreEqual(10, second.breakdown.total);
            Assert.AreEqual(20, nextDay.breakdown.total);
            Assert.AreEqual(50, data.shards);
        }

        [Test]
        public void Resonance_OtherGame_NotEligible()
        {
            var data = new SaveData();
            var r = MetaLedger.Apply(data, Result(id: "prima", score: 50), Thresholds, "jaya", Today);
            Assert.IsFalse(r.breakdown.resonanceApplied);
            Assert.AreEqual("", data.lastResonanceClaimDate);
        }

        [Test]
        public void Resonance_NotConsumedByEarlyQuit()
        {
            var data = new SaveData();
            MetaLedger.Apply(data, Result(completed: false, duration: 5f), Thresholds, "jaya", Today);
            var real = MetaLedger.Apply(data, Result(score: 50), Thresholds, "jaya", Today);
            Assert.IsTrue(real.breakdown.resonanceApplied);
        }

        [Test] // NX-13
        public void Restoration_LevelUpIsReportedExactlyOnce()
        {
            var data = new SaveData();
            data.RaiseSigilTier("a", 3);
            data.RaiseSigilTier("b", 2); // total 5 -> level 1

            var up = MetaLedger.Apply(data, Result(id: "c", score: 100), Thresholds, null, Today);   // +1 -> 6 -> level 2
            var same = MetaLedger.Apply(data, Result(id: "c", score: 100), Thresholds, null, Today); // tetap 6

            Assert.AreEqual(1, up.restorationBefore);
            Assert.AreEqual(2, up.restorationAfter);
            Assert.IsTrue(up.RestorationLeveledUp);
            Assert.IsFalse(same.RestorationLeveledUp);
        }

        [TestCase(0, 0)]
        [TestCase(2, 0)]
        [TestCase(3, 1)]
        [TestCase(9, 2)]
        [TestCase(10, 3)]
        [TestCase(14, 3)]
        [TestCase(15, 4)]
        public void Restoration_Levels(int sigils, int level) =>
            Assert.AreEqual(level, RestorationRules.LevelFor(sigils));

        // ---------- ResonanceService ----------

        [Test] // NX-05
        public void Resonance_IsDeterministicPerDate()
        {
            var ids = new List<string> { "syafiq", "jaya", "prima", "brili", "risa" };
            Assert.AreEqual(ResonanceService.Pick(Today, ids), ResonanceService.Pick(Today, ids));
        }

        [Test] // NX-06
        public void Resonance_SingleGame_AlwaysThatGame()
        {
            var ids = new List<string> { "syafiq" };
            for (int d = 0; d < 30; d++)
                Assert.AreEqual("syafiq", ResonanceService.Pick(Today.AddDays(d), ids));
        }

        [Test]
        public void Resonance_NoGames_IsNull() =>
            Assert.IsNull(ResonanceService.Pick(Today, new List<string>()));

        [Test]
        public void Resonance_RotatesAcrossGamesOverAYear()
        {
            var ids = new List<string> { "syafiq", "jaya", "prima", "brili", "risa" };
            var counts = new Dictionary<string, int>();
            for (int d = 0; d < 365; d++)
            {
                string id = ResonanceService.Pick(Today.AddDays(d), ids);
                counts[id] = counts.TryGetValue(id, out int c) ? c + 1 : 1;
            }
            Assert.AreEqual(5, counts.Count, "Semua game harus pernah Resonating");
            foreach (var kv in counts)
                Assert.That(kv.Value, Is.InRange(40, 110), $"{kv.Key} terpilih {kv.Value}x dalam setahun");
        }

        // ---------- SaveMigration ----------

        [Test] // NX-07
        public void Migration_V1File_PreservesSettingsAndAddsMeta()
        {
            const string v1Json = "{\"version\":1,\"masterVolume\":0.3,\"musicVolume\":0.5,\"sfxVolume\":0.6," +
                                  "\"graphicQuality\":1,\"lastPlayedGameId\":\"syafiq\"," +
                                  "\"highScores\":[{\"gameId\":\"jaya\",\"highScore\":900}]}";
            var data = JsonUtility.FromJson<SaveData>(v1Json);

            Assert.IsTrue(SaveMigration.Migrate(data));
            Assert.AreEqual(SaveData.CurrentVersion, data.version);
            Assert.AreEqual(0.3f, data.masterVolume, 1e-4);
            Assert.AreEqual(1, data.graphicQuality);
            Assert.AreEqual(900, data.highScores[0].highScore);
            Assert.AreEqual(0, data.shards);
            Assert.IsNotNull(data.sigils);
            Assert.IsNotNull(data.unlockedCosmetics);
            Assert.IsNotNull(data.equippedCosmetics);
        }

        [Test]
        public void TopScores_KeepBestFivePerGameInOrder()
        {
            var data = new SaveData();
            foreach (int s in new[] { 50, 300, 100, 0, 200, 400, 300 }) data.RecordScore("syafiq", s, "2026-12-10");
            data.RecordScore("jaya", 7, "2026-12-10");

            CollectionAssert.AreEqual(new[] { 400, 300, 300, 200, 100 }, data.GetTopScores("SYAFIQ").ConvertAll(e => e.score));
            Assert.AreEqual(0, data.RecordScore("syafiq", 100, ""), "Skor yang tidak masuk lima besar tidak dicatat");
            Assert.AreEqual(1, data.RecordScore("syafiq", 999, ""));
            Assert.AreEqual(1, data.GetTopScores("jaya").Count, "Papan tiap game terpisah");

            var loaded = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.AreEqual(5, loaded.GetTopScores("syafiq").Count);
            Assert.AreEqual(999, loaded.GetTopScores("syafiq")[0].score);
        }

        [Test]
        public void Migration_V3ToV4_SeedsBoardFromOldRecord()
        {
            var data = new SaveData { version = 3 };
            data.highScores.Add(new GameHighScoreEntry("syafiq", 620));
            Assert.IsTrue(SaveMigration.Migrate(data));
            Assert.AreEqual(620, data.GetTopScores("syafiq")[0].score);
            Assert.IsFalse(SaveMigration.Migrate(data));
            Assert.AreEqual(1, data.topScores.Count);
        }

        [Test]
        public void Migration_V2ToV3_ResetsOnlyArenaClashProgress()
        {
            var data = new SaveData { version = 2, shards = 320, restorationLevelSeen = 1 };
            data.highScores.Add(new GameHighScoreEntry("syafiq", 1000));
            data.highScores.Add(new GameHighScoreEntry("jaya", 50));
            data.RaiseSigilTier("syafiq", 3);
            data.RaiseSigilTier("jaya", 1);
            data.unlockedCosmetics.Add("head_crown");

            Assert.IsTrue(SaveMigration.Migrate(data));
            Assert.AreEqual(1, data.highScores.Count);
            Assert.AreEqual("jaya", data.highScores[0].gameId);
            Assert.AreEqual(0, data.GetSigilTier("syafiq"));
            Assert.AreEqual(1, data.GetSigilTier("jaya"));
            Assert.AreEqual(0, data.restorationLevelSeen);
            Assert.AreEqual(320, data.shards);
            Assert.Contains("head_crown", data.unlockedCosmetics);

            // Rekor Lompat Awan yang dibuat setelah migrasi tidak boleh terhapus lagi.
            data.highScores.Add(new GameHighScoreEntry("syafiq", 200));
            Assert.IsFalse(SaveMigration.Migrate(data));
            Assert.AreEqual(2, data.highScores.Count);
        }

        [Test]
        public void Migration_CurrentVersion_IsNoOp()
        {
            var data = new SaveData { shards = 42 };
            Assert.IsFalse(SaveMigration.Migrate(data));
            Assert.AreEqual(42, data.shards);
        }

        [Test]
        public void Migration_RoundTripV2_KeepsMetaData()
        {
            var data = new SaveData { shards = 77, lastResonanceClaimDate = "2026-12-02" };
            data.RaiseSigilTier("jaya", 2);
            data.unlockedCosmetics.Add("trail_ember");

            var loaded = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.IsFalse(SaveMigration.Migrate(loaded));
            Assert.AreEqual(77, loaded.shards);
            Assert.AreEqual(2, loaded.GetSigilTier("JAYA"));
            Assert.AreEqual("trail_ember", loaded.unlockedCosmetics[0]);
            Assert.AreEqual("2026-12-02", loaded.lastResonanceClaimDate);
        }
    }
}
