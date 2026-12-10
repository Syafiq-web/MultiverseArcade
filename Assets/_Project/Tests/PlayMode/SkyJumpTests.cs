using System.Collections;
using MultiverseArcade.Core;
using MultiverseArcade.Syafiq.SkyJump;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MultiverseArcade.Tests
{
    /// <summary>Aturan dan gameplay Lompat Awan (game Syafiq).</summary>
    public class SkyJumpTests
    {
        private const string TestSaveFile = "multiverse_save_skyjump_test.json";

        [OneTimeSetUp]
        public void UseIsolatedSave() => SaveManager.FileNameOverride = TestSaveFile;

        [OneTimeTearDown]
        public void RestoreSave() => SaveManager.FileNameOverride = null;

        [TearDown]
        public void RestoreTime() => Time.captureDeltaTime = 0f;

        [Test]
        public void EarlyZone_HasOnlyNormalPlatforms()
        {
            for (float roll = 0f; roll < 1f; roll += 0.01f)
                Assert.AreEqual(PlatformKind.Normal, SkyJumpRules.PickKind(SkyJumpRules.MovingFrom - 1f, roll));
        }

        [Test]
        public void VanishingPlatforms_StartAtTheirAltitude()
        {
            bool before = false, after = false;
            for (float roll = 0f; roll < 1f; roll += 0.01f)
            {
                before |= SkyJumpRules.PickKind(SkyJumpRules.VanishingFrom - 1f, roll) == PlatformKind.Vanishing;
                after |= SkyJumpRules.PickKind(SkyJumpRules.VanishingFrom, roll) == PlatformKind.Vanishing;
            }
            Assert.IsFalse(before);
            Assert.IsTrue(after);
        }

        [Test]
        public void PaceGetsFaster_ButGapsStayBelowBounceHeight()
        {
            Assert.Less(SkyJumpRules.ApexTime(500f), SkyJumpRules.ApexTime(0f));
            for (float alt = 0f; alt <= 2000f; alt += 50f)
                Assert.LessOrEqual(SkyJumpRules.MaxGap(alt), SkyJumpRules.BounceHeight * 0.8f + 0.001f);
        }

        [Test]
        public void Score_IsMetersPlusCrystals() => Assert.AreEqual(203, SkyJumpRules.Score(128.9f, 3));

        [UnityTest, Timeout(300000)]
        public IEnumerator Autopilot_ReachesSpace([Values(11, 22, 33)] int seed)
        {
            yield return LoadGame();
            var game = SkyJumpGame.Instance;
            Time.captureDeltaTime = 1f / 60f;
            game.BeginRun(seed, 0.1f);
            var pilot = new SkyJumpAutopilot(game);

            float seconds = 0f;
            while (game.Meters < SkyJumpRules.SpaceFrom + 100f && seconds < 900f && game.State != SkyJumpState.GameOver)
            {
                pilot.Steer();
                seconds += Time.deltaTime;
                yield return null;
            }
            Debug.Log($"[SkyJumpTests] seed {seed}: {game.Meters} m, skor {game.Score}, {seconds:F0} detik");
            Assert.GreaterOrEqual(game.Meters, SkyJumpRules.SpaceFrom, $"Nimbo berhenti di {game.Meters} m");
        }

        [UnityTest]
        public IEnumerator Rocket_AddsHundredMeters_AndLandsSafely()
        {
            yield return LoadGame();
            var game = SkyJumpGame.Instance;
            Time.captureDeltaTime = 1f / 60f;
            game.BeginRun(5, 0.1f);
            while (game.State != SkyJumpState.Playing) yield return null;

            // Ditahan ke kanan terus: kasus terburuk, roket bisa habis saat Nimbo di balik dinding awan.
            float start = game.Jumper.Altitude;
            game.Spawner.PlanRescue(start + SkyJumpRules.RocketHeight);
            game.Jumper.StartRocket();
            game.Jumper.SteerOverride = 1f;
            bool landed = false;
            game.Jumper.Bounced += _ => landed = true;
            for (int i = 0; i < 60 * 6 && !landed; i++) yield return null;

            Assert.IsTrue(landed, "Nimbo tidak mendarat setelah roket habis");
            Assert.GreaterOrEqual(game.Meters, 99);
            Assert.AreEqual(SkyJumpState.Playing, game.State);
        }

        [UnityTest]
        public IEnumerator MouseDrag_FollowsHandSpeed_AndStopsWithIt()
        {
            yield return LoadGame();
            var game = SkyJumpGame.Instance;
            Time.captureDeltaTime = 1f / 60f;

            float slow = 0f, fast = 0f, coast = 0f;
            yield return Drag(game, 0.5f, (moved, after) => slow = moved);
            yield return Drag(game, 4f, (moved, after) => { fast = moved; coast = after; });

            Assert.Greater(slow, 0.1f, "Geseran pelan harus tetap terasa");
            Assert.Greater(fast, slow * 5f, "Sentakan harus jauh lebih cepat dari geseran pelan");
            Assert.Less(coast, 0.05f, "Nimbo harus berhenti saat mouse berhenti");
        }

        [UnityTest]
        public IEnumerator Keys_TapIsFine_HoldIsFaster()
        {
            yield return LoadGame();
            var game = SkyJumpGame.Instance;
            Time.captureDeltaTime = 1f / 60f;
            yield return StartCentered(game);

            game.Jumper.SteerOverride = 1f;
            for (int i = 0; i < 6; i++) yield return null;
            float tap = game.Jumper.Velocity.x;
            for (int i = 0; i < 20; i++) yield return null;
            Assert.Greater(game.Jumper.Velocity.x, tap * 1.5f);
        }

        // Enam frame geseran, lalu enam frame diam.
        private static IEnumerator Drag(SkyJumpGame game, float input, System.Action<float, float> done)
        {
            yield return StartCentered(game);
            float start = game.Jumper.transform.position.x;
            game.Jumper.DragOverride = input;
            for (int i = 0; i < 6; i++) yield return null;
            float moved = game.Jumper.transform.position.x;
            game.Jumper.DragOverride = 0f;
            for (int i = 0; i < 6; i++) yield return null;
            done(moved - start, game.Jumper.transform.position.x - moved);
        }

        private static IEnumerator StartCentered(SkyJumpGame game)
        {
            game.BeginRun(7, 0.1f);
            game.Jumper.SteerOverride = 0f;
            game.Jumper.DragOverride = 0f;
            while (game.State != SkyJumpState.Playing) yield return null;
            for (int i = 0; i < 10; i++) yield return null;
        }

        [UnityTest]
        public IEnumerator Falling_ReportsOnce_AndReplayStartsFresh()
        {
            yield return LoadGame();
            var game = SkyJumpGame.Instance;
            Time.captureDeltaTime = 1f / 60f;
            int reports = 0;
            GameResult last = default;
            void Count(GameResult r) { reports++; last = r; }
            EventBus.OnGameResult += Count;

            game.BeginRun(7, 0.1f);
            game.Jumper.SteerOverride = 1f;
            for (int i = 0; i < 60 * 120 && game.State != SkyJumpState.GameOver; i++) yield return null;
            game.FinishRun();
            EventBus.OnGameResult -= Count;

            Assert.AreEqual(SkyJumpState.GameOver, game.State, "Menahan satu arah seharusnya berakhir jatuh");
            Assert.AreEqual(1, reports);
            Assert.AreEqual("syafiq", last.gameId);
            Assert.IsTrue(last.completed);
            Assert.IsFalse(last.hasWinState);
            Assert.AreEqual(game.Score, last.score);

            game.Replay();
            Assert.AreEqual(SkyJumpState.Countdown, game.State);
            Assert.AreEqual(0, game.Score);
        }

        private static IEnumerator LoadGame()
        {
            SceneManager.LoadScene(SceneNames.GameSyafiq);
            yield return null;
            yield return null;
            Assert.IsNotNull(SkyJumpGame.Instance, "SkyJumpGame tidak ada di scene");
            // Mouse asli tidak boleh ikut menggerakkan Nimbo selama test.
            SkyJumpGame.Instance.Jumper.DragOverride = 0f;
        }
    }
}
