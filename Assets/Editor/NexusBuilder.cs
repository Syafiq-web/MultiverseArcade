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
        private const string SHOT_DIR = "Logs/NexusShots";

        private const float PortalRadius = 8.5f;
        private static readonly Vector3 SpawnPadPos = new Vector3(0f, 0f, -9.5f);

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
            if (registry == null) throw new InvalidOperationException($"GameRegistry tidak ditemukan di {REGISTRY_PATH}. Jalankan Multiverse/Build Hub dulu.");

            EnsureGameInfoDefaults(registry);
            var mats = new Mats();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupEnvironment();

            Transform coreCrystal = BuildPlatform(mats);
            Transform spawnPad = BuildSpawnPad(mats);
            Portal[] portals = BuildPortals(registry, mats);
            BuildKiosk("PrizeCounter", "Prize Counter", new Vector3(-8f, 0f, -7.5f), mats);
            BuildKiosk("Terminal", "Terminal", new Vector3(8f, 0f, -7.5f), mats);

            WandererController wanderer = BuildWanderer(spawnPad, mats);
            NexusCamera cam = BuildCamera(wanderer.transform);
            BuildUI(out var hud, out var quickJump, out var title, out var esc, out var resume, out var quit,
                out var rewardPanel, out var flash);
            BuildEventSystem();
            Volume diveVolume = BuildVolumes();

            var flowGo = new GameObject("_NexusFlow");
            var transitions = flowGo.AddComponent<NexusTransitions>();
            transitions.Configure(cam, wanderer, flash, diveVolume, coreCrystal, rewardPanel, hud);
            var flow = flowGo.AddComponent<NexusFlow>();
            flow.Configure(wanderer, cam, spawnPad, portals, hud, quickJump, title, esc, resume, quit, transitions);

            Directory.CreateDirectory(Path.GetDirectoryName(SCENE_NEXUS));
            EditorSceneManager.SaveScene(scene, SCENE_NEXUS);

            RegisterInBuildSettings();
            WireBootstrap();
            AssetDatabase.SaveAssets();
            Debug.Log("[NexusBuilder] Nexus greybox selesai dibangun.");
        }

        #region Data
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
                if (info == null || !string.IsNullOrEmpty(info.ownerName)) continue;
                if (defaults.TryGetValue(info.id, out var d))
                {
                    info.ownerName = d.owner;
                    info.themeColor = d.color;
                }
                if (info.id == "syafiq" && (info.sigilThresholds == null || info.sigilThresholds.All(t => t <= 0)))
                {
                    // Arena Clash: skor = eliminasi tim x 100, maksimum 1000 (10 eliminasi).
                    info.sigilThresholds = new[] { 300, 600, 1000 };
                    info.scoreLabel = "Points";
                }
                EditorUtility.SetDirty(info);
            }
        }
        #endregion

        #region World
        private static void SetupEnvironment()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("6A5A8C");
            RenderSettings.ambientEquatorColor = Hex("3E3354");
            RenderSettings.ambientGroundColor = Hex("15111E");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = Void;
            RenderSettings.fogDensity = 0.012f;

            var sun = new GameObject("Key Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.86f, 0.7f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);

            var rim = new GameObject("Rim Light").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = Hex("6E5BC4");
            rim.intensity = 0.45f;
            rim.shadows = LightShadows.None;
            rim.transform.rotation = Quaternion.Euler(25f, 150f, 0f);
        }

        private static Transform BuildPlatform(Mats m)
        {
            var root = new GameObject("Platform").transform;

            // Cylinder bawaan memakai CapsuleCollider yang membulat; ganti MeshCollider agar lantai benar-benar datar.
            var floor = Prim(PrimitiveType.Cylinder, "Floor", root, new Vector3(0f, -0.2f, 0f), new Vector3(26f, 0.2f, 26f), m.Obsidian);
            UnityEngine.Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.AddComponent<MeshCollider>();

            var underside = Prim(PrimitiveType.Cylinder, "Underside", root, new Vector3(0f, -1.6f, 0f), new Vector3(22f, 1.2f, 22f), m.ObsidianLight);
            NoCollider(underside);
            var rimGlow = Prim(PrimitiveType.Cylinder, "RimGlow", root, new Vector3(0f, -0.42f, 0f), new Vector3(26.5f, 0.03f, 26.5f), m.GoldGlow);
            NoCollider(rimGlow);
            var inlay = Prim(PrimitiveType.Cylinder, "CoreInlay", root, new Vector3(0f, 0.005f, 0f), new Vector3(6.5f, 0.005f, 6.5f), m.ObsidianLight);
            NoCollider(inlay);

            var core = new GameObject("NexusCore").transform;
            core.SetParent(root);
            Prim(PrimitiveType.Cylinder, "Pedestal", core, new Vector3(0f, 0.3f, 0f), new Vector3(2.6f, 0.3f, 2.6f), m.ObsidianLight);
            var crystalRoot = new GameObject("CrystalRoot").transform;
            crystalRoot.SetParent(core, false);
            crystalRoot.localPosition = new Vector3(0f, 2.6f, 0f);
            crystalRoot.gameObject.AddComponent<NexusAmbientMotion>();
            var stretch = new GameObject("Stretch").transform;
            stretch.SetParent(crystalRoot, false);
            stretch.localScale = new Vector3(1f, 1.7f, 1f);
            // Kubus berdiri di salah satu sudutnya (35,26 derajat = arctan(1/sqrt2)) lalu diregangkan vertikal.
            var crystal = Prim(PrimitiveType.Cube, "Crystal", stretch, Vector3.zero, Vector3.one * 1.05f, m.CoreCrystal);
            crystal.transform.localRotation = Quaternion.Euler(45f, 0f, 35.26f);
            NoCollider(crystal);

            var glow = new GameObject("CoreLight").AddComponent<Light>();
            glow.transform.SetParent(core);
            glow.transform.localPosition = new Vector3(0f, 2.5f, 0f);
            glow.type = LightType.Point;
            glow.color = Gold;
            glow.intensity = 2.2f;
            glow.range = 9f;
            return crystalRoot;
        }

        private static Transform BuildSpawnPad(Mats m)
        {
            var pad = Prim(PrimitiveType.Cylinder, "SpawnPad", null, SpawnPadPos + new Vector3(0f, 0.02f, 0f), new Vector3(2.2f, 0.02f, 2.2f), m.GoldGlow);
            NoCollider(pad);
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

                // Permukaan portal: cakram vertikal (cylinder diputar 90 derajat di X).
                var surface = Prim(PrimitiveType.Cylinder, "Surface", t, new Vector3(0f, 2.05f, 0f), new Vector3(2.5f, 0.02f, 3.4f), m.PortalSurface);
                surface.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                NoCollider(surface);

                var ring = Prim(PrimitiveType.Cylinder, "ResonanceHalo", t, new Vector3(0f, 2.05f, -0.12f), new Vector3(3.9f, 0.01f, 3.9f), m.PortalAccent);
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                NoCollider(ring);

                // Dinding tak terlihat di bukaan portal: pemain tidak bisa berjalan menembus.
                var block = portalGo.AddComponent<BoxCollider>();
                block.center = new Vector3(0f, 2f, 0f);
                block.size = new Vector3(2.7f, 4f, 0.4f);

                var spawn = new GameObject("SpawnPoint").transform;
                spawn.SetParent(t);
                spawn.localPosition = new Vector3(0f, 0.05f, 2.4f);
                spawn.localRotation = Quaternion.identity;

                BuildPortalPreview(t, info, out var group, out var title, out var details);

                var portal = portalGo.AddComponent<Portal>();
                portal.Configure(info, surface.GetComponent<Renderer>(),
                    new[] { stripL.GetComponent<Renderer>(), stripR.GetComponent<Renderer>(), stripT.GetComponent<Renderer>(), ring.GetComponent<Renderer>() },
                    ring.transform, spawn, group, title, details);
                result.Add(portal);
            }
            return result.ToArray();
        }

        private static void BuildPortalPreview(Transform portal, GameInfo info, out CanvasGroup group,
            out TextMeshProUGUI title, out TextMeshProUGUI details)
        {
            var canvasGo = new GameObject("Preview", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            canvasGo.transform.SetParent(portal, false);
            // Di samping portal, setinggi mata: tetap di dalam frame kamera gameplay (pitch 35, jarak 8).
            canvasGo.transform.localPosition = new Vector3(2.9f, 2.3f, 1.2f);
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

        private static void BuildKiosk(string name, string label, Vector3 pos, Mats m)
        {
            var root = new GameObject(name).transform;
            root.position = pos;
            root.rotation = Quaternion.LookRotation(-new Vector3(pos.x, 0f, pos.z).normalized);
            Prim(PrimitiveType.Cube, "Counter", root, new Vector3(0f, 0.55f, 0f), new Vector3(1.8f, 1.1f, 0.9f), m.ObsidianLight);
            var top = Prim(PrimitiveType.Cube, "Top", root, new Vector3(0f, 1.12f, 0f), new Vector3(1.9f, 0.04f, 1f), m.GoldGlow);
            NoCollider(top);

            var canvasGo = new GameObject("Label", typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(root, false);
            canvasGo.transform.localPosition = new Vector3(0f, 1.9f, 0f);
            canvasGo.AddComponent<FaceCamera>();
            canvasGo.transform.localScale = Vector3.one * 0.01f;
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)canvasGo.transform).sizeDelta = new Vector2(300f, 60f);
            var t = MakeText("Text", canvasGo.transform, label, 30, Hex("B8B0C8"), TextAlignmentOptions.Center);
            Stretch(t.rectTransform, Vector2.zero, Vector2.zero);
        }

        private static WandererController BuildWanderer(Transform spawnPad, Mats m)
        {
            var go = new GameObject("Wanderer");
            go.transform.SetPositionAndRotation(spawnPad.position, Quaternion.identity);
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.7f;
            cc.radius = 0.38f;
            cc.center = new Vector3(0f, 0.85f, 0f);
            cc.stepOffset = 0.3f;

            // Visual dipisah dari collider (pivot di kaki) supaya lean tidak memutar collider.
            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            var body = Prim(PrimitiveType.Capsule, "Body", visual, new Vector3(0f, 0.8f, 0f), new Vector3(0.75f, 0.8f, 0.75f), m.Wanderer);
            NoCollider(body);
            var visor = Prim(PrimitiveType.Cube, "Visor", visual, new Vector3(0f, 1.25f, 0.3f), new Vector3(0.46f, 0.13f, 0.18f), m.GoldGlow);
            NoCollider(visor);
            var pack = Prim(PrimitiveType.Cube, "Pack", visual, new Vector3(0f, 0.95f, -0.34f), new Vector3(0.4f, 0.5f, 0.16f), m.ObsidianLight);
            NoCollider(pack);

            var wc = go.AddComponent<WandererController>();
            wc.Configure(visual);
            return wc;
        }

        private static NexusCamera BuildCamera(Transform target)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Void;
            cam.fieldOfView = 50f;
            cam.farClipPlane = 200f;
            var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
            urp.renderShadows = true;
            urp.renderPostProcessing = true;
            camGo.AddComponent<AudioListener>();

            // Posisi edit-mode = framing gameplay di spawn; runtime dihitung NexusCamera.
            Quaternion rot = Quaternion.Euler(35f, 0f, 0f);
            camGo.transform.SetPositionAndRotation(target.position - rot * Vector3.forward * 8f + Vector3.up * 0.8f, rot);

            var nc = camGo.AddComponent<NexusCamera>();
            nc.Configure(target);
            return nc;
        }
        #endregion

        #region UI
        private static void BuildUI(out NexusHUD hud, out QuickJumpMenu quickJump, out CanvasGroup titleGroup,
            out CanvasGroup escGroup, out Button resume, out Button quit, out RewardPanel rewardPanel, out Image flash)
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

            var hint = MakeText("ControlsHint", hudGo.transform, "WASD  Gerak      E  Masuk portal      Tab  Quick Jump      Esc  Menu", 20, Hex("8A8496"), TextAlignmentOptions.BottomLeft);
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

            // --- Esc menu ---
            escGroup = Group("EscMenu", root, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.035f, 0.027f, 0.055f, 0.8f));
            Stretch((RectTransform)escGroup.transform, Vector2.zero, Vector2.zero);
            var escTitle = MakeText("Title", escGroup.transform, "Nexus", 44, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Anchor(escTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 140f), new Vector2(500f, 70f));
            resume = MakeButton("Resume", escGroup.transform, new Vector2(0f, 30f), new Vector2(360f, 72f), out _, "Lanjut", 28);
            quit = MakeButton("Quit", escGroup.transform, new Vector2(0f, -60f), new Vector2(360f, 72f), out _, "Keluar", 28);

            // --- Title ---
            titleGroup = Group("Title", root, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            Stretch((RectTransform)titleGroup.transform, Vector2.zero, Vector2.zero);
            titleGroup.blocksRaycasts = false;
            var logo = MakeText("Logo", titleGroup.transform, "Multiverse Arcade", 108, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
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
            var rpTitle = MakeText("Title", rpCard, "", 40, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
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

        private static Volume BuildVolumes()
        {
            Directory.CreateDirectory(PROFILE_DIR);

            var baseProfile = Profile("NexusBase", p =>
            {
                var bloom = p.Add<Bloom>(true);
                bloom.intensity.Override(0.9f);
                bloom.threshold.Override(0.9f);
                bloom.scatter.Override(0.7f);
                var vignette = p.Add<Vignette>(true);
                vignette.intensity.Override(0.25f);
                vignette.smoothness.Override(0.45f);
                var color = p.Add<ColorAdjustments>(true);
                color.contrast.Override(8f);
                color.saturation.Override(6f);
            });
            var diveProfile = Profile("NexusDive", p =>
            {
                var lens = p.Add<LensDistortion>(true);
                lens.intensity.Override(-0.65f);
                lens.scale.Override(0.9f);
                var chroma = p.Add<ChromaticAberration>(true);
                chroma.intensity.Override(1f);
                var color = p.Add<ColorAdjustments>(true);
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
            foreach (var c in profile.components.ToList()) UnityEngine.Object.DestroyImmediate(c, true);
            profile.components.Clear();
            fill(profile);
            foreach (var c in profile.components)
            {
                c.name = c.GetType().Name;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static void BuildEventSystem()
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
            es.AddComponent<SingleEventSystem>();
        }
        #endregion

        #region Build settings & Bootstrap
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
            StyleLoadingOverlay(managers.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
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
            public readonly Material Obsidian = Lit("M_Nexus_Obsidian", NexusBuilder.Obsidian, 0.55f);
            public readonly Material ObsidianLight = Lit("M_Nexus_ObsidianLight", NexusBuilder.ObsidianLight, 0.35f);
            public readonly Material GoldGlow = Lit("M_Nexus_GoldGlow", Gold * 0.6f, 0.6f, Gold * 1.2f);
            public readonly Material CoreCrystal = Lit("M_Nexus_CoreCrystal", Gold, 0.9f, Gold * 0.9f);
            public readonly Material Wanderer = Lit("M_Nexus_Wanderer", Hex("D9D2E6"), 0.3f);
            // Warna dan emisi diatur per portal lewat MaterialPropertyBlock; keyword _EMISSION wajib aktif.
            public readonly Material PortalSurface = Lit("M_Nexus_PortalSurface", Color.gray, 0.95f, Color.black);
            public readonly Material PortalAccent = Lit("M_Nexus_PortalAccent", Hex("1A1622"), 0.5f, Color.black);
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

        private static TextMeshProUGUI MakeText(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align, FontStyles style = FontStyles.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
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
