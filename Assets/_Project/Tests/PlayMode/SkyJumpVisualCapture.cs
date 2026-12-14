using System;
using System.Collections;
using System.IO;
using System.Linq;
using MultiverseArcade.Core;
using MultiverseArcade.Syafiq.SkyJump;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MultiverseArcade.Tests
{
    /// <summary>
    /// Alat QA visual Lompat Awan: menyimpan frame tiap zona ke Logs/SkyJumpShots.
    /// [Explicit] = tidak ikut run normal. Jalankan dengan -testFilter dan tanpa -nographics.
    /// </summary>
    [Explicit("Alat QA visual, bukan test regresi")]
    public class SkyJumpVisualCapture
    {
        private static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "SkyJumpShots"));

        [UnityTest, Timeout(300000)]
        public IEnumerator CaptureZones()
        {
            SaveManager.FileNameOverride = "multiverse_save_capture.json";
            Directory.CreateDirectory(Dir);
            SceneManager.LoadScene(SceneNames.GameSyafiq);
            yield return null;
            yield return null;

            var game = SkyJumpGame.Instance;
            game.Jumper.DragOverride = 0f;
            var pilot = new SkyJumpAutopilot(game);
            Time.captureDeltaTime = 1f / 60f;
            game.BeginRun(11, 1.5f);
            for (int i = 0; i < 20; i++) yield return null;
            Capture("01_countdown.png");

            yield return Climb(game, pilot, () => game.Meters >= 12);
            Capture("02_senja.png");
            yield return Climb(game, pilot, () => game.Meters >= 90);
            Capture("03_petang.png");
            yield return Climb(game, pilot, () => Sees(game, PlatformKind.Spring));
            Capture("04_pegas.png");
            yield return Climb(game, pilot, () => game.Meters >= 150 && Sees(game, PlatformKind.Vanishing));
            Capture("05_malam.png");
            yield return Climb(game, pilot, () => game.Jumper.InRocket);
            for (int i = 0; i < 70; i++) { pilot.Steer(); yield return null; }
            Capture("06_roket.png");
            yield return Climb(game, pilot, () => game.Backdrop.PlaneCount > 0 && game.Meters >= 240 || game.Meters >= 420);
            for (int i = 0; i < 150; i++) { pilot.Steer(); yield return null; }
            Capture("065_pesawat.png");
            yield return Climb(game, pilot, () => game.Meters >= 540 && !game.Jumper.InRocket);
            Capture("07_angkasa.png");

            game.Jumper.SteerOverride = 1f;
            while (game.State != SkyJumpState.GameOver) yield return null;
            // HUD memakai waktu nyata, jadi tunggu waktu nyata juga.
            yield return new WaitForSecondsRealtime(1.5f);
            Capture("08_hasil.png");

            Time.captureDeltaTime = 0f;
            SaveManager.FileNameOverride = null;
        }

        private static bool Sees(SkyJumpGame game, PlatformKind kind) =>
            game.Spawner.Platforms.Any(p => p.Kind == kind && Mathf.Abs(p.TopY - Camera.main.transform.position.y) < 4f);

        private static IEnumerator Climb(SkyJumpGame game, SkyJumpAutopilot pilot, Func<bool> until)
        {
            while (!until())
            {
                Assert.AreNotEqual(SkyJumpState.GameOver, game.State, $"Jatuh di {game.Meters} m sebelum sempat difoto");
                pilot.Steer();
                yield return null;
            }
        }

        // Canvas overlay tidak ikut Camera.Render, jadi dipindah sementara ke kamera.
        private static void Capture(string file)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var canvases = Object.FindObjectsOfType<Canvas>().Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            foreach (var c in canvases)
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.1f;
            }
            Canvas.ForceUpdateCanvases();
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            File.WriteAllBytes(Path.Combine(Dir, file), tex.EncodeToPNG());

            RenderTexture.active = null;
            cam.targetTexture = null;
            foreach (var c in canvases) c.renderMode = RenderMode.ScreenSpaceOverlay;
            Object.Destroy(rt);
            Object.Destroy(tex);
        }
    }
}
