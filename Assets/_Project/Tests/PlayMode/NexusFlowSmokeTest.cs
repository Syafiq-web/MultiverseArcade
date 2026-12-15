using System;
using System.Collections;
using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Hub;
using MultiverseArcade.Nexus.Meta;
using MultiverseArcade.Syafiq.SkyJump;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MultiverseArcade.Tests
{
    /// <summary>
    /// Smoke test alur hub GDD v3.0 (NX-08, NX-11) + integrasi hadiah Lompat Awan: Bootstrap -> Nexus (Title) -> masuk portal -> kembali.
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

            // NX-08: portal Sealed tidak bisa dimasuki. Semua game anggota sudah buka,
            // jadi satu portal disegel sementara; nilainya dipulihkan agar aset tidak ikut berubah.
            var sealedPortal = Array.Find(flow.Portals, p => p.GameId == "prima");
            sealedPortal.Info.isEnabled = false;
            try
            {
                sealedPortal.Refresh(null, SaveManager.Instance.Data);
                Assert.IsFalse(flow.EnterPortal("prima"), "Portal Sealed tidak boleh bisa dimasuki");
                Assert.IsFalse(flow.IsEntering);
            }
            finally
            {
                sealedPortal.Info.isEnabled = true;
                sealedPortal.Refresh(null, SaveManager.Instance.Data);
            }

            Assert.IsTrue(flow.EnterPortal("syafiq"));
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.GameSyafiq
                                       && GameManager.Instance.CurrentState == AppState.InGame, "Gagal masuk Game_Syafiq");
            Assert.AreEqual("syafiq", GameManager.Instance.CurrentGameId);

            // Lompat Awan melaporkan hasil ronde ke hub, dan hub mencatat hadiahnya.
            yield return WaitFor(() => SkyJumpGame.Instance != null
                                       && SkyJumpGame.Instance.State == SkyJumpState.Playing, "Ronde Lompat Awan tidak mulai");
            int shardsBefore = SaveManager.Instance.Data.shards;
            RewardReceipt? receipt = null;
            Action<RewardReceipt> onReward = r => receipt = r;
            MetaProgression.OnRewardGranted += onReward;
            yield return new WaitForSeconds(1f);
            SkyJumpGame.Instance.FinishRun();
            SkyJumpGame.Instance.FinishRun(); // dipanggil dua kali: hasil tetap dilaporkan sekali
            MetaProgression.OnRewardGranted -= onReward;

            Assert.IsTrue(receipt.HasValue, "Hub tidak menerima GameResult dari Lompat Awan");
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

            // Return Sequence + panel hadiah berjalan dulu; input jelajah terkunci selama itu.
            Assert.IsTrue(back.IsBusy, "Return Sequence harus berjalan saat kembali dari game");
            yield return WaitUntilIdle(back);

            Portal origin = Array.Find(back.Portals, p => p.GameId == "syafiq");
            float dist = Vector3.Distance(back.Wanderer.transform.position, origin.SpawnPoint.position);
            Assert.Less(dist, 0.5f, $"Wanderer harus mendarat di depan portal asal (jarak {dist:F2})");
            Assert.AreEqual(SaveManager.Instance.Data.shards, receipt.Value.shardsAfter);

            // M4: Prize Counter membeli + memakai, penampilan Wanderer ikut berubah; Terminal terbuka.
            Assert.AreEqual(0, back.Restoration.Level, "Save baru = Restorasi level 0");
            SaveManager.Instance.Data.shards = 1000;
            back.OpenPrizeCounter();
            Assert.IsTrue(back.PrizeCounter.IsOpen);
            back.PrizeCounter.Activate("head_crown");
            Assert.Contains("head_crown", SaveManager.Instance.Data.unlockedCosmetics);
            Assert.Contains("head_crown", SaveManager.Instance.Data.equippedCosmetics);
            Assert.AreEqual(600, SaveManager.Instance.Data.shards);
            Assert.AreEqual(Nexus.Meta.HeadgearShape.Crown, back.Appearance.CurrentHeadgear);

            back.OpenTerminal();
            Assert.IsTrue(back.Terminal.IsOpen);
            Assert.IsFalse(back.PrizeCounter.IsOpen, "Hanya satu panel terbuka");
            back.CloseAllPanels();
            Assert.IsFalse(back.PanelOpen);
        }

        /// <summary>Pindah game tanpa menyelesaikan ronde: setiap tombol menu jeda diuji lewat klik sungguhan.</summary>
        [UnityTest]
        public IEnumerator PauseMenu_ResumeRestartAndNexus()
        {
            if (NexusFlow.Instance == null)
            {
                SceneManager.LoadScene(SceneNames.Bootstrap);
                yield return WaitFor(() => NexusFlow.Instance != null, "Nexus tidak termuat");
            }
            if (NexusFlow.Instance.InTitle) NexusFlow.Instance.DismissTitle();
            yield return WaitUntilIdle(NexusFlow.Instance);
            Assert.IsTrue(NexusFlow.Instance.EnterPortal("syafiq"));
            yield return WaitFor(() => GameManager.Instance.CurrentState == AppState.InGame && SkyJumpGame.Instance != null, "Game tidak termuat");

            // Bisa dijeda sejak hitung mundur.
            Assert.AreEqual(SkyJumpState.Countdown, SkyJumpGame.Instance.State);
            GameManager.Instance.PauseGame();
            Assert.AreEqual(AppState.Paused, GameManager.Instance.CurrentState);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(3, PauseMenu().GetComponentsInChildren<UnityEngine.UI.Button>().Length);

            Click("Resume");
            Assert.AreEqual(AppState.InGame, GameManager.Instance.CurrentState);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsNull(PauseMenu());

            yield return WaitFor(() => SkyJumpGame.Instance.State == SkyJumpState.Playing && SkyJumpGame.Instance.Score > 0, "Ronde tidak berjalan setelah lanjut");
            var before = SkyJumpGame.Instance;
            GameManager.Instance.PauseGame();
            Click("Restart");
            yield return WaitFor(() => SkyJumpGame.Instance != null && SkyJumpGame.Instance != before
                                       && GameManager.Instance.CurrentState == AppState.InGame, "Game tidak diulang");
            Assert.AreEqual(0, SkyJumpGame.Instance.Score);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsNull(PauseMenu());

            GameManager.Instance.PauseGame();
            Click("Nexus");
            yield return WaitFor(() => NexusFlow.Instance != null && GameManager.Instance.CurrentState == AppState.Nexus, "Tidak kembali ke Nexus");
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsNull(PauseMenu());
            yield return WaitUntilIdle(NexusFlow.Instance);
        }

        // Hanya menemukan menu yang sedang aktif.
        private static MultiverseArcade.UI.GlobalPauseOverlay PauseMenu() =>
            UnityEngine.Object.FindObjectOfType<MultiverseArcade.UI.GlobalPauseOverlay>();

        private static void Click(string button) =>
            Array.Find(PauseMenu().GetComponentsInChildren<UnityEngine.UI.Button>(), b => b.name == button).onClick.Invoke();

        /// <summary>Gate M3 (GDD v3.0 bagian 9): pindah game 20x tanpa error, tanpa duplikasi manager.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator TwentyRoundTrips_NoErrorsNoLeaks()
        {
            if (NexusFlow.Instance == null)
            {
                SceneManager.LoadScene(SceneNames.Bootstrap);
                yield return WaitFor(() => NexusFlow.Instance != null, "Nexus tidak termuat");
            }
            if (NexusFlow.Instance.InTitle) NexusFlow.Instance.DismissTitle();
            yield return WaitUntilIdle(NexusFlow.Instance);

            for (int i = 0; i < 20; i++)
            {
                var flow = NexusFlow.Instance;
                Assert.IsTrue(flow.EnterPortal("syafiq"), $"Putaran {i + 1}: gagal masuk portal");
                yield return WaitFor(() => GameManager.Instance.CurrentState == AppState.InGame
                                           && SceneManager.GetActiveScene().name == SceneNames.GameSyafiq, $"Putaran {i + 1}: game tidak termuat");
                yield return null;

                GameManager.Instance.GoToNexus();
                yield return WaitFor(() => NexusFlow.Instance != null && NexusFlow.Instance != flow
                                           && GameManager.Instance.CurrentState == AppState.Nexus, $"Putaran {i + 1}: tidak kembali ke Nexus");
                yield return WaitUntilIdle(NexusFlow.Instance);

                Assert.AreEqual(1f, Time.timeScale, $"Putaran {i + 1}: timeScale bocor");
                Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<GameManager>().Length, $"Putaran {i + 1}: GameManager terduplikasi");
                Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<UnityEngine.EventSystems.EventSystem>().Length, $"Putaran {i + 1}: EventSystem terduplikasi");
            }
        }

        /// <summary>Portal game anggota yang sudah dibuka harus benar-benar memuat scene-nya dan bisa kembali ke hub.</summary>
        [UnityTest]
        public IEnumerator MemberPortals_LoadSceneAndReturn([Values("risa", "jaya", "brili", "prima")] string gameId)
        {
            if (NexusFlow.Instance == null)
            {
                SceneManager.LoadScene(SceneNames.Bootstrap);
                yield return WaitFor(() => NexusFlow.Instance != null, "Nexus tidak termuat");
            }
            if (NexusFlow.Instance.InTitle) NexusFlow.Instance.DismissTitle();
            yield return WaitUntilIdle(NexusFlow.Instance);

            var portal = Array.Find(NexusFlow.Instance.Portals, p => p.GameId == gameId);
            Assert.IsNotNull(portal, $"Portal {gameId} tidak ada");
            Assert.IsTrue(portal.CanEnter, $"Portal {gameId} masih Sealed");
            Assert.IsTrue(NexusFlow.Instance.EnterPortal(gameId));
            yield return WaitFor(() => SceneManager.GetActiveScene().name == portal.Info.sceneName
                                       && GameManager.Instance.CurrentState == AppState.InGame, $"Gagal masuk {portal.Info.sceneName}");
            Assert.AreEqual(gameId, GameManager.Instance.CurrentGameId);

            // Beri game beberapa frame untuk Start/Update pertamanya, lalu pulang lewat jalur resmi.
            for (int i = 0; i < 30; i++) yield return null;
            Time.timeScale = 1f;
            GameManager.Instance.GoToNexus();
            yield return WaitFor(() => NexusFlow.Instance != null && GameManager.Instance.CurrentState == AppState.Nexus, "Gagal kembali ke Nexus");
            yield return WaitUntilIdle(NexusFlow.Instance);
        }

        private static IEnumerator WaitUntilIdle(NexusFlow flow)
        {
            // Tutup panel hadiah bila muncul, lalu tunggu sinematik selesai.
            yield return WaitFor(() =>
            {
                flow.DismissRewardPanel();
                return !flow.IsBusy;
            }, "Sinematik Nexus tidak selesai");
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
