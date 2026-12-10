using System;
using System.Collections;
using System.IO;
using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Hub;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MultiverseArcade.Tests
{
    /// <summary>Gerak Wanderer, kamera orbit, papan skor, dan Play langsung dari scene Nexus.</summary>
    public class NexusMovementTests
    {
        private const string TestSaveFile = "multiverse_save_movement_test.json";

        [OneTimeSetUp]
        public void UseIsolatedSave()
        {
            SaveManager.FileNameOverride = TestSaveFile;
            string path = Path.Combine(Application.persistentDataPath, TestSaveFile);
            if (File.Exists(path)) File.Delete(path);
        }

        [OneTimeTearDown]
        public void RestoreSave() => SaveManager.FileNameOverride = null;

        // Manager global bertahan antar test; dibuang supaya tiap test mulai seperti aplikasi baru dibuka.
        [UnitySetUp]
        public IEnumerator OpenNexusDirectly()
        {
            if (GameManager.Instance != null) UnityEngine.Object.Destroy(GameManager.Instance.transform.root.gameObject);
            yield return null;
            SceneManager.LoadScene(SceneNames.Nexus);
            yield return WaitFor(() => GameManager.Instance != null && NexusFlow.Instance != null
                                       && GameManager.Instance.CurrentState == AppState.Title, "Play dari scene Nexus tidak masuk lewat Bootstrap");
            NexusFlow.Instance.DismissTitle();
            yield return new WaitForSeconds(2f);
        }

        [UnityTest]
        public IEnumerator Wanderer_FacesWhereItWalks_FromEveryCameraAngle()
        {
            var flow = NexusFlow.Instance;
            var w = flow.Wanderer;

            AssertFaceIsForward(w);

            foreach (float yaw in new[] { 0f, 90f, 135f })
            {
                w.Teleport(new Vector3(0f, 0.05f, -7f), Quaternion.identity);
                flow.Camera.Rotate(yaw, 0f);
                yield return new WaitForSeconds(0.6f);
                foreach (var key in new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left })
                {
                    Vector3 start = w.transform.position;
                    w.MoveOverride = key;
                    yield return new WaitForSeconds(0.5f);
                    Vector3 moved = w.transform.position - start;
                    moved.y = 0f;
                    Vector3 expected = Quaternion.Euler(0f, Camera.main.transform.eulerAngles.y, 0f) * new Vector3(key.x, 0f, key.y);
                    Assert.Greater(moved.magnitude, 1f, $"Tidak bergerak ({key}, kamera {yaw})");
                    Assert.Less(Vector3.Angle(w.Velocity, expected), 5f, $"Arah gerak tidak relatif kamera ({key}, kamera {yaw})");
                    Assert.Less(Vector3.Angle(w.transform.forward, expected), 8f, $"Badan tidak menghadap arah jalan ({key}, kamera {yaw})");
                }
                w.MoveOverride = Vector2.zero;
                yield return new WaitForSeconds(0.5f);
                Assert.Less(w.Velocity.magnitude, 0.05f, "Tidak berhenti setelah tombol dilepas");
            }
            w.MoveOverride = null;
        }

        /// <summary>Tidak ada lompatan posisi: termasuk saat menyusuri tepi platform, yang dulu bergetar.</summary>
        [UnityTest]
        public IEnumerator Movement_IsContinuous_AlongPlatformEdge()
        {
            var flow = NexusFlow.Instance;
            var w = flow.Wanderer;
            w.Teleport(new Vector3(2f, 0.05f, -15f), Quaternion.Euler(0f, 180f, 0f));
            flow.Camera.SnapToTarget(Vector3.forward);
            yield return null;
            w.MoveOverride = new Vector2(0.6f, -0.8f);

            Vector3 last = w.transform.position;
            float lastSpeed = 0f, worstSpeed = 0f, worstJerk = 0f, maxRadius = 0f;
            for (float t = 0f; t < 2.5f; t += Time.deltaTime)
            {
                yield return null;
                float dt = Mathf.Min(Time.deltaTime, 0.05f);
                Vector3 d = w.transform.position - last;
                d.y = 0f;
                float speed = d.magnitude / dt;
                worstSpeed = Mathf.Max(worstSpeed, speed);
                float jerk = Mathf.Abs(speed - lastSpeed);
                if (t > 1.2f && jerk > 0.5f) Debug.Log($"[NexusMovementTests] t={t:F3} dt={dt:F4} {lastSpeed:F2}->{speed:F2} pos={w.transform.position:F3} v={w.Velocity:F2}");
                if (t > 1.2f) worstJerk = Mathf.Max(worstJerk, jerk);
                maxRadius = Mathf.Max(maxRadius, new Vector2(w.transform.position.x, w.transform.position.z).magnitude);
                lastSpeed = speed;
                last = w.transform.position;
            }
            w.MoveOverride = null;
            Debug.Log($"[NexusMovementTests] edge: speed<={worstSpeed:F2} jerk<={worstJerk:F2} radius<={maxRadius:F2}");
            Assert.Less(worstSpeed, w.MaxSpeed * 1.15f, "Ada lompatan posisi");
            Assert.Less(worstJerk, 1f, "Kecepatan bergetar di tepi platform");
            Assert.Less(maxRadius, 17.2f, "Pemain keluar platform");
            Assert.Greater(w.transform.position.y, -0.1f);
        }

        [UnityTest]
        public IEnumerator Camera_RotatesFullCircle_AndStopsWhilePanelOpen()
        {
            var flow = NexusFlow.Instance;
            float start = flow.Camera.Yaw;
            for (int i = 0; i < 36; i++) { flow.Camera.Rotate(10f, 0f); yield return null; }
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(start + 360f, flow.Camera.Yaw, 1f);

            Assert.IsTrue(flow.Camera.LookEnabled);
            flow.OpenTerminal();
            yield return null;
            yield return null;
            Assert.IsFalse(flow.Camera.LookEnabled, "Mouse harus kembali jadi kursor saat panel terbuka");
            Assert.IsTrue(Cursor.visible);
            flow.CloseAllPanels();
            yield return null;
            yield return null;
            Assert.IsTrue(flow.Camera.LookEnabled);
        }

        [UnityTest]
        public IEnumerator EveryPortalHasScoreBoard_FilledFromGameResult()
        {
            var flow = NexusFlow.Instance;
            Assert.AreEqual(flow.Portals.Length, flow.ScoreBoards.Length);
            foreach (var p in flow.Portals)
                Assert.IsTrue(Array.Exists(flow.ScoreBoards, b => b.GameId == p.GameId), $"{p.GameId} tanpa papan skor");

            // Game anggota lain cukup melapor lewat kontrak yang sama.
            EventBus.RaiseGameResult(new GameResult { gameId = "jaya", score = 1234, durationSec = 60f, completed = true });
            GameManager.Instance.GoToNexus();
            yield return WaitFor(() => NexusFlow.Instance != null && NexusFlow.Instance != flow, "Nexus tidak termuat ulang");
            yield return null;
            var board = Array.Find(NexusFlow.Instance.ScoreBoards, b => b.GameId == "jaya");
            StringAssert.Contains("1.234", board.ScoresText);
        }

        private static void AssertFaceIsForward(WandererController w)
        {
            var body = w.GetComponentInChildren<SkinnedMeshRenderer>();
            var baked = new Mesh();
            body.BakeMesh(baked, true);
            float toe = 0f, heel = 0f, ankleFront = 0f, ankleBack = 0f;
            foreach (var v in baked.vertices)
            {
                // Ujung sepatu menonjol lebih jauh dari pergelangan daripada tumitnya.
                Vector3 local = w.transform.InverseTransformPoint(body.transform.TransformPoint(v));
                if (local.y < 0.06f) { toe = Mathf.Max(toe, local.z); heel = Mathf.Max(heel, -local.z); }
                else if (local.y > 0.1f && local.y < 0.14f) { ankleFront = Mathf.Max(ankleFront, local.z); ankleBack = Mathf.Max(ankleBack, -local.z); }
            }
            UnityEngine.Object.Destroy(baked);
            Debug.Log($"[NexusMovementTests] toe={toe - ankleFront:F3} heel={heel - ankleBack:F3}");
            Assert.Greater(toe - ankleFront, heel - ankleBack + 0.02f, "Model terpasang terbalik");
        }

        private static IEnumerator WaitFor(Func<bool> condition, string message)
        {
            float t = 0f;
            while (!condition())
            {
                t += Time.unscaledDeltaTime;
                if (t > 20f) Assert.Fail(message);
                yield return null;
            }
        }
    }
}
