using System.Collections;
using System.Collections.Generic;
using System.IO;
using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Hub;
using MultiverseArcade.Syafiq;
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

        [UnityTest, Timeout(120000)]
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

            yield return Until(() => ArenaMatchManager.Instance != null && ArenaMatchManager.Instance.CurrentMatchState == MatchState.Playing);
            yield return Seconds(1f);
            Debug.Log($"[Capture] scene={SceneManager.GetActiveScene().name} arena={(ArenaMatchManager.Instance != null)} state={GameManager.Instance.CurrentState}");
            Assert.IsNotNull(ArenaMatchManager.Instance, "ArenaMatchManager hilang sebelum FinishMatch");
            ArenaMatchManager.Instance.FinishMatch();
            GameManager.Instance.GoToNexus();

            yield return Until(() => NexusFlow.Instance != null && GameManager.Instance.CurrentState == AppState.Nexus);
            yield return Seconds(0.18f);
            yield return Capture("4_return.png");

            yield return Seconds(1.9f);
            yield return Capture("5_reward.png");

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
