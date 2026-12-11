using System.Collections.Generic;
using MultiverseArcade.Core;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace MultiverseArcade.Risa.EditorTools
{
    /// <summary>
    /// Membangun scene Game_Risa (Nyebrang) secara prosedural supaya semua aset
    /// tetap berada di Assets/Games/Risa dan tidak ada scene yang diedit manual.
    /// Jalankan lewat menu atau -executeMethod; tidak pernah otomatis saat project dibuka.
    /// </summary>
    public static class NyebrangSceneBuilder
    {
        private const string ScenePath = "Assets/Games/Risa/Scenes/Game_Risa.unity";
        private const string MaterialFolder = "Assets/Games/Risa/Materials";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string GameInfoPath = "Assets/_Project/Data/GameInfo_Risa.asset";

        private const float StartZ = -2f;
        private const float GoalZ = 8f;
        private const float RoadMinX = -12f;
        private const float RoadMaxX = 12f;

        [MenuItem("Tools/Multiverse Arcade/Rebuild Game Risa (Nyebrang)")]
        public static void BuildFromMenu()
        {
            Build();
            EditorUtility.DisplayDialog("Nyebrang", "Scene Game_Risa berhasil dibangun ulang.", "OK");
        }

        public static void BuildFromCommandLine()
        {
            try
            {
                Build();
                Debug.Log("NYEBRANG_BUILD_OK");
                EditorApplication.Exit(0);
            }
            catch (System.Exception ex)
            {
                Debug.LogError("NYEBRANG_BUILD_FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static void Build()
        {
            EnsureFolder(MaterialFolder);

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null)
                throw new System.InvalidOperationException("Font TMP tidak ditemukan: " + FontPath);

            var grass = Mat("Tanah_Rumput", new Color(0.18f, 0.31f, 0.22f), 0f, 0.25f);
            var sidewalk = Mat("Trotoar", new Color(0.63f, 0.61f, 0.56f), 0f, 0.3f);
            var road = Mat("Aspal", new Color(0.13f, 0.13f, 0.16f), 0f, 0.2f);
            var paint = Mat("Marka_Jalan", new Color(0.93f, 0.9f, 0.8f), 0f, 0.35f);
            var player = Mat("Pemain", new Color(0.91f, 0.36f, 0.62f), 0f, 0.45f);
            var accent = Mat("Aksen_Pemain", new Color(1f, 0.95f, 0.86f), 0f, 0.5f);
            var wheel = Mat("Ban", new Color(0.06f, 0.06f, 0.07f), 0f, 0.15f);
            var glass = Mat("Kaca_Mobil", new Color(0.09f, 0.13f, 0.19f), 0.6f, 0.85f);
            var gold = Mat("Koin", new Color(0.91f, 0.78f, 0.48f), 0.85f, 0.9f,
                new Color(0.55f, 0.4f, 0.12f));
            var trunk = Mat("Batang_Pohon", new Color(0.24f, 0.17f, 0.12f), 0f, 0.2f);
            var leaf = Mat("Daun", new Color(0.16f, 0.35f, 0.24f), 0f, 0.2f);
            var buildingA = Mat("Gedung_A", new Color(0.22f, 0.2f, 0.3f), 0f, 0.25f);
            var buildingB = Mat("Gedung_B", new Color(0.28f, 0.26f, 0.36f), 0f, 0.25f);
            var windowGlow = Mat("Jendela", new Color(0.95f, 0.82f, 0.55f), 0f, 0.6f,
                new Color(0.75f, 0.55f, 0.22f));

            var carBodies = new[]
            {
                Mat("Mobil_Merah", new Color(0.78f, 0.2f, 0.2f), 0.25f, 0.65f),
                Mat("Mobil_Biru", new Color(0.18f, 0.42f, 0.78f), 0.25f, 0.65f),
                Mat("Mobil_Kuning", new Color(0.87f, 0.66f, 0.18f), 0.25f, 0.65f),
                Mat("Mobil_Hijau", new Color(0.16f, 0.55f, 0.44f), 0.25f, 0.65f),
                Mat("Mobil_Ungu", new Color(0.42f, 0.28f, 0.62f), 0.25f, 0.65f)
            };

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.45f, 0.55f);

            CreateCamera();
            CreateLight();
            CreateEnvironment(grass, sidewalk, road, paint, trunk, leaf, buildingA, buildingB, windowGlow);
            var playerRoot = CreatePlayer(player, accent);

            var trafficRoot = new GameObject("Lalu_Lintas");
            var coinRoot = new GameObject("Koin");

            var managerGo = new GameObject("Nyebrang");
            var manager = managerGo.AddComponent<NyebrangGameManager>();
            var entry = managerGo.AddComponent<RisaGameEntry>();

            var hud = CreateHud(font);
            var bodies = new SerializedObject(manager);
            bodies.FindProperty("_player").objectReferenceValue = playerRoot.transform;
            bodies.FindProperty("_hud").objectReferenceValue = hud;
            bodies.FindProperty("_carsRoot").objectReferenceValue = trafficRoot.transform;
            bodies.FindProperty("_coinsRoot").objectReferenceValue = coinRoot.transform;
            bodies.FindProperty("_wheelMaterial").objectReferenceValue = wheel;
            bodies.FindProperty("_glassMaterial").objectReferenceValue = glass;
            bodies.FindProperty("_coinMaterial").objectReferenceValue = gold;

            var bodyArray = bodies.FindProperty("_carBodyMaterials");
            bodyArray.arraySize = carBodies.Length;
            for (int i = 0; i < carBodies.Length; i++)
                bodyArray.GetArrayElementAtIndex(i).objectReferenceValue = carBodies[i];

            bodies.ApplyModifiedPropertiesWithoutUndo();

            var entrySo = new SerializedObject(entry);
            entrySo.FindProperty("_game").objectReferenceValue = manager;
            entrySo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterSceneInBuildSettings();
            UpdateGameInfo();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void CreateCamera()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 15f, -12f);
            camGo.transform.rotation = Quaternion.Euler(52f, 0f, 0f);

            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.09f, 0.14f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 150f;

            camGo.AddComponent<AudioListener>();
        }

        private static void CreateLight()
        {
            var lightGo = new GameObject("Matahari");
            lightGo.transform.rotation = Quaternion.Euler(46f, -32f, 0f);

            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.94f, 0.84f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.7f;
        }

        private static void CreateEnvironment(Material grass, Material sidewalk, Material road, Material paint,
            Material trunk, Material leaf, Material buildingA, Material buildingB, Material windowGlow)
        {
            var root = new GameObject("Lingkungan").transform;

            Box(root, "Tanah", new Vector3(0f, -0.56f, 2f), new Vector3(70f, 1f, 60f), grass);
            Box(root, "Jalan", new Vector3(0f, -0.06f, 3f), new Vector3(28f, 0.12f, 8f), road);
            Box(root, "Trotoar_Dekat", new Vector3(0f, -0.02f, StartZ), new Vector3(34f, 0.16f, 2f), sidewalk);
            Box(root, "Trotoar_Jauh", new Vector3(0f, -0.02f, GoalZ), new Vector3(34f, 0.16f, 2f), sidewalk);

            // Marka putus-putus di antara lajur.
            for (int line = 1; line <= 3; line++)
            {
                float z = line * 2f;
                for (float x = -10.5f; x <= 10.5f; x += 2.5f)
                    Box(root, "Marka_Lajur", new Vector3(x, 0.006f, z), new Vector3(1.2f, 0.02f, 0.12f), paint);
            }

            // Garis tepi jalan.
            Box(root, "Garis_Tepi_Bawah", new Vector3(0f, 0.006f, -0.92f), new Vector3(28f, 0.02f, 0.14f), paint);
            Box(root, "Garis_Tepi_Atas", new Vector3(0f, 0.006f, 6.92f), new Vector3(28f, 0.02f, 0.14f), paint);

            // Zebra cross di jalur awal pemain.
            for (float z = -0.6f; z <= 6.6f; z += 1.05f)
                Box(root, "Zebra", new Vector3(0f, 0.008f, z), new Vector3(4.2f, 0.02f, 0.5f), paint);

            // Pagar pembatas tipis di sisi jauh agar tepi jalan terbaca.
            Box(root, "Batas_Jauh", new Vector3(0f, 0.35f, 9.2f), new Vector3(28f, 0.7f, 0.25f), sidewalk);

            for (int i = 0; i < 6; i++)
            {
                float z = -3f + i * 2.6f;
                Tree(root, new Vector3(-14.2f, 0f, z), 0.8f + (i % 3) * 0.12f, trunk, leaf);
                Tree(root, new Vector3(14.2f, 0f, z), 0.85f + (i % 2) * 0.15f, trunk, leaf);
            }

            for (int i = 0; i < 5; i++)
            {
                float x = -16f + i * 8f;
                Building(root, new Vector3(x, 0f, 15.5f), 5.2f, 4.5f + (i % 3) * 1.6f, 5.2f,
                    i % 2 == 0 ? buildingA : buildingB, windowGlow);
            }

            for (int i = 0; i < 3; i++)
            {
                Building(root, new Vector3(-19.5f, 0f, -2f + i * 6f), 4f, 5f + i, 4.4f, buildingB, windowGlow);
                Building(root, new Vector3(19.5f, 0f, -2f + i * 6f), 4f, 4.4f + i, 4.4f, buildingA, windowGlow);
            }
        }

        private static Transform CreatePlayer(Material bodyMaterial, Material accentMaterial)
        {
            var root = new GameObject("Pemain");
            root.transform.position = new Vector3(0f, 0f, StartZ);

            Part(root.transform, PrimitiveType.Capsule, "Badan", new Vector3(0f, 0.85f, 0f),
                new Vector3(0.68f, 0.85f, 0.68f), bodyMaterial);
            Part(root.transform, PrimitiveType.Sphere, "Kepala", new Vector3(0f, 1.62f, 0.02f),
                new Vector3(0.5f, 0.5f, 0.5f), accentMaterial);
            Part(root.transform, PrimitiveType.Cube, "Topi", new Vector3(0f, 1.84f, 0.02f),
                new Vector3(0.62f, 0.1f, 0.62f), bodyMaterial);

            return root.transform;
        }

        private static NyebrangHud CreateHud(TMP_FontAsset font)
        {
            var canvasGo = new GameObject("HUD_Nyebrang");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var hud = canvasGo.AddComponent<NyebrangHud>();
            Transform root = canvasGo.transform;

            Color cream = new Color(1f, 0.96f, 0.9f);
            Color gold = new Color(0.91f, 0.78f, 0.48f);
            Color soft = new Color(1f, 1f, 1f, 0.72f);

            var score = Text(root, "Teks_Skor", "SKOR 0", 40f, gold,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -28f), new Vector2(420f, 56f), TextAlignmentOptions.TopLeft, font);
            var lives = Text(root, "Teks_Nyawa", "NYAWA 3", 40f, cream,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-36f, -28f), new Vector2(420f, 56f), TextAlignmentOptions.TopRight, font);
            var level = Text(root, "Teks_Level", "LEVEL 1", 30f, cream,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -30f), new Vector2(420f, 50f), TextAlignmentOptions.Top, font);
            var message = Text(root, "Teks_Pesan", string.Empty, 54f, gold,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 150f), new Vector2(1000f, 90f), TextAlignmentOptions.Center, font);
            var hint = Text(root, "Teks_Petunjuk", "WASD / Panah: jalan    Esc: jeda", 26f, soft,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 34f), new Vector2(1200f, 44f), TextAlignmentOptions.Bottom, font);

            var panel = new GameObject("Panel_GameOver", typeof(RectTransform), typeof(Image));
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.SetParent(root, false);
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            panel.GetComponent<Image>().color = new Color(0.03f, 0.04f, 0.07f, 0.88f);

            Text(panelRect, "Judul_GameOver", "GAME OVER", 96f, new Color(0.91f, 0.36f, 0.62f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 150f), new Vector2(1000f, 130f), TextAlignmentOptions.Center, font);
            var finalScore = Text(panelRect, "Skor_Akhir", "Skor akhir: 0", 46f, cream,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 30f), new Vector2(900f, 70f), TextAlignmentOptions.Center, font);
            var bestScore = Text(panelRect, "Skor_Terbaik", "Terbaik: 0", 32f, gold,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -35f), new Vector2(900f, 50f), TextAlignmentOptions.Center, font);
            Text(panelRect, "Ajakan_Ulang", "Tekan R untuk main lagi", 34f, cream,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -120f), new Vector2(900f, 50f), TextAlignmentOptions.Center, font);
            Text(panelRect, "Ajakan_Jeda", "Esc untuk membuka menu jeda", 24f, soft,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -170f), new Vector2(900f, 40f), TextAlignmentOptions.Center, font);

            panel.SetActive(false);

            var hudSo = new SerializedObject(hud);
            hudSo.FindProperty("_scoreText").objectReferenceValue = score;
            hudSo.FindProperty("_livesText").objectReferenceValue = lives;
            hudSo.FindProperty("_levelText").objectReferenceValue = level;
            hudSo.FindProperty("_messageText").objectReferenceValue = message;
            hudSo.FindProperty("_hintText").objectReferenceValue = hint;
            hudSo.FindProperty("_gameOverPanel").objectReferenceValue = panel;
            hudSo.FindProperty("_finalScoreText").objectReferenceValue = finalScore;
            hudSo.FindProperty("_bestScoreText").objectReferenceValue = bestScore;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            return hud;
        }

        private static void RegisterSceneInBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == ScenePath)) return;

            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void UpdateGameInfo()
        {
            var info = AssetDatabase.LoadAssetAtPath<GameInfo>(GameInfoPath);
            if (info == null)
            {
                Debug.LogWarning("[Nyebrang] GameInfo_Risa.asset tidak ditemukan; portal Nexus belum aktif.");
                return;
            }

            info.displayName = "Nyebrang";
            info.genre = "Arcade 3D - Menyeberang Jalan";
            info.description = "Seberangi empat lajur jalan yang ramai, ambil koin, dan kumpulkan skor sebanyak mungkin.";
            info.controlsHint = "WASD / Panah: bergerak   R: ulang   Esc: jeda";
            info.isEnabled = true;
            info.scoreLabel = "Skor";
            info.sigilThresholds = new[] { 100, 250, 450 };

            EditorUtility.SetDirty(info);
        }

        private static Material Mat(string name, Color color, float metallic, float smoothness,
            Color? emission = null)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new System.InvalidOperationException("Shader URP Lit tidak ditemukan.");

            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);

            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                material.SetColor("_EmissionColor", emission.Value);
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;

            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale,
            Material material)
        {
            return Part(parent, PrimitiveType.Cube, name, position, scale, material);
        }

        private static GameObject Part(Transform parent, PrimitiveType type, string name,
            Vector3 localPosition, Vector3 localScale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;

            var collider = go.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);

            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;

            return go;
        }

        private static void Tree(Transform parent, Vector3 position, float size, Material trunk, Material leaf)
        {
            var root = new GameObject("Pohon").transform;
            root.SetParent(parent, false);
            root.localPosition = position;
            root.localScale = Vector3.one * size;

            Part(root, PrimitiveType.Cylinder, "Batang", new Vector3(0f, 0.9f, 0f),
                new Vector3(0.3f, 0.9f, 0.3f), trunk);
            Part(root, PrimitiveType.Sphere, "Daun", new Vector3(0f, 2.35f, 0f),
                new Vector3(1.55f, 1.55f, 1.55f), leaf);
        }

        private static void Building(Transform parent, Vector3 position, float width, float height,
            float depth, Material material, Material window)
        {
            var root = new GameObject("Gedung").transform;
            root.SetParent(parent, false);
            root.localPosition = position;

            Part(root, PrimitiveType.Cube, "Badan", new Vector3(0f, height * 0.5f - 0.05f, 0f),
                new Vector3(width, height, depth), material);

            float frontZ = -depth * 0.5f - 0.03f;
            int columns = Mathf.Max(1, Mathf.FloorToInt(width / 1.6f));
            int rows = Mathf.Max(1, Mathf.FloorToInt(height / 1.6f));

            for (int c = 0; c < columns; c++)
            {
                for (int r = 0; r < rows; r++)
                {
                    if ((c + r) % 3 == 2) continue; // Sebagian jendela gelap agar tidak seperti kisi.

                    float x = -width * 0.5f + 0.9f + c * (width - 1.2f) / Mathf.Max(1, columns);
                    float y = 1.1f + r * (height - 1.4f) / Mathf.Max(1, rows);
                    Part(root, PrimitiveType.Cube, "Jendela", new Vector3(x, y, frontZ),
                        new Vector3(0.7f, 0.85f, 0.06f), window);
                }
            }
        }

        private static TextMeshProUGUI Text(Transform parent, string name, string content, float size,
            Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position,
            Vector2 sizeDelta, TextAlignmentOptions alignment, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var text = go.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.enableWordWrapping = false;
            text.raycastTarget = false;

            var rect = text.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = sizeDelta;

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shadow.effectDistance = new Vector2(0f, -3f);

            return text;
        }
    }
}
