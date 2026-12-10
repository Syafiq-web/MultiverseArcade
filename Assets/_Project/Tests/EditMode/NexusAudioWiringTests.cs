using System;
using System.Collections.Generic;
using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Hub;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MultiverseArcade.Tests
{
    /// <summary>Verifikasi wiring audio Nexus dan Bootstrap (SPK-002).</summary>
    public class NexusAudioWiringTests
    {
        private const string NexusScenePath = "Assets/_Project/Scenes/Nexus.unity";
        private const string BootstrapScenePath = "Assets/_Project/Scenes/Bootstrap.unity";

        [Test]
        public void Nexus_HasAllNexusSfxCuesWired()
        {
            WithScene(NexusScenePath, scene =>
            {
                var sfx = FindFirstInScene<NexusSfx>(scene);
                Assert.IsNotNull(sfx, "NexusSfx tidak ditemukan di scene Nexus.");

                var so = new SerializedObject(sfx);
                var entries = so.FindProperty("_entries");
                Assert.IsNotNull(entries, "Field _entries tidak ditemukan di NexusSfx.");

                var wired = new HashSet<int>();
                for (int i = 0; i < entries.arraySize; i++)
                {
                    var el = entries.GetArrayElementAtIndex(i);
                    int cue = el.FindPropertyRelative("cue").enumValueIndex;
                    var clip = el.FindPropertyRelative("clip").objectReferenceValue as AudioClip;
                    if (clip != null) wired.Add(cue);
                }

                foreach (NexusCue cue in Enum.GetValues(typeof(NexusCue)))
                {
                    Assert.IsTrue(wired.Contains((int)cue), $"Klip untuk cue {cue} belum terpasang di NexusSfx.");
                }
            });
        }

        [Test]
        public void Nexus_EveryPortalHasSpatialAudioAndSettingsScaling()
        {
            WithScene(NexusScenePath, scene =>
            {
                var portals = FindAllInScene<Portal>(scene);
                Assert.IsNotEmpty(portals, "Tidak ada Portal di scene Nexus.");

                foreach (var portal in portals)
                {
                    var src = portal.GetComponentInChildren<AudioSource>(true);
                    Assert.IsNotNull(src, $"AudioSource anak hilang pada {portal.name}.");
                    Assert.AreEqual(1f, src.spatialBlend, 0.001f, $"spatialBlend pada {portal.name} harus 1.");
                    Assert.That(src.maxDistance, Is.InRange(5f, 10f), $"maxDistance pada {portal.name} di luar [5, 10].");

                    var scaled = portal.GetComponentInChildren<SettingsScaledAudio>(true);
                    Assert.IsNotNull(scaled, $"SettingsScaledAudio hilang pada {portal.name}.");
                }
            });
        }

        [Test]
        public void Bootstrap_AudioManagerHasHubMusicAsDefault()
        {
            WithScene(BootstrapScenePath, scene =>
            {
                var audioMgr = FindFirstInScene<AudioManager>(scene);
                Assert.IsNotNull(audioMgr, "AudioManager tidak ditemukan di scene Bootstrap.");

                var so = new SerializedObject(audioMgr);
                var prop = so.FindProperty("_defaultMenuMusic");
                Assert.IsNotNull(prop, "Field _defaultMenuMusic tidak ditemukan di AudioManager.");

                var clip = prop.objectReferenceValue as AudioClip;
                Assert.IsNotNull(clip, "_defaultMenuMusic di AudioManager masih null.");
                Assert.AreEqual("bgm_nexus_heavenly_loop", clip.name);
            });
        }

        private static void WithScene(string path, Action<Scene> body)
        {
            var existing = SceneManager.GetSceneByPath(path);
            bool openedByTest = !existing.isLoaded;
            Scene scene = openedByTest ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive) : existing;
            try
            {
                body(scene);
            }
            finally
            {
                if (openedByTest && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static T FindFirstInScene<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }
            return null;
        }

        private static List<T> FindAllInScene<T>(Scene scene) where T : Component
        {
            var list = new List<T>();
            foreach (var root in scene.GetRootGameObjects())
            {
                list.AddRange(root.GetComponentsInChildren<T>(true));
            }
            return list;
        }
    }
}
