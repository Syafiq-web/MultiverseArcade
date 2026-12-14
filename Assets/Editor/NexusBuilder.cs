#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Hub;
using MultiverseArcade.Nexus.Meta;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace MultiverseArcade.EditorTools
{
    /// <summary>
    /// Membangun scene Nexus greybox (GDD v3.0 milestone M2) dan menyambungkannya ke Bootstrap.
    /// Idempoten: aman dijalankan ulang. Tidak pernah jalan otomatis; hanya lewat menu atau -executeMethod.
    /// </summary>
    public static class NexusBuilder
    {
        private const string SCENE_NEXUS = "Assets/_Project/Scenes/Nexus.unity";
        private const string SCENE_BOOTSTRAP = "Assets/_Project/Scenes/Bootstrap.unity";
        private const string REGISTRY_PATH = "Assets/_Project/Data/GameRegistry.asset";
        private const string MAT_DIR = "Assets/_Project/Nexus/Materials";
        private const string PROFILE_DIR = "Assets/_Project/Nexus/Settings";
        private const string DATA_DIR = "Assets/_Project/Nexus/Data";
        private const string CHIBI_GLB = "Assets/_Project/Nexus/Art/Chibi/PresidentialChibis.glb";
        private const string TEX_DIR = "Assets/_Project/Nexus/Art/Textures";
        private const string ART_MAT_DIR = "Assets/_Project/Nexus/Art/Materials";
        private const string FONT_DIR = "Assets/_Project/Nexus/Art/Fonts";
        private const string AUDIO_DIR = "Assets/_Project/Nexus/Audio";
        private const string HUB_MUSIC = AUDIO_DIR + "/bgm_nexus_cathedral.ogg";
        private const string SHOT_DIR = "Logs/NexusShots";

        private const float PortalRadius = 13f;
        private const float PlatformRadius = 18f;
        private static readonly Vector3 SpawnPadPos = new Vector3(0f, 0f, -10.5f);

        // Palet GDD v3.0 bagian 6.
        private static readonly Color Obsidian = Hex("2C2440");
        private static readonly Color ObsidianLight = Hex("40365A");
        private static readonly Color Void = Hex("0E0B16");
        private static readonly Color Gold = Hex("E8C77A");

        [MenuItem("Multiverse/Build Nexus (M2 Greybox)", false, 2)]
        [MenuItem("Tools/Multiverse Arcade/Build Nexus (M2 Greybox)", false, 2)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildInternal();
            EditorSceneManager.OpenScene(SCENE_NEXUS);
            EditorUtility.DisplayDialog("Nexus", "Scene Nexus dibangun dan terhubung ke Bootstrap.\nTekan Play dari scene Bootstrap untuk mencoba alur lengkap.", "OK");
        }

        public static void BuildFromCommandLine()
        {
            try
            {
                BuildInternal();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        public static void BuildInternal()
        {
            var registry = AssetDatabase.LoadAssetAtPath<GameRegistry>(REGISTRY_PATH);
            if (registry == null) throw new InvalidOperationException($"GameRegistry tidak ditemukan di {REGISTRY_PATH}. GameRegistry dan GameInfo adalah aset yang tersimpan di git; pulihkan dari git, jangan dibuat ulang.");

            EnsureGameInfoDefaults(registry);
            EnsureNexusAudioImports();
            var mats = new Mats();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupEnvironment();

            CosmeticCatalog catalog = BuildCatalog();

            Transform coreCrystal = BuildPlatform(mats);
            Transform spawnPad = BuildSpawnPad(mats);
            Portal[] portals = BuildPortals(registry, mats);
            ScoreBoard[] boards = BuildScoreBoards(portals, mats);
            BuildSky();
            var kiosks = new[]
            {
                BuildKiosk("PrizeCounter", "Prize Counter", KioskType.PrizeCounter, new Vector3(-12.4f, 0f, -4f), mats, 1),
                BuildKiosk("Terminal", "Terminal", KioskType.Terminal, new Vector3(12.4f, 0f, -4f), mats, 2),
            };
            NexusRestoration restoration = BuildRestoration(coreCrystal, portals, mats);

            WandererController wanderer = BuildWanderer(spawnPad, mats, out var appearance);
            NexusCamera cam = BuildCamera(wanderer.transform);
            BuildUI(catalog, out var hud, out var quickJump, out var title, out var terminal, out var prizeCounter,
                out var rewardPanel, out var flash);
            BuildEventSystem();
            Volume diveVolume = BuildVolumes();

            var flowGo = new GameObject("_NexusFlow");
            var sfx = flowGo.AddComponent<NexusSfx>();
            BuildSfx(sfx);
            var transitions = flowGo.AddComponent<NexusTransitions>();
            transitions.Configure(cam, wanderer, flash, diveVolume, coreCrystal, rewardPanel, hud, restoration);
            var flow = flowGo.AddComponent<NexusFlow>();
            flow.Configure(wanderer, cam, spawnPad, portals, kiosks, hud, quickJump, title, terminal, prizeCounter,
                transitions, restoration, appearance, catalog, boards);

            Directory.CreateDirectory(Path.GetDirectoryName(SCENE_NEXUS));
            EditorSceneManager.SaveScene(scene, SCENE_NEXUS);

            RegisterInBuildSettings();
            WireBootstrap();
            AssetDatabase.SaveAssets();
            Debug.Log("[NexusBuilder] Nexus greybox selesai dibangun.");
        }

        #region Data
        private static void EnsureNexusAudioImports()
        {
            string[] sfxFiles =
            {
                "sfx_nexus_dive.wav", "sfx_nexus_blink.wav", "sfx_nexus_land.wav",
                "sfx_nexus_reward.wav", "sfx_nexus_shard.wav", "sfx_nexus_purchase.wav",
                "sfx_nexus_denied.wav", "sfx_nexus_equip.wav", "sfx_nexus_panel_open.wav",
                "sfx_nexus_panel_close.wav", "sfx_nexus_quickjump.wav"
            };
            foreach (var f in sfxFiles) EnsureAudioClip($"{AUDIO_DIR}/{f}", false);
            for (int i = 1; i <= 3; i++) EnsureAudioClip($"{AUDIO_DIR}/sfx_nexus_step_{i}.ogg", false);
            EnsureAudioClip(HUB_MUSIC, true);
            EnsureAudioClip($"{AUDIO_DIR}/amb_portal_sealed.wav", true);
        }

        private static AudioClip EnsureAudioClip(string path, bool isLoop)
        {
            var imp = AssetImporter.GetAtPath(path) as AudioImporter;
            if (imp != null)
            {
                var cur = imp.defaultSampleSettings;
                var targetLoad = isLoop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                var targetFormat = isLoop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
                float targetQuality = isLoop ? 0.7f : cur.quality;
                bool dirty = cur.loadType != targetLoad
                          || cur.compressionFormat != targetFormat
                          || (isLoop && Mathf.Abs(cur.quality - targetQuality) > 0.01f)
                          || imp.loadInBackground != isLoop;
                if (dirty)
                {
                    cur.loadType = targetLoad;
                    cur.compressionFormat = targetFormat;
                    if (isLoop) cur.quality = targetQuality;
                    imp.defaultSampleSettings = cur;
                    imp.loadInBackground = isLoop;
                    imp.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static void BuildSfx(NexusSfx sfx)
        {
            var specs = new (NexusCue cue, string file, float vol)[]
            {
                (NexusCue.PortalDive, "sfx_nexus_dive.wav", 0.9f),
                (NexusCue.Blink, "sfx_nexus_blink.wav", 0.7f),
                (NexusCue.ReturnLand, "sfx_nexus_land.wav", 0.7f),
                (NexusCue.RewardOpen, "sfx_nexus_reward.wav", 0.9f),
                (NexusCue.ShardArrive, "sfx_nexus_shard.wav", 0.5f),
                (NexusCue.Purchase, "sfx_nexus_purchase.wav", 0.9f),
                (NexusCue.PurchaseDenied, "sfx_nexus_denied.wav", 0.7f),
                (NexusCue.Equip, "sfx_nexus_equip.wav", 0.7f),
                (NexusCue.PanelOpen, "sfx_nexus_panel_open.wav", 0.7f),
                (NexusCue.PanelClose, "sfx_nexus_panel_close.wav", 0.7f),
                (NexusCue.QuickJumpOpen, "sfx_nexus_quickjump.wav", 0.7f),
                (NexusCue.Footstep, "sfx_nexus_step_1.ogg", 0.22f),
                (NexusCue.Footstep, "sfx_nexus_step_2.ogg", 0.22f),
                (NexusCue.Footstep, "sfx_nexus_step_3.ogg", 0.22f),
            };

            var entries = new NexusSfx.Entry[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                string path = $"{AUDIO_DIR}/{specs[i].file}";
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) Debug.LogError($"[BuildSfx] Klip tidak ditemukan: {path}");
                entries[i] = new NexusSfx.Entry
                {
                    cue = specs[i].cue,
                    clip = clip,
                    volume = specs[i].vol
                };
            }
            sfx.Configure(entries);
        }

        private static void EnsureGameInfoDefaults(GameRegistry registry)
        {
            // Hanya mengisi field yang masih kosong, agar isian anggota tim tidak tertimpa.
            var defaults = new Dictionary<string, (string owner, Color color)>
            {
                { "syafiq", ("Syafiq", new Color(1f, 0.47f, 0.28f)) },
                { "jaya", ("Jaya", new Color(0.26f, 0.84f, 0.74f)) },
                { "prima", ("Prima", new Color(0.62f, 0.47f, 1f)) },
                { "brili", ("Brili", new Color(0.6f, 0.93f, 0.36f)) },
                { "risa", ("Risa", new Color(1f, 0.46f, 0.7f)) },
            };

            foreach (var info in registry.games)
            {
                // Arena Clash sudah memakai BGM ini; dicatat sebagai musicStem agar portal dan game memakai sumber yang sama.
                if (info != null && info.id == "syafiq" && info.musicStem == null)
                {
                    info.musicStem = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/bgm_arcade_action.wav");
                    EditorUtility.SetDirty(info);
                }
                if (info == null || !string.IsNullOrEmpty(info.ownerName)) continue;
                if (defaults.TryGetValue(info.id, out var d))
                {
                    info.ownerName = d.owner;
                    info.themeColor = d.color;
                }
                if (info.id == "syafiq" && (info.sigilThresholds == null || info.sigilThresholds.All(t => t <= 0)))
                {
                    // Lompat Awan: skor = ketinggian (m) + 25 per kristal.
                    info.sigilThresholds = new[] { 150, 400, 1000 };
                    info.scoreLabel = "Points";
                }
                EditorUtility.SetDirty(info);
            }
        }
        #endregion

        // Katalog MVP Prize Counter (GDD v3.0 bagian 4.5). ID stabil karena tersimpan di save pemain.
        private static CosmeticCatalog BuildCatalog()
        {
            Directory.CreateDirectory(DATA_DIR);
            var defs = new (string id, string name, CosmeticCategory cat, int price, string color, HeadgearShape head, bool exclusive)[]
            {
                ("body_ember", "Ember", CosmeticCategory.BodyColor, 80, "F08A5D", HeadgearShape.None, false),
                ("body_tide", "Tide", CosmeticCategory.BodyColor, 100, "5BC0BE", HeadgearShape.None, false),
                ("body_dusk", "Dusk", CosmeticCategory.BodyColor, 150, "8E7DBE", HeadgearShape.None, false),
                ("trail_spark", "Spark", CosmeticCategory.Trail, 150, "E8C77A", HeadgearShape.None, false),
                ("trail_void", "Void", CosmeticCategory.Trail, 250, "9D6BFF", HeadgearShape.None, false),
                ("head_antenna", "Antena", CosmeticCategory.Headgear, 200, "5BC0BE", HeadgearShape.Antenna, false),
                ("head_horns", "Tanduk", CosmeticCategory.Headgear, 300, "C4553B", HeadgearShape.Horns, false),
                ("head_crown", "Mahkota", CosmeticCategory.Headgear, 400, "E8C77A", HeadgearShape.Crown, false),
                (WalletService.NexusWardenId, "Nexus Warden", CosmeticCategory.Headgear, 0, "FFE9A8", HeadgearShape.Halo, true),
            };

            string catalogPath = $"{DATA_DIR}/CosmeticCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<CosmeticCatalog>(catalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CosmeticCatalog>();
                AssetDatabase.CreateAsset(catalog, catalogPath);
            }
            catalog.items.Clear();

            foreach (var d in defs)
            {
                string path = $"{DATA_DIR}/SO_Cosmetic_{d.id}.asset";
                var item = AssetDatabase.LoadAssetAtPath<SO_Cosmetic>(path);
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<SO_Cosmetic>();
                    AssetDatabase.CreateAsset(item, path);
                }
                item.id = d.id;
                item.displayName = d.name;
                item.category = d.cat;
                item.price = d.price;
                item.color = Hex(d.color);
                item.headgear = d.head;
                item.exclusive = d.exclusive;
                EditorUtility.SetDirty(item);
                catalog.items.Add(item);
            }
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        #region World
        private static void SetupEnvironment()
        {
            RenderSettings.skybox = SkyMaterial();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("8878B0");
            RenderSettings.ambientEquatorColor = Hex("5C4E7C");
            RenderSettings.ambientGroundColor = Hex("2A2238");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = Void;
            RenderSettings.fogDensity = 0.008f;

            var sun = new GameObject("Key Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.86f, 0.7f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);

            var rim = new GameObject("Rim Light").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = Hex("6E5BC4");
            rim.intensity = 0.8f;
            rim.shadows = LightShadows.None;
            rim.transform.rotation = Quaternion.Euler(25f, 150f, 0f);
        }

        // Panorama 360 derajat: kamera bisa diputar, jadi langit harus utuh ke semua arah.
        private static Material SkyMaterial()
        {
            string texPath = $"{TEX_DIR}/T_Nexus_Sky.jpg";
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            if (imp.maxTextureSize != 4096 || imp.mipmapEnabled || imp.wrapModeV != TextureWrapMode.Clamp)
            {
                imp.maxTextureSize = 4096;
                imp.mipmapEnabled = false; // mipmap memunculkan garis di sambungan bujur panorama
                imp.wrapModeU = TextureWrapMode.Repeat;
                imp.wrapModeV = TextureWrapMode.Clamp;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            string path = $"{ART_MAT_DIR}/M_Nexus_Sky.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Skybox/Panoramic"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            mat.SetFloat("_Exposure", 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Transform BuildPlatform(Mats m)
        {
            var root = new GameObject("Platform").transform;

            const float d = PlatformRadius * 2f;
            Disc("Floor", root, new Vector3(0f, -0.2f, 0f), new Vector3(d, 0.2f, d), m.Floor, solid: true);

            Disc("Underside", root, new Vector3(0f, -1.6f, 0f), new Vector3(d - 4f, 1.2f, d - 4f), m.ObsidianLight);
            Disc("RimGlow", root, new Vector3(0f, -0.42f, 0f), new Vector3(d + 0.5f, 0.03f, d + 0.5f), m.GoldGlow);
            Disc("CoreRing", root, new Vector3(0f, 0.004f, 0f), new Vector3(6.7f, 0.004f, 6.7f), m.GoldGlow);
            Disc("CoreInlay", root, new Vector3(0f, 0.008f, 0f), new Vector3(6.5f, 0.008f, 6.5f), m.ObsidianLight);

            var core = new GameObject("NexusCore").transform;
            core.SetParent(root);
            Disc("Pedestal", core, new Vector3(0f, 0.3f, 0f), new Vector3(2.6f, 0.3f, 2.6f), m.ObsidianLight, solid: true);
            var crystalRoot = new GameObject("CrystalRoot").transform;
            crystalRoot.SetParent(core, false);
            crystalRoot.localPosition = new Vector3(0f, 5.4f, 0f); // di atas garis kamera, supaya tidak menutupi pemain
            crystalRoot.gameObject.AddComponent<NexusAmbientMotion>();
            var stretch = new GameObject("Stretch").transform;
            stretch.SetParent(crystalRoot, false);
            stretch.localScale = new Vector3(1.2f, 2f, 1.2f);
            // Kubus berdiri di salah satu sudutnya (35,26 derajat = arctan(1/sqrt2)) lalu diregangkan vertikal.
            var crystal = Prim(PrimitiveType.Cube, "Crystal", stretch, Vector3.zero, Vector3.one * 1.05f, m.CoreCrystal);
            crystal.transform.localRotation = Quaternion.Euler(45f, 0f, 35.26f);
            NoCollider(crystal);

            var glow = new GameObject("CoreLight").AddComponent<Light>();
            glow.transform.SetParent(core);
            glow.transform.localPosition = new Vector3(0f, 4f, 0f);
            glow.type = LightType.Point;
            glow.color = Gold;
            glow.intensity = 2.2f;
            glow.range = 14f;
            return crystalRoot;
        }

        private static Transform BuildSpawnPad(Mats m)
        {
            var pad = Disc("SpawnPad", null, SpawnPadPos + new Vector3(0f, 0.01f, 0f), new Vector3(2.4f, 0.01f, 2.4f), m.GoldGlow);
            Disc("SpawnPadInner", null, SpawnPadPos + new Vector3(0f, 0.015f, 0f), new Vector3(2.2f, 0.015f, 2.2f), m.ObsidianLight);
            return pad.transform;
        }

        private static Portal[] BuildPortals(GameRegistry registry, Mats m)
        {
            var root = new GameObject("Portals").transform;
            var result = new List<Portal>();

            for (int i = 0; i < registry.games.Count && i < 5; i++)
            {
                GameInfo info = registry.games[i];
                float angle = (90f - i * 72f) * Mathf.Deg2Rad; // Portal 1 di utara, lalu searah jarum jam
                Vector3 pos = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * PortalRadius;

                var portalGo = new GameObject($"Portal_{i + 1}_{info.id}");
                portalGo.transform.SetParent(root);
                portalGo.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-pos.normalized)); // forward menghadap Core
                Transform t = portalGo.transform;

                Prim(PrimitiveType.Cube, "Plinth", t, new Vector3(0f, 0.125f, 0f), new Vector3(3.6f, 0.25f, 1.3f), m.ObsidianLight);
                Prim(PrimitiveType.Cube, "PillarL", t, new Vector3(-1.5f, 2.05f, 0f), new Vector3(0.4f, 3.6f, 0.45f), m.Obsidian);
                Prim(PrimitiveType.Cube, "PillarR", t, new Vector3(1.5f, 2.05f, 0f), new Vector3(0.4f, 3.6f, 0.45f), m.Obsidian);
                Prim(PrimitiveType.Cube, "Lintel", t, new Vector3(0f, 4.0f, 0f), new Vector3(3.4f, 0.4f, 0.45f), m.Obsidian);
                var stripL = Prim(PrimitiveType.Cube, "AccentL", t, new Vector3(-1.27f, 2.05f, 0.12f), new Vector3(0.05f, 3.4f, 0.3f), m.PortalAccent);
                var stripR = Prim(PrimitiveType.Cube, "AccentR", t, new Vector3(1.27f, 2.05f, 0.12f), new Vector3(0.05f, 3.4f, 0.3f), m.PortalAccent);
                var stripT = Prim(PrimitiveType.Cube, "AccentTop", t, new Vector3(0f, 3.77f, 0.12f), new Vector3(2.5f, 0.05f, 0.3f), m.PortalAccent);
                NoCollider(stripL); NoCollider(stripR); NoCollider(stripT);

                // Panel belakang menutup celah di sudut bingkai; tanpa ini kios dan langit terlihat menembus portal.
                NoCollider(Prim(PrimitiveType.Cube, "Back", t, new Vector3(0f, 2.02f, -0.1f), new Vector3(2.7f, 3.6f, 0.06f), m.PortalAccent));

                // Permukaan portal: cakram vertikal (cylinder diputar 90 derajat di X).
                var surface = Disc("Surface", t, new Vector3(0f, 2.05f, 0f), new Vector3(2.5f, 0.02f, 3.4f), m.PortalSurface);
                surface.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                var ring = Disc("ResonanceHalo", t, new Vector3(0f, 2.05f, -0.18f), new Vector3(3.9f, 0.01f, 3.9f), m.PortalAccent);
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                BuildPortalParticles(t);
                BuildPortalAudio(t);

                // Dinding tak terlihat di bukaan portal: pemain tidak bisa berjalan menembus.
                var block = portalGo.AddComponent<BoxCollider>();
                block.center = new Vector3(0f, 2f, 0f);
                block.size = new Vector3(2.7f, 4f, 0.4f);

                var spawn = new GameObject("SpawnPoint").transform;
                spawn.SetParent(t);
                spawn.localPosition = new Vector3(0f, 0.05f, 2.4f);
                spawn.localRotation = Quaternion.identity;

                BuildPortalPreview(t, info, out var group, out var title, out var details);
                title.font = EnsureDisplayFont();

                var portal = portalGo.AddComponent<Portal>();
                portal.Configure(info, surface.GetComponent<Renderer>(),
                    new[] { stripL.GetComponent<Renderer>(), stripR.GetComponent<Renderer>(), stripT.GetComponent<Renderer>(), ring.GetComponent<Renderer>() },
                    ring.transform, spawn, group, title, details);
                result.Add(portal);
            }
            return result.ToArray();
        }

        // Papan skor fisik di sisi kanan portal (dilihat dari Core), serong ke arah pemain yang datang.
        private static ScoreBoard[] BuildScoreBoards(Portal[] portals, Mats m)
        {
            var result = new List<ScoreBoard>();
            foreach (var portal in portals)
            {
                var root = new GameObject("ScoreBoard").transform;
                root.SetParent(portal.transform, false);
                root.localPosition = new Vector3(-3.35f, 0f, 0.5f);
                root.localRotation = Quaternion.Euler(0f, 24f, 0f);

                Prim(PrimitiveType.Cube, "Base", root, new Vector3(0f, 0.08f, 0f), new Vector3(2.2f, 0.16f, 0.6f), m.ObsidianLight);
                Prim(PrimitiveType.Cube, "Slab", root, new Vector3(0f, 1.6f, 0f), new Vector3(2.1f, 2.9f, 0.16f), m.Obsidian);
                NoCollider(Prim(PrimitiveType.Cube, "Trim", root, new Vector3(0f, 3.07f, 0f), new Vector3(2.14f, 0.04f, 0.2f), m.GoldGlow));

                var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
                canvasGo.transform.SetParent(root, false);
                canvasGo.transform.localPosition = new Vector3(0f, 1.6f, 0.09f);
                canvasGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // UI dibaca dari sisi -Z
                canvasGo.transform.localScale = Vector3.one * 0.005f;
                canvasGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                ((RectTransform)canvasGo.transform).sizeDelta = new Vector2(400f, 560f);
                Transform c = canvasGo.transform;

                var panel = UIRect("Panel", c, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                panel.gameObject.AddComponent<Image>().color = Hex("120E1C");
                var title = MakeText("Title", c, "", 40, Color.white, TextAlignmentOptions.Center, FontStyles.Normal, EnsureDisplayFont());
                title.enableAutoSizing = true;
                title.fontSizeMin = 22;
                title.fontSizeMax = 40;
                Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(360f, 54f));
                var sub = MakeText("Subtitle", c, "Skor tertinggi", 25, Gold, TextAlignmentOptions.Center);
                Anchor(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(360f, 34f));
                var line = UIRect("Line", c, new Vector2(0f, 1f), Vector2.one, new Vector2(28f, -130f), new Vector2(-28f, -128f));
                line.gameObject.AddComponent<Image>().color = new Color(Gold.r, Gold.g, Gold.b, 0.5f);

                TextMeshProUGUI Column(string name, float x, float w, float size, TextAlignmentOptions align, Color color)
                {
                    var t = MakeText(name, c, "", size, color, align);
                    t.enableWordWrapping = false;
                    Anchor(t.rectTransform, new Vector2(0f, 1f), new Vector2(x, -150f), new Vector2(w, 390f));
                    return t;
                }
                // Tinggi baris disamakan lewat line-height di ScoreBoard, karena ukuran huruf tiap kolom berbeda.
                var ranks = Column("Ranks", 32f, 40f, 40, TextAlignmentOptions.TopLeft, Color.white);
                var scores = Column("Scores", 82f, 180f, 40, TextAlignmentOptions.TopLeft, Color.white);
                var dates = Column("Dates", 252f, 120f, 25, TextAlignmentOptions.TopRight, Hex("A59DB8"));

                var board = root.gameObject.AddComponent<ScoreBoard>();
                board.Configure(portal.Info, title, ranks, scores, dates);
                result.Add(board);
            }
            return result.ToArray();
        }

        private static void BuildPortalParticles(Transform portal)
        {
            var dotTex = EnsureSoftDotTexture($"{TEX_DIR}/T_Nexus_StarDot.png");
            var go = new GameObject("SuctionParticles");
            go.transform.SetParent(portal, false);
            go.transform.localPosition = new Vector3(0f, 2.05f, 0.04f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = 25;
            main.loop = true;
            main.startLifetime = 1.1f;
            main.startSpeed = -1.1f; // Negatif: partikel tersedot dari tepi menuju pusat permukaan.
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.10f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.playOnAwake = false;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 18f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.25f;
            shape.radiusThickness = 0f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleAdditiveMaterial($"{ART_MAT_DIR}/M_Nexus_PortalParticle.mat", dotTex, Color.white);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private static void BuildPortalAudio(Transform portal)
        {
            var go = new GameObject("PortalAudio");
            go.transform.SetParent(portal, false);
            go.transform.localPosition = new Vector3(0f, 2.05f, 0f);

            var src = go.AddComponent<AudioSource>();
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear; // Logarithmic tidak pernah benar-benar nol, jadi musik portal bocor ke seluruh hub
            src.minDistance = 2f;
            src.maxDistance = Portal.MusicRadius;
            src.dopplerLevel = 0f;
            src.clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO_DIR}/amb_portal_sealed.wav");

            var scaled = go.AddComponent<SettingsScaledAudio>();
            scaled.Configure(src, 0.25f, SettingsScaledAudio.Channel.Music);
        }

        private static void BuildPortalPreview(Transform portal, GameInfo info, out CanvasGroup group,
            out TextMeshProUGUI title, out TextMeshProUGUI details)
        {
            var canvasGo = new GameObject("Preview", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            canvasGo.transform.SetParent(portal, false);
            // Di samping portal, setinggi mata: tetap di dalam frame kamera gameplay (pitch 35, jarak 8).
            canvasGo.transform.localPosition = new Vector3(3.5f, 2.1f, 0.4f);
            canvasGo.transform.localScale = Vector3.one * 0.0085f;
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)canvasGo.transform).sizeDelta = new Vector2(420f, 170f);
            group = canvasGo.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            var bg = UIRect("Backdrop", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bg.gameObject.AddComponent<Image>().color = new Color(0.055f, 0.043f, 0.086f, 0.82f);

            title = MakeText("Title", canvasGo.transform, info.displayName, 34, Color.white, TextAlignmentOptions.Top, FontStyles.Bold);
            Stretch(title.rectTransform, new Vector2(16f, 12f), new Vector2(-16f, -12f));
            details = MakeText("Details", canvasGo.transform, "", 20, Hex("CFC8DA"), TextAlignmentOptions.Bottom);
            Stretch(details.rectTransform, new Vector2(16f, 12f), new Vector2(-16f, -58f));
        }

        private static NexusKiosk BuildKiosk(string name, string label, KioskType type, Vector3 pos, Mats m, int npcMeshIndex)
        {
            var root = new GameObject(name).transform;
            root.position = pos;
            root.rotation = Quaternion.LookRotation(-new Vector3(pos.x, 0f, pos.z).normalized);
            Prim(PrimitiveType.Cube, "Counter", root, new Vector3(0f, 0.36f, 0f), new Vector3(1.8f, 0.72f, 0.7f), m.ObsidianLight);
            var top = Prim(PrimitiveType.Cube, "Top", root, new Vector3(0f, 0.74f, 0f), new Vector3(1.9f, 0.04f, 0.8f), m.GoldGlow);
            NoCollider(top);

            var npcAnchor = new GameObject("NpcAnchor").transform;
            npcAnchor.SetParent(root, false);
            npcAnchor.localPosition = new Vector3(0f, 0f, -0.95f);
            var npc = InstantiateChibiMesh(npcMeshIndex, npcAnchor, 1.5f, out _, out _);
            if (npc != null)
            {
                npcAnchor.gameObject.AddComponent<KioskKeeper>();
            }

            var canvasGo = new GameObject("Label", typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(root, false);
            canvasGo.transform.localPosition = new Vector3(0f, 1.9f, 0f);
            canvasGo.AddComponent<FaceCamera>();
            canvasGo.transform.localScale = Vector3.one * 0.01f;
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)canvasGo.transform).sizeDelta = new Vector2(300f, 60f);
            var t = MakeText("Text", canvasGo.transform, label, 30, Hex("B8B0C8"), TextAlignmentOptions.Center);
            Stretch(t.rectTransform, Vector2.zero, Vector2.zero);

            var kiosk = root.gameObject.AddComponent<NexusKiosk>();
            kiosk.Configure(type, label);
            return kiosk;
        }

        // Objek Restorasi (GDD v3.0 bagian 4.4): puing, jembatan cahaya ke portal, aurora.
        private static NexusRestoration BuildRestoration(Transform crystalRoot, Portal[] portals, Mats m)
        {
            var root = new GameObject("Restoration").transform;

            var debrisRoot = new GameObject("Debris").transform;
            debrisRoot.SetParent(root, false);
            var rng = new System.Random(7); // deterministik: layout puing sama di setiap build
            var debris = new List<Transform>();
            for (int i = 0; i < 12; i++)
            {
                float a = (float)(rng.NextDouble() * Math.PI * 2);
                float r = 5f + (float)rng.NextDouble() * 11f;
                float y = 6.5f + (float)rng.NextDouble() * 4f;
                float sc = 0.25f + (float)rng.NextDouble() * 0.4f;
                var d = Prim(PrimitiveType.Cube, $"Shard_{i:00}", debrisRoot, new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), Vector3.one * sc, m.ObsidianLight);
                d.transform.localRotation = Quaternion.Euler(rng.Next(360), rng.Next(360), rng.Next(360));
                NoCollider(d);
                debris.Add(d.transform);
            }

            var bridgeRoot = new GameObject("LightBridges").transform;
            bridgeRoot.SetParent(root, false);
            var bridges = new List<Renderer>();
            foreach (var p in portals)
            {
                Vector3 from = Vector3.zero, to = p.transform.position;
                Vector3 dir = new Vector3(to.x, 0f, to.z);
                float len = dir.magnitude - 3.2f; // dari tepi inlay Core sampai depan plinth portal
                Vector3 mid = dir.normalized * (1.6f + len * 0.5f) + Vector3.up * 0.02f;
                var b = Prim(PrimitiveType.Cube, $"Bridge_{p.GameId}", bridgeRoot, mid, new Vector3(0.14f, 0.02f, len), m.PortalAccent);
                b.transform.rotation = Quaternion.LookRotation(dir.normalized);
                NoCollider(b);
                bridges.Add(b.GetComponent<Renderer>());
            }

            var auroraRoot = new GameObject("Aurora").transform;
            auroraRoot.SetParent(root, false);
            var aurora = new List<Renderer>();
            var auroraColors = new[] { Hex("7B5CFF"), Hex("3FD6C4"), Hex("C45CFF") };
            for (int i = 0; i < 3; i++)
            {
                float a = (110f + i * 40f) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 34f + Vector3.up * (11f + i * 2f);
                var q = Prim(PrimitiveType.Quad, $"Veil_{i}", auroraRoot, pos, new Vector3(48f, 12f, 1f), AuroraMaterial(i, auroraColors[i]));
                q.transform.rotation = Quaternion.LookRotation(new Vector3(pos.x, 0f, pos.z).normalized); // menghadap keluar = tampak dari dalam
                NoCollider(q);
                aurora.Add(q.GetComponent<Renderer>());
            }

            var restoration = root.gameObject.AddComponent<NexusRestoration>();
            restoration.Configure(crystalRoot.GetComponentInChildren<Renderer>(), crystalRoot,
                GameObject.Find("CoreLight").GetComponent<Light>(), debris.ToArray(), bridges.ToArray(), aurora.ToArray());
            return restoration;
        }

        // URP Unlit transparan untuk aurora; alpha diatur NexusRestoration lewat _BaseColor.
        private static Material AuroraMaterial(int index, Color color)
        {
            Directory.CreateDirectory(MAT_DIR);
            string path = $"{MAT_DIR}/M_Nexus_Aurora_{index}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f); // Additive: URP sendiri memilih DstBlend One, jadi nilai stabil antar build
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One); // aditif: veil bercahaya, bukan menutupi
            mat.SetInt("_ZWrite", 0);
            mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetTexture("_BaseMap", EnsureAuroraVeilTexture($"{TEX_DIR}/T_Nexus_AuroraVeil.png"));
            mat.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 0.22f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static float EdgeFade(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D EnsureAuroraVeilTexture(string path)
        {
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                const int size = 256;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                {
                    float v = y / (float)(size - 1);
                    // Tirai aurora: alpha 0 di tepi bawah & atas, puncak di tengah bawah (v ~ 0.28).
                    float fadeV = EdgeFade(0f, 0.20f, v) * EdgeFade(1f, 0.35f, v);
                    for (int x = 0; x < size; x++)
                    {
                        float u = x / (float)(size - 1);
                        float fadeU = EdgeFade(0f, 0.25f, u) * EdgeFade(1f, 0.75f, u);
                        float curtain = 0.6f + 0.4f * Mathf.PerlinNoise(u * 4.5f + 2.3f, v * 1.4f + 5.7f);
                        float a = Mathf.Clamp01(fadeU * fadeV * curtain);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            return EnsureTexture(path, false);
        }

        private static void BuildSky()
        {
            var root = new GameObject("Sky").transform;

            var dotTex = EnsureSoftDotTexture($"{TEX_DIR}/T_Nexus_StarDot.png");

            // Starfield statis: tidak bergerak, maks 150 partikel di cangkang bola radius 45-70 u.
            var starGo = new GameObject("Starfield");
            starGo.transform.SetParent(root, false);
            var ps = starGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = 150;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = 100000f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.playOnAwake = true;

            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Hex("DCE8FF"), 0f),
                    new GradientColorKey(Hex("FFFFFF"), 0.8f),
                    new GradientColorKey(Gold, 1f)
                },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.95f, 1f) }
            );
            main.startColor = new ParticleSystem.MinMaxGradient(grad);

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 150) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 70f;
            shape.radiusThickness = (70f - 45f) / 70f;

            // Kedip pelan lewat ukuran saja; positionAmount = 0 agar bintang tetap diam.
            var noise = ps.noise;
            noise.enabled = true;
            noise.positionAmount = 0f;
            noise.sizeAmount = 0.3f;
            noise.frequency = 0.4f;

            var psRenderer = starGo.GetComponent<ParticleSystemRenderer>();
            psRenderer.sharedMaterial = ParticleAdditiveMaterial($"{ART_MAT_DIR}/M_Nexus_Star.mat", dotTex, Color.white);
            psRenderer.shadowCastingMode = ShadowCastingMode.Off;
            psRenderer.receiveShadows = false;
        }

        private static Material ParticleAdditiveMaterial(string path, Texture2D tex, Color color)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D EnsureSoftDotTexture(string path)
        {
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                const int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                float half = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - half) / half;
                        float dy = (y - half) / half;
                        float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        float a = d * d;
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            return EnsureTexture(path, false);
        }

        private static WandererController BuildWanderer(Transform spawnPad, Mats m, out WandererAppearance appearance)
        {
            var go = new GameObject("Wanderer");
            go.transform.SetPositionAndRotation(spawnPad.position, Quaternion.identity);
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.7f;
            cc.radius = 0.38f;
            cc.center = new Vector3(0f, 0.85f, 0f);
            cc.stepOffset = 0.3f;
            cc.minMoveDistance = 0f; // bawaan 1 mm membuang langkah kecil: gerak pelan tersendat di FPS tinggi

            // Visual dipisah dari collider (pivot di kaki) supaya lean tidak memutar collider.
            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);

            const float height = 1.6f;
            ChibiRig rig = ChibiRigBuilder.Build(visual, height, out var bodyRenderer);

            // Ikut tulang kepala, supaya mahkota tidak tertinggal saat kepala menoleh. Skala dikembalikan ke satuan dunia.
            var head = new GameObject("HeadAnchor").transform;
            head.SetParent(rig.Head, false);
            head.localScale = Vector3.one / height;
            head.position = go.transform.position + Vector3.up * (height + 0.01f);

            var trailGo = new GameObject("TrailEmitter");
            trailGo.transform.SetParent(visual, false);
            trailGo.transform.localPosition = new Vector3(0f, 0.25f, -0.15f);
            var trail = trailGo.AddComponent<TrailRenderer>();
            trail.time = 0.4f;
            trail.minVertexDistance = 0.08f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.32f), new Keyframe(1f, 0f));
            trail.sharedMaterial = TrailMaterial();
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.emitting = false;

            // Lampu kecil yang ikut pemain: wajah tetap terbaca ke mana pun ia menghadap.
            var fill = new GameObject("FillLight").AddComponent<Light>();
            fill.transform.SetParent(go.transform, false);
            fill.transform.localPosition = new Vector3(0f, 2.1f, 1.6f);
            fill.type = LightType.Point;
            fill.color = new Color(1f, 0.9f, 0.8f);
            fill.intensity = 1.1f;
            fill.range = 3.4f;
            fill.shadows = LightShadows.None;

            var wc = go.AddComponent<WandererController>();
            wc.Configure(visual, rig);
            appearance = go.AddComponent<WandererAppearance>();
            appearance.Configure(bodyRenderer, head, trail, m.PortalAccent);
            appearance.BodyTintStrength = 0.35f;
            return wc;
        }

        private static GameObject InstantiateChibiMesh(int meshIndex, Transform parent, float targetHeight,
            out MeshRenderer selectedRenderer, out float topY)
        {
            selectedRenderer = null;
            topY = targetHeight;

            var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CHIBI_GLB);
            if (glbPrefab == null)
            {
                Debug.LogError($"[NexusBuilder] GLB tidak ditemukan di {CHIBI_GLB}");
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab, parent);
            instance.name = $"Chibi_{meshIndex}";
            // Setelah diimpor glTFast (sumbu X dicerminkan), wajah menghadap -X; +90 derajat di Y membuatnya menghadap +Z.
            instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 90f, 0f));
            instance.transform.localScale = Vector3.one;

            var renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0)
            {
                Debug.LogError($"[NexusBuilder] Tidak ada MeshRenderer di {CHIBI_GLB}");
                UnityEngine.Object.DestroyImmediate(instance);
                return null;
            }

            int idx = Mathf.Clamp(meshIndex, 0, renderers.Length - 1);
            selectedRenderer = renderers[idx];
            for (int i = 0; i < renderers.Length; i++)
            {
                if (i != idx && renderers[i] != null) UnityEngine.Object.DestroyImmediate(renderers[i].gameObject);
            }

            var mf = selectedRenderer.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = TransformMeshBoundsToRoot(mf.sharedMesh.bounds, selectedRenderer.transform, instance.transform);
                float scale = b.size.y > 0.001f ? targetHeight / b.size.y : 1f;
                instance.transform.localScale = Vector3.one * scale;
                instance.transform.localPosition = instance.transform.localRotation * new Vector3(-b.center.x * scale, -b.min.y * scale, -b.center.z * scale);
                topY = b.max.y * scale + instance.transform.localPosition.y;
                int tris = mf.sharedMesh.triangles.Length / 3;
                Debug.Log($"[NexusBuilder] Chibi[{idx}] mesh={mf.sharedMesh.name} tris={tris} scale={scale:F3} topY={topY:F3}");
            }
            return instance;
        }

        private static Bounds TransformMeshBoundsToRoot(Bounds meshBounds, Transform meshTransform, Transform rootTransform)
        {
            Matrix4x4 m = rootTransform.worldToLocalMatrix * meshTransform.localToWorldMatrix;
            Vector3 c = meshBounds.center;
            Vector3 e = meshBounds.extents;
            var result = new Bounds(m.MultiplyPoint3x4(c + new Vector3(-e.x, -e.y, -e.z)), Vector3.zero);
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        result.Encapsulate(m.MultiplyPoint3x4(c + new Vector3(e.x * x, e.y * y, e.z * z)));
            return result;
        }

        private static Material TrailMaterial()
        {
            string path = $"{MAT_DIR}/M_Nexus_Trail.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(mat, path);
            }
            return mat;
        }

        private static NexusCamera BuildCamera(Transform target)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = Void;
            cam.fieldOfView = 55f;
            cam.farClipPlane = 200f;
            var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
            urp.renderShadows = true;
            urp.renderPostProcessing = true;
            var ears = new GameObject("Player Ears", typeof(AudioListener)).transform;

            // Posisi edit-mode = framing gameplay di spawn; runtime dihitung NexusCamera.
            Quaternion rot = Quaternion.Euler(20f, 0f, 0f);
            camGo.transform.SetPositionAndRotation(target.position - rot * Vector3.forward * 6.2f + Vector3.up * 1.25f, rot);

            var nc = camGo.AddComponent<NexusCamera>();
            nc.Configure(target, ears);
            return nc;
        }
        #endregion

        #region UI
        private static void BuildUI(CosmeticCatalog catalog, out NexusHUD hud, out QuickJumpMenu quickJump, out CanvasGroup titleGroup,
            out TerminalUI terminal, out PrizeCounterUI prizeCounter, out RewardPanel rewardPanel, out Image flash)
        {
            var canvasGo = new GameObject("NexusCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            Transform root = canvasGo.transform;

            // --- HUD ---
            var hudGo = UIRect("HUD", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            var shards = MakeText("Shards", hudGo.transform, "", 30, Color.white, TextAlignmentOptions.TopRight);
            Anchor(shards.rectTransform, new Vector2(1f, 1f), new Vector2(-48f, -36f), new Vector2(420f, 50f));

            var promptGroup = Group("Prompt", hudGo.transform, new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(760f, 64f), new Color(0.055f, 0.043f, 0.086f, 0.78f));
            var prompt = MakeText("Text", promptGroup.transform, "", 28, Color.white, TextAlignmentOptions.Center);
            Stretch(prompt.rectTransform, Vector2.zero, Vector2.zero);
            promptGroup.alpha = 0f;

            var toastGroup = Group("Toast", hudGo.transform, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(900f, 64f), new Color(0.055f, 0.043f, 0.086f, 0.85f));
            var toast = MakeText("Text", toastGroup.transform, "", 28, Gold, TextAlignmentOptions.Center);
            Stretch(toast.rectTransform, Vector2.zero, Vector2.zero);
            toastGroup.alpha = 0f;

            var hint = MakeText("ControlsHint", hudGo.transform, "WASD  Gerak      Mouse  Putar kamera      Scroll  Zoom      E  Interaksi      Tab  Quick Jump      Esc  Terminal", 20, Hex("8A8496"), TextAlignmentOptions.BottomLeft);
            Anchor(hint.rectTransform, new Vector2(0f, 0f), new Vector2(48f, 36f), new Vector2(1100f, 40f));

            hud = hudGo.AddComponent<NexusHUD>();
            hud.Configure(shards, promptGroup, prompt, toastGroup, toast);

            // --- Quick Jump ---
            var qjGroup = Group("QuickJump", root, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.035f, 0.027f, 0.055f, 0.72f));
            Stretch((RectTransform)qjGroup.transform, Vector2.zero, Vector2.zero);
            var qjTitle = MakeText("Title", qjGroup.transform, "Quick Jump", 30, Gold, TextAlignmentOptions.Center);
            Anchor(qjTitle.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 50f));
            var buttons = new Button[5];
            var labels = new TextMeshProUGUI[5];
            for (int i = 0; i < 5; i++)
            {
                float a = (90f - i * 72f) * Mathf.Deg2Rad; // sama dengan tata letak portal di dunia
                Vector2 pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 270f;
                buttons[i] = MakeButton($"Jump_{i + 1}", qjGroup.transform, pos, new Vector2(250f, 116f), out labels[i], "", 26);
            }
            quickJump = qjGroup.gameObject.AddComponent<QuickJumpMenu>();
            quickJump.Configure(qjGroup, buttons, labels);

            terminal = BuildTerminal(root);
            prizeCounter = BuildPrizeCounter(root, catalog);

            // --- Title ---
            titleGroup = Group("Title", root, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            Stretch((RectTransform)titleGroup.transform, Vector2.zero, Vector2.zero);
            titleGroup.blocksRaycasts = false;
            var logo = MakeText("Logo", titleGroup.transform, "Multiverse Arcade", 108, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, EnsureDisplayFont());
            logo.characterSpacing = 4f;
            Anchor(logo.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(1600f, 140f));
            var tag = MakeText("Tagline", titleGroup.transform, "Lima dimensi. Satu Nexus.", 32, Gold, TextAlignmentOptions.Center);
            Anchor(tag.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1200f, 50f));
            var press = MakeText("Press", titleGroup.transform, "Tekan tombol apa saja", 24, Hex("CFC8DA"), TextAlignmentOptions.Center);
            Anchor(press.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(800f, 40f));

            // --- Reward panel (Return Sequence) ---
            // Scrim layar penuh meredupkan dunia agar perhatian jatuh ke hadiah; panel adalah anaknya.
            var rpGroup = Group("RewardPanel", root, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.02f, 0.015f, 0.035f, 0.55f));
            Stretch((RectTransform)rpGroup.transform, Vector2.zero, Vector2.zero);
            var rpCard = UIRect("Card", rpGroup.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Anchor(rpCard, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(720f, 470f));
            rpCard.pivot = new Vector2(0.5f, 0.5f);
            rpCard.gameObject.AddComponent<Image>().color = new Color(0.055f, 0.043f, 0.086f, 0.97f);
            var rpAccent = UIRect("Accent", rpCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), Vector2.zero);
            rpAccent.gameObject.AddComponent<Image>().color = Gold;
            var rpTitle = MakeText("Title", rpCard, "", 40, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, EnsureDisplayFont());
            Anchor(rpTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(640f, 56f));
            var rows = new TextMeshProUGUI[5];
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = MakeText($"Row_{i + 1}", rpCard, "", 26, Hex("CFC8DA"), TextAlignmentOptions.Left);
                Anchor(rows[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f - i * 40f), new Vector2(560f, 38f));
            }
            var rpTotal = MakeText("Total", rpCard, "", 64, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            Anchor(rpTotal.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(400f, 76f));
            var rpSigil = MakeText("Sigil", rpCard, "", 28, Color.white, TextAlignmentOptions.Center);
            Anchor(rpSigil.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 58f), new Vector2(560f, 40f));
            var rpHint = MakeText("Hint", rpCard, "Tekan tombol apa saja", 20, Hex("8A8496"), TextAlignmentOptions.Center);
            Anchor(rpHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(560f, 32f));
            rewardPanel = rpGroup.gameObject.AddComponent<RewardPanel>();
            rewardPanel.Configure(rpGroup, rpTitle, rows, rpTotal, rpSigil, rpHint, hud);

            // --- Flash: lapisan teratas, warna dimensi saat Portal Dive / Return ---
            var flashGo = new GameObject("Flash", typeof(RectTransform), typeof(Image));
            flashGo.transform.SetParent(root, false);
            Stretch((RectTransform)flashGo.transform, Vector2.zero, Vector2.zero);
            flash = flashGo.GetComponent<Image>();
            flash.color = Color.clear;
            flash.raycastTarget = false;
            flash.enabled = false;
            flashGo.transform.SetAsLastSibling();
        }

        // Kartu tengah di atas scrim layar penuh; dipakai Terminal dan Prize Counter.
        private static CanvasGroup Overlay(string name, Transform root, Vector2 cardSize, out RectTransform card)
        {
            var group = Group(name, root, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.02f, 0.015f, 0.035f, 0.6f));
            Stretch((RectTransform)group.transform, Vector2.zero, Vector2.zero);
            card = UIRect("Card", group.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Anchor(card, new Vector2(0.5f, 0.5f), Vector2.zero, cardSize);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.gameObject.AddComponent<Image>().color = new Color(0.055f, 0.043f, 0.086f, 0.97f);
            var accent = UIRect("Accent", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), Vector2.zero);
            accent.gameObject.AddComponent<Image>().color = Gold;
            return group;
        }

        private static TerminalUI BuildTerminal(Transform root)
        {
            var group = Overlay("Terminal", root, new Vector2(820f, 600f), out var card);
            var title = MakeText("Title", card, "Terminal", 40, Color.white, TextAlignmentOptions.Left, FontStyles.Bold, EnsureDisplayFont());
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(48f, -30f), new Vector2(400f, 56f));

            var settingsTab = MakeButton("Tab_Settings", card, new Vector2(-150f, 162f), new Vector2(260f, 56f), out _, "Pengaturan", 24);
            var creditsTab = MakeButton("Tab_Credits", card, new Vector2(150f, 162f), new Vector2(260f, 56f), out _, "Kredit", 24);

            var settings = UIRect("SettingsPage", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Anchor(settings, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(700f, 300f));
            settings.pivot = new Vector2(0.5f, 0.5f);
            var master = MakeSlider("Master", settings, "Volume utama", 90f);
            var music = MakeSlider("Music", settings, "Musik", 30f);
            var sfx = MakeSlider("SFX", settings, "Efek suara", -30f);
            var quality = MakeButton("Quality", settings, new Vector2(0f, -110f), new Vector2(520f, 56f), out var qualityLabel, "", 22);

            var credits = UIRect("CreditsPage", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Anchor(credits, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(700f, 300f));
            credits.pivot = new Vector2(0.5f, 0.5f);
            var creditText = MakeText("Text", credits, CreditsText(), 22, Hex("CFC8DA"), TextAlignmentOptions.TopLeft);
            Stretch(creditText.rectTransform, Vector2.zero, Vector2.zero);

            var resume = MakeButton("Resume", card, new Vector2(-150f, -240f), new Vector2(260f, 60f), out _, "Lanjut", 26);
            var quit = MakeButton("Quit", card, new Vector2(150f, -240f), new Vector2(260f, 60f), out _, "Keluar", 26);

            var ui = group.gameObject.AddComponent<TerminalUI>();
            ui.Configure(group, settingsTab, creditsTab, settings.gameObject, credits.gameObject,
                master, music, sfx, quality, qualityLabel, resume, quit);
            return ui;
        }

        private static string CreditsText() =>
            "<color=#E8C77A>Multiverse Arcade</color>  oleh tim syafiq moh PM\n\n" +
            "Syafiq  Lead, Nexus & Lompat Awan\n" +
            "Jaya  Game 2      Prima  Game 3\n" +
            "Brili  Game 4      Risa  Game 5\n\n" +
            "<color=#8A8496>Aset: Kenney (CC0), audio prosedural (CC0), Liberation Sans (OFL).\n" +
            "Rincian lisensi lengkap ada di Credits.md.</color>";

        private static PrizeCounterUI BuildPrizeCounter(Transform root, CosmeticCatalog catalog)
        {
            var group = Overlay("PrizeCounter", root, new Vector2(1060f, 700f), out var card);
            var title = MakeText("Title", card, "Prize Counter", 40, Color.white, TextAlignmentOptions.Left, FontStyles.Bold, EnsureDisplayFont());
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(48f, -30f), new Vector2(500f, 56f));
            var balance = MakeText("Balance", card, "", 30, Color.white, TextAlignmentOptions.Right);
            Anchor(balance.rectTransform, new Vector2(1f, 1f), new Vector2(-48f, -36f), new Vector2(400f, 50f));

            const int cols = 3;
            var cards = new PrizeCounterUI.Card[catalog.items.Count];
            for (int i = 0; i < cards.Length; i++)
            {
                int col = i % cols, row = i / cols;
                Vector2 pos = new Vector2((col - 1) * 320f, 150f - row * 150f);
                var btn = MakeButton($"Item_{i + 1}", card, pos, new Vector2(300f, 130f), out var nameLabel, "", 24);
                nameLabel.alignment = TextAlignmentOptions.TopLeft;
                Stretch(nameLabel.rectTransform, new Vector2(70f, 12f), new Vector2(-12f, -12f));

                var frameImg = btn.gameObject.AddComponent<Outline>();
                frameImg.effectDistance = new Vector2(3f, -3f);
                frameImg.enabled = false;

                var swatch = UIRect("Swatch", btn.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
                Anchor(swatch, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(40f, 40f));
                swatch.pivot = new Vector2(0f, 0.5f);
                var swatchImg = swatch.gameObject.AddComponent<Image>();
                swatchImg.raycastTarget = false;

                var status = MakeText("Status", btn.transform, "", 20, Color.white, TextAlignmentOptions.BottomLeft);
                Stretch(status.rectTransform, new Vector2(70f, 12f), new Vector2(-12f, -12f));

                cards[i] = new PrizeCounterUI.Card { button = btn, swatch = swatchImg, frame = frameImg, name = nameLabel, status = status };
            }

            var message = MakeText("Message", card, "", 24, Gold, TextAlignmentOptions.Center);
            Anchor(message.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(900f, 40f));
            var hint = MakeText("Hint", card, "Klik item untuk membeli, memakai, atau melepas.     Esc  Tutup", 20, Hex("8A8496"), TextAlignmentOptions.Center);
            Anchor(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(900f, 34f));

            var ui = group.gameObject.AddComponent<PrizeCounterUI>();
            ui.Configure(group, cards, balance, message);
            return ui;
        }

        private static Slider MakeSlider(string name, Transform parent, string label, float y)
        {
            var text = MakeText($"{name}_Label", parent, label, 24, Hex("CFC8DA"), TextAlignmentOptions.Left);
            Anchor(text.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-330f, y), new Vector2(220f, 40f));
            text.rectTransform.pivot = new Vector2(0f, 0.5f);

            var go = new GameObject(name, typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            Anchor(rt, new Vector2(0.5f, 0.5f), new Vector2(90f, y), new Vector2(420f, 20f));
            rt.pivot = new Vector2(0.5f, 0.5f);

            var bg = UIRect("Background", rt, new Vector2(0f, 0.35f), new Vector2(1f, 0.65f), Vector2.zero, Vector2.zero);
            bg.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.1f);
            var fillArea = UIRect("Fill Area", rt, new Vector2(0f, 0.35f), new Vector2(1f, 0.65f), Vector2.zero, Vector2.zero);
            var fill = UIRect("Fill", fillArea, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fill.gameObject.AddComponent<Image>().color = Gold;
            var handleArea = UIRect("Handle Slide Area", rt, Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f));
            var handle = UIRect("Handle", handleArea, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-10f, -2f), new Vector2(10f, 2f));
            var handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.color = Color.white;

            var slider = go.GetComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImg;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            return slider;
        }

        private static Volume BuildVolumes()
        {
            Directory.CreateDirectory(PROFILE_DIR);

            var baseProfile = Profile("NexusBase", p =>
            {
                var bloom = Comp<Bloom>(p);
                bloom.intensity.Override(0.9f);
                bloom.threshold.Override(0.9f);
                bloom.scatter.Override(0.7f);
                var vignette = Comp<Vignette>(p);
                vignette.intensity.Override(0.25f);
                vignette.smoothness.Override(0.45f);
                var color = Comp<ColorAdjustments>(p);
                color.contrast.Override(8f);
                color.saturation.Override(6f);
            });
            var diveProfile = Profile("NexusDive", p =>
            {
                var lens = Comp<LensDistortion>(p);
                lens.intensity.Override(-0.65f);
                lens.scale.Override(0.9f);
                var chroma = Comp<ChromaticAberration>(p);
                chroma.intensity.Override(1f);
                var color = Comp<ColorAdjustments>(p);
                color.postExposure.Override(1.3f);
                color.saturation.Override(25f);
            });

            var baseVol = new GameObject("PostFX_Base").AddComponent<Volume>();
            baseVol.isGlobal = true;
            baseVol.priority = 0f;
            baseVol.sharedProfile = baseProfile;

            var diveVol = new GameObject("PostFX_Dive").AddComponent<Volume>();
            diveVol.isGlobal = true;
            diveVol.priority = 10f;
            diveVol.weight = 0f;
            diveVol.sharedProfile = diveProfile;
            return diveVol;
        }

        // Profile dibangun ulang tiap build agar isinya selalu sesuai kode (komponen disimpan sebagai sub-asset).
        private static VolumeProfile Profile(string name, Action<VolumeProfile> fill)
        {
            string path = $"{PROFILE_DIR}/{name}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            // Komponen yang sudah ada dipakai ulang dan hanya nilainya yang ditimpa. Menghapus lalu membuat ulang
            // komponen setiap build mengganti fileID sub-asset, sehingga file profile selalu tampil berubah di git.
            fill(profile);
            foreach (var c in profile.components)
            {
                if (EditorUtility.IsPersistent(c)) continue; // sudah tersimpan di file profile
                c.name = c.GetType().Name;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static T Comp<T>(VolumeProfile p) where T : VolumeComponent =>
            p.TryGet(out T existing) ? existing : p.Add<T>(true);

        private static void BuildEventSystem()
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
            es.AddComponent<SingleEventSystem>();
        }
        #endregion

        #region Build settings & Bootstrap
        [MenuItem("Multiverse/Buka Scene Nexus", false, 1)]
        public static void OpenNexus()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(SCENE_NEXUS);
        }

        private static void RegisterInBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == SCENE_NEXUS)) return;

            int bootstrapIndex = scenes.FindIndex(s => s.path == SCENE_BOOTSTRAP);
            scenes.Insert(bootstrapIndex >= 0 ? bootstrapIndex + 1 : 0, new EditorBuildSettingsScene(SCENE_NEXUS, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void WireBootstrap()
        {
            var scene = EditorSceneManager.OpenScene(SCENE_BOOTSTRAP, OpenSceneMode.Single);
            var managers = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "_GLOBAL_MANAGERS");
            if (managers == null) throw new InvalidOperationException("_GLOBAL_MANAGERS tidak ditemukan di Bootstrap.");
            if (managers.GetComponent<MetaProgression>() == null) managers.AddComponent<MetaProgression>();
            var audioMgr = managers.GetComponentInChildren<AudioManager>(true);
            if (audioMgr != null)
            {
                var click = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/sfx_ui_click.wav");
                var hover = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/sfx_ui_hover.wav");
                var music = AssetDatabase.LoadAssetAtPath<AudioClip>(HUB_MUSIC);
                audioMgr.SetAudioClips(click, hover, music);
                EditorUtility.SetDirty(audioMgr);
            }
            StyleLoadingOverlay(managers.transform);
            BuildPauseMenu(managers.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Hanya membangun ulang isi Bootstrap (menu jeda, loading), tanpa menyentuh scene Nexus.</summary>
        public static void BuildBootstrapFromCommandLine()
        {
            try
            {
                WireBootstrap();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildPauseMenu(Transform managers)
        {
            var overlay = managers.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "GlobalPauseOverlay");
            if (overlay == null) throw new InvalidOperationException("GlobalPauseOverlay tidak ditemukan di Bootstrap.");
            for (int i = overlay.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(overlay.GetChild(i).gameObject);

            overlay.GetComponent<Image>().color = new Color(0.055f, 0.043f, 0.086f, 0.72f);
            var group = overlay.GetComponent<CanvasGroup>();
            if (group == null) group = overlay.gameObject.AddComponent<CanvasGroup>();

            var middle = new Vector2(0.5f, 0.5f);
            var card = UIRect("Card", overlay, middle, middle, Vector2.zero, Vector2.zero);
            card.sizeDelta = new Vector2(520f, 470f);
            card.gameObject.AddComponent<Image>().color = Hex("171222");
            var line = UIRect("Accent", card, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -4f), Vector2.zero);
            line.gameObject.AddComponent<Image>().color = Gold;

            var title = MakeText("Title", card, "Jeda", 52, Color.white, TextAlignmentOptions.Center, FontStyles.Normal, EnsureDisplayFont());
            Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(440f, 70f));

            var size = new Vector2(400f, 72f);
            var resume = MakeButton("Resume", card, new Vector2(0f, 60f), size, out _, "Lanjut", 28);
            var restart = MakeButton("Restart", card, new Vector2(0f, -30f), size, out _, "Ulang dari awal", 28);
            var nexus = MakeButton("Nexus", card, new Vector2(0f, -120f), size, out _, "Kembali ke Nexus", 28);
            foreach (var b in new[] { resume, restart, nexus })
            {
                // Pilihan keyboard harus terlihat, tidak seperti tombol hub lain yang hanya dipakai dengan mouse.
                var colors = b.colors;
                colors.selectedColor = colors.highlightedColor;
                b.colors = colors;
            }
            var hint = MakeText("Hint", card, "Esc untuk lanjut", 20, Hex("8A8496"), TextAlignmentOptions.Center);
            Anchor(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(440f, 30f));

            var menu = overlay.GetComponent<MultiverseArcade.UI.GlobalPauseOverlay>();
            menu.Configure(group, card, resume, restart, nexus);
            EditorUtility.SetDirty(menu);
        }

        // Overlay loading lama (teks cyan "LOADING...") diubah jadi terowongan dimensi (GDD v3.0 bagian 3.2 langkah 4).
        private static void StyleLoadingOverlay(Transform managers)
        {
            var overlay = managers.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "GlobalLoadingOverlay");
            if (overlay == null) throw new InvalidOperationException("GlobalLoadingOverlay tidak ditemukan di Bootstrap.");

            var bg = overlay.GetComponent<Image>();
            bg.color = new Color(0.043f, 0.035f, 0.07f, 1f);

            var rings = overlay.Find("TunnelRings") as RectTransform;
            if (rings == null)
            {
                rings = UIRect("TunnelRings", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                rings.SetSiblingIndex(0);
            }

            var label = overlay.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t => t.name == "LoadingLabel");
            if (label != null)
            {
                label.text = "Melompat antar dimensi";
                label.fontSize = 22;
                label.fontStyle = FontStyles.Normal;
                label.color = Hex("CFC8DA");
                label.rectTransform.anchoredPosition = new Vector2(0f, -400f);
            }

            var slider = overlay.GetComponentInChildren<Slider>(true);
            Image fill = null;
            if (slider != null)
            {
                var srt = (RectTransform)slider.transform;
                srt.anchoredPosition = new Vector2(0f, -440f);
                srt.sizeDelta = new Vector2(360f, 4f);
                foreach (var img in slider.GetComponentsInChildren<Image>(true))
                {
                    if (img.name == "Fill") { fill = img; img.color = Gold; }
                    else img.color = new Color(1f, 1f, 1f, 0.08f);
                }
            }

            var tunnel = overlay.GetComponent<DimensionTunnel>();
            if (tunnel == null) tunnel = overlay.gameObject.AddComponent<DimensionTunnel>();
            tunnel.Configure(bg, rings, fill);
            EditorUtility.SetDirty(tunnel);
        }
        #endregion

        #region Screenshots (verifikasi visual, butuh grafis: jangan pakai -nographics)
        public static void CaptureFromCommandLine()
        {
            try
            {
                Capture();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("Multiverse/Capture Nexus Screenshots", false, 3)]
        public static void Capture()
        {
            EditorSceneManager.OpenScene(SCENE_NEXUS, OpenSceneMode.Single);
            Directory.CreateDirectory(SHOT_DIR);
            var cam = Camera.main;
            ShaderUtil.allowAsyncCompilation = false; // tanpa ini frame pertama memakai shader placeholder

            // 0. Persis yang terlihat di Editor sebelum Play ditekan.
            Shot(cam, "_warmup.png");
            Shot(cam, "0_edit.png");

            string resonating = null;
            foreach (var p in UnityEngine.Object.FindObjectsOfType<Portal>())
                if (p.Info != null && p.Info.isEnabled) { resonating = p.GameId; break; }
            foreach (var p in UnityEngine.Object.FindObjectsOfType<Portal>()) p.Refresh(resonating, null);

            Shot(cam, "_warmup.png");
            File.Delete(Path.Combine(SHOT_DIR, "_warmup.png"));

            // 1. Framing gameplay di spawn (posisi edit-mode dari builder).
            Shot(cam, "1_spawn.png");

            // 2. Framing dekat portal pertama dengan panel preview terlihat.
            var portal = UnityEngine.Object.FindObjectsOfType<Portal>().OrderBy(p => p.name).First();
            var preview = portal.GetComponentInChildren<CanvasGroup>();
            preview.alpha = 1f;
            Vector3 focus = Vector3.Lerp(portal.SpawnPoint.position, portal.transform.position, 0.35f);
            Quaternion rot = Quaternion.Euler(35f, 0f, 0f);
            cam.transform.SetPositionAndRotation(focus - rot * Vector3.forward * 8f + Vector3.up * 0.8f, rot);
            preview.transform.rotation = Quaternion.LookRotation(preview.transform.position - cam.transform.position);
            Shot(cam, "2_portal.png");

            // 3. Wide shot ala Title.
            Quaternion wide = Quaternion.Euler(28f, 20f, 0f);
            cam.transform.SetPositionAndRotation(-(wide * Vector3.forward) * 26f + Vector3.up * 0.8f, wide);
            preview.alpha = 0f;
            Shot(cam, "3_wide.png");
            Debug.Log($"[NexusBuilder] Screenshot tersimpan di {Path.GetFullPath(SHOT_DIR)}");
        }

        private static void Shot(Camera cam, string file)
        {
            const int w = 1600, h = 900;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(SHOT_DIR, file), tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }
        #endregion

        #region Helpers
        private sealed class Mats
        {
            public readonly Material Floor;
            public readonly Material Obsidian;
            public readonly Material ObsidianLight;
            public readonly Material GoldGlow = Lit("M_Nexus_GoldGlow", Gold * 0.5f, 0.6f, Gold * 0.7f);
            public readonly Material CoreCrystal = Lit("M_Nexus_CoreCrystal", Gold, 0.9f, Gold * 0.9f);
            public readonly Material Wanderer = Lit("M_Nexus_Wanderer", Hex("D9D2E6"), 0.3f);
            // Warna dan emisi diatur per portal lewat MaterialPropertyBlock; keyword _EMISSION wajib aktif.
            public readonly Material PortalSurface = Lit("M_Nexus_PortalSurface", Color.gray, 0.2f, Color.black);
            public readonly Material PortalAccent = Lit("M_Nexus_PortalAccent", Hex("1A1622"), 0.5f, Color.black);

            public Mats()
            {
                var tileAlbedo = EnsureTexture($"{TEX_DIR}/Tiles141_1K-JPG_Color.jpg", false);
                var tileNormal = EnsureTexture($"{TEX_DIR}/Tiles141_1K-JPG_NormalGL.jpg", true);
                var rockAlbedo = EnsureTexture($"{TEX_DIR}/Rock062_1K-JPG_Color.jpg", false);
                var rockNormal = EnsureTexture($"{TEX_DIR}/Rock062_1K-JPG_NormalGL.jpg", true);

                Floor = LitTextured($"{ART_MAT_DIR}/M_Nexus_Floor.mat", new Color(0.21f, 0.18f, 0.33f), 0.52f,
                    tileAlbedo, tileNormal, 0.8f, new Vector2(9f, 9f));
                Obsidian = LitTextured($"{MAT_DIR}/M_Nexus_Obsidian.mat", new Color(0.54f, 0.45f, 0.93f), 0.4f,
                    rockAlbedo, rockNormal, 0.85f, new Vector2(2f, 2f));
                ObsidianLight = LitTextured($"{MAT_DIR}/M_Nexus_ObsidianLight.mat", new Color(0.78f, 0.68f, 1.0f), 0.35f,
                    rockAlbedo, rockNormal, 0.75f, new Vector2(2f, 2f));

                var swirlTex = EnsurePortalSwirlTexture($"{TEX_DIR}/T_Nexus_PortalSwirl.png");
                PortalSurface.SetTexture("_BaseMap", swirlTex);
                PortalSurface.SetTexture("_EmissionMap", swirlTex);
                EditorUtility.SetDirty(PortalSurface);
            }
        }

        private static Texture2D EnsurePortalSwirlTexture(string path)
        {
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                const int size = 256;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float u = x / (float)size;
                        float v = y / (float)size;
                        // Tileable di sumbu V (sin/cos) agar guliran _BaseMap_ST.w mulus tanpa garis sambungan.
                        float angle = v * Mathf.PI * 2f;
                        float nx = Mathf.Cos(angle) * 1.4f + u * 3.5f;
                        float ny = Mathf.Sin(angle) * 1.4f + u * 3.5f;
                        float n1 = Mathf.PerlinNoise(nx + 4.2f, ny + 7.1f);
                        float n2 = Mathf.PerlinNoise(nx * 2.1f + 1.3f, ny * 2.1f + 9.8f);
                        float val = Mathf.Clamp01(0.25f + 0.75f * (0.65f * n1 + 0.35f * n2));
                        tex.SetPixel(x, y, new Color(val, val, val, 1f));
                    }
                }
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            return EnsureTexture(path, false);
        }

        private static Texture2D EnsureTexture(string path, bool isNormal)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                bool dirty = false;
                var targetType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (imp.textureType != targetType) { imp.textureType = targetType; dirty = true; }
                if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; dirty = true; }
                if (imp.textureCompression != TextureImporterCompression.Compressed)
                {
                    imp.textureCompression = TextureImporterCompression.Compressed;
                    dirty = true;
                }
                if (!imp.mipmapEnabled) { imp.mipmapEnabled = true; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material LitTextured(string path, Color baseColor, float smoothness, Texture2D albedo,
            Texture2D normal, float bumpScale, Vector2 tiling)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTextureScale("_BaseMap", tiling);
            if (normal != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material Lit(string name, Color baseColor, float smoothness, Color? emission = null)
        {
            Directory.CreateDirectory(MAT_DIR);
            string path = $"{MAT_DIR}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        // Cakram 96 sisi. Cylinder bawaan hanya 20 sisi (tepi platform tampak bersudut) dan CapsuleCollider-nya
        // melebar jadi kubah, sehingga pemain tergelincir naik. Ukurannya sama dengan Cylinder bawaan.
        private static GameObject Disc(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool solid = false)
        {
            var go = Prim(PrimitiveType.Cylinder, name, parent, pos, scale, mat);
            NoCollider(go);
            go.GetComponent<MeshFilter>().sharedMesh = DiscMesh();
            if (solid) go.AddComponent<MeshCollider>().sharedMesh = DiscMesh();
            return go;
        }

        private static Mesh DiscMesh()
        {
            const string path = "Assets/_Project/Nexus/Art/Models/Disc96.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;

            const int n = 96;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var p = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
                v.Add(p + Vector3.down); v.Add(p + Vector3.up);
                uv.Add(new Vector2(i * 8f / n, 0f)); uv.Add(new Vector2(i * 8f / n, 1f));
                if (i == n) break;
                int k = i * 2;
                tri.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
            }
            foreach (float y in new[] { 1f, -1f })
            {
                int c = v.Count;
                v.Add(Vector3.up * y); uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2f / n;
                    v.Add(new Vector3(Mathf.Cos(a) * 0.5f, y, Mathf.Sin(a) * 0.5f));
                    uv.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.5f + Vector2.one * 0.5f);
                    int p = c + 1 + i, q = c + 1 + (i + 1) % n;
                    tri.AddRange(y > 0f ? new[] { c, q, p } : new[] { c, p, q });
                }
            }
            mesh = new Mesh { name = "Disc96" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static void NoCollider(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
        }

        private static RectTransform UIRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        private static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        private static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static CanvasGroup Group(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color bg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            go.transform.SetParent(parent, false);
            Anchor((RectTransform)go.transform, anchor, pos, size);
            go.GetComponent<Image>().color = bg;
            var g = go.GetComponent<CanvasGroup>();
            g.alpha = 0f;
            g.interactable = false;
            g.blocksRaycasts = false;
            return g;
        }

        private static TMP_FontAsset EnsureDisplayFont()
        {
            string fontAssetPath = $"{FONT_DIR}/Cinzel-Bold SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontAssetPath);
            if (existing != null) return existing;

            string ttfPath = $"{FONT_DIR}/Cinzel-Bold.ttf";
            var font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (font == null) return null;

            var fontAsset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
            string ascii = new string(Enumerable.Range(32, 95).Select(i => (char)i).ToArray());
            fontAsset.TryAddCharacters(ascii, out _);
            fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;

            AssetDatabase.CreateAsset(fontAsset, fontAssetPath);
            if (fontAsset.atlasTextures != null && fontAsset.atlasTextures.Length > 0 && fontAsset.atlasTextures[0] != null)
            {
                fontAsset.atlasTextures[0].name = "Cinzel-Bold SDF Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTextures[0], fontAsset);
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = "Cinzel-Bold SDF Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        private static TextMeshProUGUI MakeText(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align, FontStyles style = FontStyles.Normal, TMP_FontAsset font = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            if (font != null) t.font = font;
            t.enableWordWrapping = true;
            t.raycastTarget = false;
            return t;
        }

        private static Button MakeButton(string name, Transform parent, Vector2 pos, Vector2 size, out TextMeshProUGUI label, string text, float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Anchor((RectTransform)go.transform, new Vector2(0.5f, 0.5f), pos, size);
            ((RectTransform)go.transform).pivot = new Vector2(0.5f, 0.5f);
            // ColorTint mengalikan warna Image; Image dibuat putih agar warna state tampil apa adanya.
            go.GetComponent<Image>().color = Color.white;
            var btn = go.GetComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Hex("2A2338");
            colors.highlightedColor = Hex("5A4A2C");
            colors.selectedColor = Hex("2A2338");
            colors.pressedColor = Hex("3E3320");
            colors.disabledColor = new Color(0.08f, 0.07f, 0.11f, 0.6f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            label = MakeText("Label", go.transform, text, fontSize, Color.white, TextAlignmentOptions.Center);
            Stretch(label.rectTransform, new Vector2(10f, 6f), new Vector2(-10f, -6f));
            return btn;
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;
        #endregion
    }
}
#endif
