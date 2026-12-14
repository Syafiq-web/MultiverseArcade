using System.Collections;
using System.Collections.Generic;
using System.IO;
using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Hub;
using MultiverseArcade.Syafiq.SkyJump;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MultiverseArcade.Tests
{
    /// <summary>
    /// Alat QA visual: menangkap frame sinematik hub ke Logs/NexusShots/runtime.
    /// [Explicit] = tidak ikut run normal. Jalankan dengan -testFilter dan tanpa -nographics.
    /// </summary>
    [Explicit("Alat QA visual, bukan test regresi")]
    public class NexusVisualCapture
    {
        private static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "NexusShots", "runtime"));

        [UnityTest, Timeout(240000)]
        public IEnumerator CaptureTransitionFrames()
        {
            SaveManager.FileNameOverride = "multiverse_save_capture.json";
            string save = Path.Combine(Application.persistentDataPath, SaveManager.FileNameOverride);
            if (File.Exists(save)) File.Delete(save);
            Directory.CreateDirectory(Dir);

            SceneManager.LoadScene(SceneNames.Bootstrap);
            yield return Until(() => NexusFlow.Instance != null && GameManager.Instance.CurrentState == AppState.Title);
            yield return Seconds(1.2f);
            yield return Capture("1_title.png");

            NexusFlow.Instance.DismissTitle();
            yield return Seconds(1.5f);
            NexusFlow.Instance.EnterPortal("syafiq");
            yield return Seconds(0.5f);
            yield return Capture("2_dive.png");

            yield return Until(() => UIManager.Instance != null && SceneLoader.Instance.IsLoading);
            yield return Seconds(0.25f);
            yield return Capture("3_tunnel.png");

            yield return Until(() => SkyJumpGame.Instance != null && SkyJumpGame.Instance.State == SkyJumpState.Playing);
            yield return Seconds(1f);
            GameManager.Instance.PauseGame();
            yield return Seconds(0.4f);
            yield return Capture("3b_pause.png");
            GameManager.Instance.ResumeGame();
            Debug.Log($"[Capture] scene={SceneManager.GetActiveScene().name} game={(SkyJumpGame.Instance != null)} state={GameManager.Instance.CurrentState}");
            Assert.IsNotNull(SkyJumpGame.Instance, "SkyJumpGame hilang sebelum FinishRun");
            SkyJumpGame.Instance.FinishRun();
            GameManager.Instance.GoToNexus();

            yield return Until(() => NexusFlow.Instance != null && GameManager.Instance.CurrentState == AppState.Nexus);
            yield return Seconds(0.18f);
            yield return Capture("4_return.png");

            yield return Seconds(1.9f);
            yield return Capture("5_reward.png");
            yield return Idle();

            // Restorasi: 15 Sigil sekaligus -> kembali dari game memutar lirikan Core level 0 -> 4.
            var data = SaveManager.Instance.Data;
            foreach (var id in new[] { "syafiq", "jaya", "prima", "brili", "risa" }) data.RaiseSigilTier(id, 3);
            data.shards = 2000;
            NexusFlow.Instance.EnterPortal("syafiq");
            yield return Until(() => GameManager.Instance.CurrentState == AppState.InGame);
            yield return Seconds(0.5f);
            GameManager.Instance.GoToNexus();
            yield return Until(() => NexusFlow.Instance != null && GameManager.Instance.CurrentState == AppState.Nexus);
            yield return Seconds(1.3f);
            yield return Capture("6_restoration_glance.png");
            yield return Idle();
            yield return Seconds(1f);
            yield return Capture("7_restored.png");

            var flow = NexusFlow.Instance;
            flow.OpenPrizeCounter();
            flow.PrizeCounter.Activate("body_tide");
            flow.PrizeCounter.Activate("trail_spark");
            flow.PrizeCounter.Activate("head_crown");
            yield return Seconds(0.4f);
            yield return Capture("8_prize_counter.png");

            flow.CloseAllPanels();
            yield return Seconds(0.5f);
            yield return Capture("9_cosmetics.png");

            flow.OpenTerminal();
            yield return Seconds(0.4f);
            yield return Capture("10_terminal.png");
            flow.CloseAllPanels();

            SaveManager.FileNameOverride = null;
        }

        /// <summary>Gerak, putaran kamera, dan papan skor dari sudut main sebenarnya.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator CaptureExploration()
        {
            SaveManager.FileNameOverride = "multiverse_save_capture.json";
            string save = Path.Combine(Application.persistentDataPath, SaveManager.FileNameOverride);
            if (File.Exists(save)) File.Delete(save);
            Directory.CreateDirectory(Dir);

            SceneManager.LoadScene(SceneNames.Bootstrap);
            yield return Until(() => NexusFlow.Instance != null && GameManager.Instance.CurrentState == AppState.Title);
            foreach (int s in new[] { 12840, 4310, 905, 320 }) SaveManager.Instance.Data.RecordScore("syafiq", s, "2026-12-10");
            var flow = NexusFlow.Instance;
            foreach (var b in flow.ScoreBoards) b.Refresh(SaveManager.Instance.Data);
            flow.DismissTitle();
            yield return Seconds(2.5f);
            yield return Capture("e1_spawn.png");

            var w = flow.Wanderer;
            flow.Camera.Rotate(180f, 8f);
            yield return Seconds(0.6f);
            yield return Capture("e2_front_idle.png");
            w.MoveOverride = new Vector2(0f, -1f); // menuju Core, wajah ke kamera
            yield return Seconds(0.35f);
            for (int i = 0; i < 4; i++) { yield return Seconds(0.07f); yield return Capture($"e3_run_{i}.png"); }
            w.MoveOverride = Vector2.zero;
            w.Teleport(new Vector3(-6f, 0.05f, -6f), Quaternion.identity);
            flow.Camera.SnapToTarget(Vector3.forward);
            w.MoveOverride = new Vector2(1f, 0f);
            yield return Seconds(0.4f);
            for (int i = 0; i < 4; i++) { yield return Seconds(0.07f); yield return Capture($"e4_side_{i}.png"); }
            w.MoveOverride = null;

            for (int i = 0; i < flow.Portals.Length; i++)
            {
                var p = flow.Portals[i];
                w.Teleport(p.SpawnPoint.position + p.transform.forward * 0.8f, Quaternion.LookRotation(-p.transform.forward));
                flow.Camera.SnapToTarget(-p.transform.forward);
                yield return Seconds(1.2f);
                yield return Capture($"e5_portal_{i + 1}.png");
            }
            w.Teleport(new Vector3(-10.2f, 0.05f, -3.2f), Quaternion.Euler(0f, 250f, 0f));
            flow.Camera.SnapToTarget(new Vector3(-12.4f, 0f, -4f));
            yield return Seconds(1.2f);
            yield return Capture("e6_kiosk.png");
            SaveManager.FileNameOverride = null;
        }

        // Canvas overlay tidak ikut Camera.Render; pindahkan sementara ke ScreenSpaceCamera agar UI ikut tertangkap.
        private static IEnumerator Capture(string file)
        {
            yield return null;
            var cam = Camera.main;
            Assert.IsNotNull(cam, $"Camera.main null saat capture {file}");
            var changed = new List<Canvas>();
            foreach (var c in Object.FindObjectsOfType<Canvas>())
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.05f + 0.01f * c.sortingOrder / 1000f;
                changed.Add(c);
            }
            Canvas.ForceUpdateCanvases();

            const int w = 1600, h = 900;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            string path = Path.Combine(Dir, file);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Debug.Log($"[Capture] {path}");
            cam.targetTexture = prev;
            RenderTexture.active = null;
            Object.Destroy(rt);
            Object.Destroy(tex);

            foreach (var c in changed) c.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        private static IEnumerator Idle()
        {
            yield return Until(() =>
            {
                NexusFlow.Instance.DismissRewardPanel();
                return !NexusFlow.Instance.IsBusy;
            });
        }

        private static IEnumerator Seconds(float s)
        {
            float t = 0f;
            while (t < s) { t += Time.unscaledDeltaTime; yield return null; }
        }

        private static IEnumerator Until(System.Func<bool> c)
        {
            float t = 0f;
            while (!c())
            {
                t += Time.unscaledDeltaTime;
                if (t > 20f) Assert.Fail("Timeout menunggu kondisi capture");
                yield return null;
            }
        }
    }
}
