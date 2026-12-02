using System;
using System.Collections;
using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Hub;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MultiverseArcade.Tests
{
    /// <summary>
    /// Smoke test alur hub GDD v3.0 (NX-08, NX-11): Bootstrap -> Nexus (Title) -> masuk portal -> kembali.
    /// </summary>
    public class NexusFlowSmokeTest
    {
        private const float Timeout = 20f;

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
