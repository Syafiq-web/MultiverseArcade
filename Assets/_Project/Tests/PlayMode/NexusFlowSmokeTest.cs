using System;
using System.Collections;
using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Hub;
using MultiverseArcade.Nexus.Meta;
using MultiverseArcade.Syafiq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MultiverseArcade.Tests
{
    /// <summary>
    /// Smoke test alur hub GDD v3.0 (NX-08, NX-11) + integrasi hadiah Arena Clash: Bootstrap -> Nexus (Title) -> masuk portal -> kembali.
    /// </summary>
    public class NexusFlowSmokeTest
    {
        private const float Timeout = 20f;
        private const string TestSaveFile = "multiverse_save_playmode_test.json";

        [OneTimeSetUp]
        public void UseIsolatedSave()
        {
            // Save terpisah dan selalu baru: test tidak menyentuh progres pemain dan hasilnya deterministik.
            SaveManager.FileNameOverride = TestSaveFile;
            string path = System.IO.Path.Combine(Application.persistentDataPath, TestSaveFile);
            if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
        }

        [OneTimeTearDown]
        public void RestoreSave() => SaveManager.FileNameOverride = null;

        [UnityTest]
        public IEnumerator BootToNexus_EnterGame_ReturnInFrontOfPortal()
        {
            SceneManager.LoadScene(SceneNames.Bootstrap);
            yield return WaitFor(() => NexusFlow.Instance != null && GameManager.Instance.CurrentState == AppState.Title, "Nexus tidak termuat dari Bootstrap");

            var flow = NexusFlow.Instance;
            Assert.IsTrue(flow.InTitle, "Kunjungan pertama harus menampilkan Title");
            Assert.AreEqual(AppState.Title, GameManager.Instance.CurrentState);
            Assert.AreEqual(5, flow.Portals.Length);

            flow.DismissTitle();
            Assert.AreEqual(AppState.Nexus, GameManager.Instance.CurrentState);

            // NX-08: portal Sealed tidak bisa dimasuki.
            Assert.IsFalse(flow.EnterPortal("jaya"), "Portal Sealed tidak boleh bisa dimasuki");
            Assert.IsFalse(flow.IsEntering);

            Assert.IsTrue(flow.EnterPortal("syafiq"));
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.GameSyafiq
                                       && GameManager.Instance.CurrentState == AppState.InGame, "Gagal masuk Game_Syafiq");
            Assert.AreEqual("syafiq", GameManager.Instance.CurrentGameId);

            // Arena Clash melaporkan hasil match ke hub, dan hub mencatat hadiahnya.
            yield return WaitFor(() => ArenaMatchManager.Instance != null
                                       && ArenaMatchManager.Instance.CurrentMatchState == MatchState.Playing, "Match Arena Clash tidak mulai");
            int shardsBefore = SaveManager.Instance.Data.shards;
            RewardReceipt? receipt = null;
            Action<RewardReceipt> onReward = r => receipt = r;
            MetaProgression.OnRewardGranted += onReward;
            yield return new WaitForSeconds(1f);
            ArenaMatchManager.Instance.FinishMatch();
            ArenaMatchManager.Instance.FinishMatch(); // dipanggil dua kali: hasil tetap dilaporkan sekali
            MetaProgression.OnRewardGranted -= onReward;

            Assert.IsTrue(receipt.HasValue, "Hub tidak menerima GameResult dari Arena Clash");
            Assert.AreEqual("syafiq", receipt.Value.gameId);
            Assert.IsFalse(receipt.Value.breakdown.earlyQuit, "Match yang selesai normal bukan early quit");
            Assert.AreEqual(RewardService.Participation, receipt.Value.breakdown.participation);
            Assert.AreEqual(shardsBefore + receipt.Value.breakdown.total, SaveManager.Instance.Data.shards);
            StringAssert.EndsWith(TestSaveFile, SaveManager.Instance.SaveFilePath, "Test harus memakai save terisolasi");

            yield return null;
            GameManager.Instance.GoToSelection(); // jalur lama (pause overlay / result panel) harus mendarat di Nexus
            yield return WaitFor(() => NexusFlow.Instance != null && NexusFlow.Instance != flow
                                       && GameManager.Instance.CurrentState == AppState.Nexus, "Tidak kembali ke Nexus");
            yield return null;

            // NX-11: muncul di depan portal asal, tanpa Title, timeScale normal.
            var back = NexusFlow.Instance;
            Assert.IsFalse(back.InTitle, "Title hanya tampil sekali per sesi");
            Assert.AreEqual(AppState.Nexus, GameManager.Instance.CurrentState);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual("syafiq", GameManager.Instance.LastExitedGameId);
            Assert.IsNull(MetaProgression.Instance.PendingReceipt, "Nexus harus menampilkan (mengonsumsi) hadiah saat kembali");

            Portal origin = Array.Find(back.Portals, p => p.GameId == "syafiq");
            float dist = Vector3.Distance(back.Wanderer.transform.position, origin.SpawnPoint.position);
            Assert.Less(dist, 0.5f, $"Wanderer harus muncul di depan portal asal (jarak {dist:F2})");
        }

        private static IEnumerator WaitFor(Func<bool> condition, string failMessage)
        {
            float t = 0f;
            while (!condition())
            {
                t += Time.unscaledDeltaTime;
                if (t > Timeout) Assert.Fail(failMessage);
                yield return null;
            }
        }
    }
}
