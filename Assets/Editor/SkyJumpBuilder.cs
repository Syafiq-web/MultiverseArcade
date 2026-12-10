using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MultiverseArcade.Core;
using MultiverseArcade.Syafiq.SkyJump;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace MultiverseArcade.EditorTools
{
    /// <summary>
    /// Membangun scene Game_Syafiq (Lompat Awan). Hanya jalan lewat menu atau -executeMethod;
    /// edit manual di scene akan hilang saat builder dijalankan ulang.
    /// </summary>
    public static class SkyJumpBuilder
    {
        private const string Root = "Assets/Games/Syafiq";
        private const string ScenePath = Root + "/Scenes/Game_Syafiq.unity";
        private const string ModelDir = Root + "/Models/SkyJump";
        private const string AudioDir = Root + "/Audio/SkyJump";
        private const string MaterialDir = Root + "/Materials/SkyJump";
        private const string FontDir = Root + "/Fonts/SkyJump";
        private const string Unlit = "Universal Render Pipeline/Unlit";
        private const float CameraDistance = 21f;

        private static TMP_FontAsset _font;

        [MenuItem("Multiverse/Build Lompat Awan", false, 1)]
        public static void BuildFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
        }

        public static void BuildFromCommandLine()
        {
            try
            {
                Build();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void Build()
        {
            Directory.CreateDirectory(MaterialDir);
            AssetDatabase.Refresh();
            _font = EnsureFont();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLight();
            SkyCamera cam = BuildCamera();
            JumperController jumper = BuildNimbo();
            PlatformSpawner spawner = BuildSpawner();
            SkyJumpHUD hud = BuildHud();

            var game = new GameObject("SkyJumpGame").AddComponent<SkyJumpGame>();
            game.Configure(jumper, spawner, cam, hud);
            game.ConfigureAudio(
                new[] { Clip("sfx_sky_bounce_1"), Clip("sfx_sky_bounce_2"), Clip("sfx_sky_bounce_3") },
                Clip("sfx_sky_spring"), Clip("sfx_sky_vanish"),
                new[] { Clip("sfx_sky_crystal_1"), Clip("sfx_sky_crystal_2") },
                Clip("sfx_sky_countdown"), Clip("sfx_sky_start"), Clip("sfx_sky_gameover"));

            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule), typeof(SingleEventSystem));

            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException($"Gagal menyimpan {ScenePath}");
            AssetDatabase.SaveAssets();
            Debug.Log($"[SkyJumpBuilder] Scene Lompat Awan tersimpan di {ScenePath}");
        }

        // ---------------------------------------------------------------- Dunia

        private static void BuildLight()
        {
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = Hex("FFF1DC");
            light.intensity = 1.05f;
            light.shadows = LightShadows.None;
            light.transform.rotation = Quaternion.Euler(42f, 28f, 0f);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("B9B4E6");
            RenderSettings.ambientEquatorColor = Hex("9A8FC4");
            RenderSettings.ambientGroundColor = Hex("7C6FA8");
        }

        private static SkyCamera BuildCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(0f, 4.2f, -CameraDistance);
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.fieldOfView = 35f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 80f;
            go.AddComponent<UniversalAdditionalCameraData>();
            go.AddComponent<AudioListener>();

            // Dinding sisi menutupi Nimbo saat berpindah dari satu tepi ke tepi seberang.
            Material wallMat = Mat("M_Sky_Wall", Color.white, Unlit);
            Material bankMat = Mat("M_Sky_Bank", Color.white);
            var walls = new List<Renderer>();
            var clouds = new List<Transform>();
            var bankRenderers = new List<Renderer>();
            var bankRoot = new GameObject("CloudBanks").transform;
            const int rows = 14;
            const float step = 1.3f;
            foreach (float side in new[] { -1f, 1f })
            {
                var wall = Prim(PrimitiveType.Quad, "Wall", go.transform,
                    new Vector3(side * 16f, 0f, CameraDistance - 1.5f), new Vector3(20f, 30f, 1f), wallMat);
                walls.Add(wall.GetComponent<Renderer>());
                for (int i = 0; i < rows; i++)
                {
                    float jitter = Mathf.Sin(i * 2.4f + side) * 0.35f;
                    Transform cloud = Model($"Cloud_{i % 3 + 1}", "BankCloud", bankRoot, new Vector3(5f, 1.9f, 1.8f), bankMat);
                    cloud.position = new Vector3(side * (7.9f + jitter), -5f + i * step, -2f);
                    // Gumpalan kecil menghadap ke dalam, supaya tepinya terbaca sebagai awan.
                    if (side > 0f) cloud.rotation = Quaternion.Euler(0f, 180f, 0f);
                    clouds.Add(cloud);
                    bankRenderers.AddRange(cloud.GetComponentsInChildren<Renderer>());
                }
            }

            var sky = go.AddComponent<SkyCamera>();
            sky.Configure(cam, new[] { Hex("F0A58F"), Hex("A678B8"), Hex("3E3A86"), Hex("1E2058"), Hex("0B0B22") },
                clouds.ToArray(), rows * step, bankRenderers.ToArray(), walls.ToArray());
            return sky;
        }

        private static JumperController BuildNimbo()
        {
            Material mint = Mat("M_Nimbo_Body", Hex("8FE3C8"));
            Material belly = Mat("M_Nimbo_Belly", Hex("D9FBEF"));
            Material dark = Mat("M_Nimbo_Dark", Hex("17332C"));
            Material pink = Mat("M_Nimbo_Cheek", Hex("F59AB5"));
            Material white = Mat("M_Nimbo_Shine", Color.white, Unlit);

            var root = new GameObject("Nimbo").transform;
            Transform visual = Empty("Visual", root, Vector3.zero);
            Prim(PrimitiveType.Sphere, "Body", visual, new Vector3(0f, 0.56f, 0f), new Vector3(1f, 1.12f, 0.95f), mint);
            Prim(PrimitiveType.Sphere, "Belly", visual, new Vector3(0f, 0.38f, -0.13f), new Vector3(0.68f, 0.6f, 0.74f), belly);
            foreach (float s in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Sphere, "Eye", visual, new Vector3(s * 0.18f, 0.72f, -0.42f), new Vector3(0.14f, 0.19f, 0.1f), dark);
                Prim(PrimitiveType.Sphere, "Shine", visual, new Vector3(s * 0.18f - 0.025f, 0.765f, -0.468f), Vector3.one * 0.05f, white);
                Prim(PrimitiveType.Sphere, "Cheek", visual, new Vector3(s * 0.32f, 0.59f, -0.36f), new Vector3(0.14f, 0.09f, 0.08f), pink);
                Prim(PrimitiveType.Sphere, "Hand", visual, new Vector3(s * 0.52f, 0.46f, -0.08f), new Vector3(0.24f, 0.3f, 0.24f), mint);
                Prim(PrimitiveType.Sphere, "Foot", visual, new Vector3(s * 0.22f, 0.08f, -0.08f), new Vector3(0.3f, 0.18f, 0.36f), mint);
            }
            Prim(PrimitiveType.Sphere, "Mouth", visual, new Vector3(0f, 0.6f, -0.46f), new Vector3(0.1f, 0.06f, 0.06f), dark);

            Transform crest = Empty("Crest", visual, new Vector3(0f, 1.06f, 0f));
            Prim(PrimitiveType.Sphere, "Puff1", crest, new Vector3(0f, 0.08f, 0f), Vector3.one * 0.3f, mint);
            Prim(PrimitiveType.Sphere, "Puff2", crest, new Vector3(0.07f, 0.25f, 0f), Vector3.one * 0.22f, mint);
            Prim(PrimitiveType.Sphere, "Puff3", crest, new Vector3(0.18f, 0.33f, 0f), Vector3.one * 0.14f, mint);

            Transform rocket = BuildRocket(visual);
            rocket.localPosition = new Vector3(0f, 0.5f, 0.75f);
            rocket.localScale = Vector3.one * 1.9f;
            rocket.gameObject.SetActive(false);

            var jumper = root.gameObject.AddComponent<JumperController>();
            jumper.Configure(visual, crest, rocket.gameObject);
            return jumper;
        }

        private static Transform BuildRocket(Transform parent)
        {
            Material body = Mat("M_Rocket_Body", Hex("FFF3E0"));
            Material red = Mat("M_Rocket_Red", Hex("E8583F"));
            Material glass = Mat("M_Rocket_Window", Hex("3F7FC4"));
            Material flame = Mat("M_Rocket_Flame", Hex("FFC247"), Unlit);

            Transform root = Empty("Rocket", parent, Vector3.zero);
            Prim(PrimitiveType.Capsule, "Body", root, Vector3.zero, new Vector3(0.48f, 0.5f, 0.48f), body);
            Prim(PrimitiveType.Sphere, "Nose", root, new Vector3(0f, 0.36f, 0f), new Vector3(0.44f, 0.5f, 0.44f), red);
            Prim(PrimitiveType.Sphere, "Window", root, new Vector3(0f, 0.02f, -0.2f), new Vector3(0.2f, 0.2f, 0.12f), glass);
            foreach (float s in new[] { -1f, 1f })
            {
                var fin = Prim(PrimitiveType.Cube, "Fin", root, new Vector3(s * 0.27f, -0.32f, 0f), new Vector3(0.1f, 0.34f, 0.2f), red);
                fin.transform.localRotation = Quaternion.Euler(0f, 0f, s * 24f);
            }
            Prim(PrimitiveType.Sphere, "Flame", root, new Vector3(0f, -0.62f, 0f), new Vector3(0.26f, 0.5f, 0.26f), flame);
            return root;
        }

        private static PlatformSpawner BuildSpawner()
        {
            // Urut sesuai PlatformKind: Normal, Moving, Spring, Vanishing.
            Material[] mats =
            {
                Mat("M_Cloud_Normal", Hex("FFFFFF")),
                Mat("M_Cloud_Moving", Hex("8CC7F5")),
                Mat("M_Cloud_Spring", Hex("FFE3A3")),
                Mat("M_Cloud_Vanishing", Hex("E3A0D8"))
            };

            var root = new GameObject("PlatformSpawner").transform;
            var platform = new GameObject("PlatformTemplate").AddComponent<Platform>();
            platform.transform.SetParent(root, false);
            // Lebar dasar 1 unit: Platform mengalikan skala x dengan lebar pijakan.
            Transform cloud = Empty("Cloud", platform.transform, Vector3.zero);
            Transform mesh = Model("Cloud_1", "Mesh", cloud, new Vector3(1.06f, 0.85f, 1.2f), mats[0]);
            // Digeser ke belakang agar awan tidak pernah menutupi Nimbo saat ia melewatinya dari bawah.
            mesh.localPosition = new Vector3(0f, -0.33f, 1.1f);
            Transform spring = Model("Bouncer", "Spring", platform.transform, new Vector3(0.95f, 0.7f, 0.95f), null);
            spring.localPosition = new Vector3(0f, 0.08f, 0.95f);
            platform.Configure(cloud, cloud.GetComponentsInChildren<Renderer>(), spring.gameObject, mats);
            platform.gameObject.SetActive(false);

            var pickup = new GameObject("PickupTemplate").AddComponent<SkyPickup>();
            pickup.transform.SetParent(root, false);
            Transform gem = Model("Gem_Pink", "Crystal", pickup.transform, new Vector3(0.68f, 1f, 0.68f), Mat("M_Crystal", Hex("38E0D0")));
            Transform rocket = BuildRocket(pickup.transform);
            rocket.localScale = Vector3.one * 1.3f;
            pickup.Configure(gem.gameObject, rocket.gameObject);
            pickup.gameObject.SetActive(false);

            var spawner = root.gameObject.AddComponent<PlatformSpawner>();
            spawner.Configure(platform, pickup);
            return spawner;
        }

        // ---------------------------------------------------------------- UI

        private static SkyJumpHUD BuildHud()
        {
            var go = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var top = new Vector2(0.5f, 1f);
            var middle = new Vector2(0.5f, 0.5f);
            var play = Group("Play", go.transform);
            var score = Text("Score", play.transform, "0", 104f, Color.white, top, new Vector2(0f, -78f), new Vector2(700f, 120f));
            var details = Text("Details", play.transform, "", 34f, Hex("FFF1DC"), top, new Vector2(0f, -150f), new Vector2(700f, 50f));
            var message = Text("Message", play.transform, "", 72f, Color.white, top, new Vector2(0f, -250f), new Vector2(1000f, 150f));
            // Garis tepi gelap: teks putih tetap terbaca saat awan putih lewat di belakangnya.
            foreach (var t in new[] { score, details, message }) t.fontSharedMaterial = OutlineMaterial();

            var result = Group("Result", go.transform);
            result.alpha = 0f;
            result.interactable = result.blocksRaycasts = false;
            result.gameObject.AddComponent<Image>().color = new Color(0.07f, 0.06f, 0.16f, 0.55f);

            var card = new GameObject("Card", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            card.SetParent(result.transform, false);
            card.sizeDelta = new Vector2(620f, 700f);
            Round(card.GetComponent<Image>(), Hex("FFF8EE"), 0.12f);

            Color ink = Hex("352C63");
            var title = Text("Title", card, "", 54f, ink, middle, new Vector2(0f, 270f), new Vector2(560f, 70f));
            var total = Text("Total", card, "", 150f, Hex("D8603F"), middle, new Vector2(0f, 145f), new Vector2(560f, 170f));
            var info = Text("Info", card, "", 34f, Hex("6A5F96"), middle, new Vector2(0f, -25f), new Vector2(560f, 160f));
            Button replay = MakeButton("Replay", card, "Main lagi", new Vector2(0f, -175f), ink, Color.white);
            Button exit = MakeButton("Exit", card, "Kembali ke Nexus", new Vector2(0f, -275f), Hex("E9DFF5"), ink);

            var hud = go.AddComponent<SkyJumpHUD>();
            hud.Configure(play, score, details, message, result, card, title, total, info, replay, exit);
            return hud;
        }

        private static CanvasGroup Group(string name, Transform parent)
        {
            var rt = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt.GetComponent<CanvasGroup>();
        }

        private static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
            Vector2 anchor, Vector2 position, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyles.Bold;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = box;
            return t;
        }

        private static Button MakeButton(string name, Transform parent, string label, Vector2 position, Color fill, Color ink)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = position;
            rt.sizeDelta = new Vector2(460f, 82f);
            Round(go.GetComponent<Image>(), fill, 0.16f);

            var button = go.GetComponent<Button>();
            // Tanpa navigasi: Spasi/Enter ditangani SkyJumpGame, supaya tidak terpicu dua kali.
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.highlightedColor = new Color(0.86f, 0.86f, 0.86f);
            colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            Text("Label", go.transform, label, 36f, ink, new Vector2(0.5f, 0.5f), Vector2.zero, rt.sizeDelta);
            return button;
        }

        private static void Round(Image image, Color color, float cornerDensity)
        {
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = cornerDensity;
            image.color = color;
        }

        private static TMP_FontAsset EnsureFont()
        {
            string path = $"{FontDir}/Baloo2 SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;

            var asset = TMP_FontAsset.CreateFontAsset(Load<Font>($"{FontDir}/Baloo2-wght.ttf"), 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
            string ascii = new string(Enumerable.Range(32, 95).Select(i => (char)i).ToArray());
            if (!asset.TryAddCharacters(ascii, out string missing)) Debug.LogWarning($"[SkyJumpBuilder] Glyph hilang: {missing}");
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(asset, path);
            asset.atlasTextures[0].name = "Baloo2 SDF Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.material.name = "Baloo2 SDF Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        private static Material OutlineMaterial()
        {
            string path = $"{FontDir}/Baloo2 SDF Outline.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(_font.material);
            mat.EnableKeyword("OUTLINE_ON");
            mat.SetFloat("_FaceDilate", 0.15f);
            mat.SetFloat("_OutlineWidth", 0.22f);
            mat.SetColor("_OutlineColor", Hex("2A2352"));
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ---------------------------------------------------------------- Alat bantu

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new FileNotFoundException($"Aset tidak ditemukan: {path}");
            return asset;
        }

        private static AudioClip Clip(string name) => Load<AudioClip>($"{AudioDir}/{name}.ogg");

        private static Color Hex(string hex) =>
            ColorUtility.TryParseHtmlString("#" + hex, out Color c) ? c : throw new ArgumentException(hex);

        private static Material Mat(string name, Color color, string shader = "Universal Render Pipeline/Lit")
        {
            string path = $"{MaterialDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Transform Empty(string name, Transform parent, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>Model FBX yang dipusatkan dan diskalakan agar pas di kotak size, apa pun satuan aslinya.</summary>
        private static Transform Model(string model, string name, Transform parent, Vector3 size, Material mat)
        {
            Transform holder = Empty(name, null, Vector3.zero);
            Transform fit = Empty("Fit", holder, Vector3.zero);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"{ModelDir}/{model}.fbx"));
            go.transform.SetParent(fit, true);
            var renderers = go.GetComponentsInChildren<Renderer>();
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            go.transform.position -= b.center;
            fit.localScale = new Vector3(size.x / b.size.x, size.y / b.size.y, size.z / b.size.z);
            if (mat != null)
                foreach (var r in renderers) r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
            holder.SetParent(parent, false);
            return holder;
        }
    }
}
