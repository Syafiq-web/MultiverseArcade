using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using MultiverseArcade.Core;

namespace MultiverseArcade.Brili.Editor
{
    /// <summary>
    /// Tool Editor untuk menyiapkan scene awal Tempest Defense (Tahap 1).
    /// Dijalankan manual lewat menu Tools/Tempest Defense/Setup Initial Scene.
    /// </summary>
    public static class BriliSceneSetup
    {
        private const string ScenePath = "Assets/Games/Brili/Scenes/Game_Brili.unity";
        private const string MaterialsDir = "Assets/Games/Brili/Materials";
        private const string PrefabsDir = "Assets/Games/Brili/Prefabs";

        [MenuItem("Tools/Tempest Defense/Setup Initial Scene (Tahap 1)")]
        public static void SetupInitialScene()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[BriliSceneSetup] Hentikan Play Mode terlebih dahulu.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            EnsureDirectory(MaterialsDir);
            EnsureDirectory(PrefabsDir);

            Material groundMat = CreateUrpMaterial("M_Ground", new Color(0.16f, 0.22f, 0.18f));
            Material pathMat = CreateUrpMaterial("M_Path", new Color(0.45f, 0.38f, 0.28f));
            Material castleMat = CreateUrpMaterial("M_Castle", new Color(0.24f, 0.45f, 0.72f));
            Material enemyMat = CreateUrpMaterial("M_EnemyNormal", new Color(0.82f, 0.25f, 0.25f));
            Material spotMat = CreateUrpMaterial("M_BuildSpot", new Color(0.85f, 0.72f, 0.30f));

            GameObject enemyPrefab = CreateEnemyNormalPrefab(enemyMat);

            // Hapus objek placeholder lama jika masih ada
            DestroyIfFound("Placeholder_Floor");
            DestroyIfFound("Placeholder_Sign");
            DestroyIfFound("Environment");
            DestroyIfFound("Waypoints");
            DestroyIfFound("DefenseManager");
            DestroyIfFound("TempestHUD");

            // Atur GameEntry agar memakai BriliGameEntry
            SetupGameEntry();

            // Atur MainCamera ke sudut top-down miring / isometric
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.transform.position = new Vector3(0f, 18f, -14f);
                mainCam.transform.rotation = Quaternion.Euler(50f, 0f, 0f);
                mainCam.fieldOfView = 45f;
            }

            // Buat Environment dasar
            GameObject envRoot = new GameObject("Environment");
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.SetParent(envRoot.transform);
            ground.transform.position = new Vector3(0f, -0.25f, 0f);
            ground.transform.localScale = new Vector3(26f, 0.5f, 18f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            // Buat Waypoints jalur musuh
            Vector3[] wpPositions = new[]
            {
                new Vector3(-10f, 0.6f, 5f),
                new Vector3(-2f, 0.6f, 5f),
                new Vector3(-2f, 0.6f, -4f),
                new Vector3(5f, 0.6f, -4f),
                new Vector3(5f, 0.6f, 4f)
            };

            GameObject wpRoot = new GameObject("Waypoints");
            Transform[] wpTransforms = new Transform[wpPositions.Length];
            for (int i = 0; i < wpPositions.Length; i++)
            {
                GameObject wp = new GameObject($"WP_{i}");
                wp.transform.SetParent(wpRoot.transform);
                wp.transform.position = wpPositions[i];
                wpTransforms[i] = wp.transform;
            }

            // Visual jalur penghubung antar waypoint
            for (int i = 0; i < wpPositions.Length - 1; i++)
            {
                CreatePathSegment(envRoot.transform, wpPositions[i], wpPositions[i + 1], pathMat, $"Path_{i}");
            }

            // Castle Gate di titik akhir
            GameObject castle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            castle.name = "CastleGate";
            castle.transform.SetParent(envRoot.transform);
            castle.transform.position = new Vector3(5f, 1.25f, 5.2f);
            castle.transform.localScale = new Vector3(2.8f, 2.5f, 2.2f);
            castle.GetComponent<Renderer>().sharedMaterial = castleMat;

            // Penanda lokasi BuildSpot (rencana Tahap 2)
            Vector3[] spotPositions = new[]
            {
                new Vector3(-6f, 0.1f, 2.5f),
                new Vector3(-4.5f, 0.1f, -1.5f),
                new Vector3(1.5f, 0.1f, -1.5f),
                new Vector3(2.5f, 0.1f, 2.5f)
            };
            for (int i = 0; i < spotPositions.Length; i++)
            {
                GameObject spot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                spot.name = $"BuildSpot_Placeholder_{i + 1}";
                spot.transform.SetParent(envRoot.transform);
                spot.transform.position = spotPositions[i];
                spot.transform.localScale = new Vector3(1.6f, 0.12f, 1.6f);
                spot.GetComponent<Renderer>().sharedMaterial = spotMat;
            }

            // HUD sederhana
            TMP_Text coinsText, hpText, scoreText, waveText, statusText;
            CreateHUD(out coinsText, out hpText, out scoreText, out waveText, out statusText);

            // DefenseManager
            GameObject managerObj = new GameObject("DefenseManager");
            CastleDefenseManager manager = managerObj.AddComponent<CastleDefenseManager>();
            SerializedObject so = new SerializedObject(manager);
            SerializedProperty wpProp = so.FindProperty("waypoints");
            wpProp.arraySize = wpTransforms.Length;
            for (int i = 0; i < wpTransforms.Length; i++)
            {
                wpProp.GetArrayElementAtIndex(i).objectReferenceValue = wpTransforms[i];
            }
            so.FindProperty("enemyNormalPrefab").objectReferenceValue = enemyPrefab;
            so.FindProperty("coinsText").objectReferenceValue = coinsText;
            so.FindProperty("hpText").objectReferenceValue = hpText;
            so.FindProperty("scoreText").objectReferenceValue = scoreText;
            so.FindProperty("waveText").objectReferenceValue = waveText;
            so.FindProperty("statusText").objectReferenceValue = statusText;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[BriliSceneSetup] Setup awal Game_Brili.unity (Tahap 1) selesai.");
        }

        private static void SetupGameEntry()
        {
            GameObject entryObj = GameObject.Find("GameEntry");
            if (entryObj == null)
            {
                entryObj = new GameObject("GameEntry");
            }

            PlaceholderGameEntry oldEntry = entryObj.GetComponent<PlaceholderGameEntry>();
            if (oldEntry != null)
            {
                Object.DestroyImmediate(oldEntry);
            }

            if (entryObj.GetComponent<BriliGameEntry>() == null)
            {
                entryObj.AddComponent<BriliGameEntry>();
            }
        }

        private static GameObject CreateEnemyNormalPrefab(Material enemyMat)
        {
            string prefabPath = $"{PrefabsDir}/Enemy_Normal.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null) return existing;

            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            temp.name = "Enemy_Normal";
            temp.transform.localScale = new Vector3(0.8f, 0.8f, 0.8f);
            temp.GetComponent<Renderer>().sharedMaterial = enemyMat;
            temp.AddComponent<EnemyWaypoint>();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
            Object.DestroyImmediate(temp);
            return saved;
        }

        private static void CreatePathSegment(Transform parent, Vector3 a, Vector3 b, Material mat, string name)
        {
            Vector3 mid = (a + b) * 0.5f;
            mid.y = 0.02f;
            float length = Vector3.Distance(new Vector3(a.x, 0f, a.z), new Vector3(b.x, 0f, b.z)) + 1.4f;

            GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.name = name;
            seg.transform.SetParent(parent);
            seg.transform.position = mid;
            seg.transform.localScale = new Vector3(1.5f, 0.04f, length);
            Vector3 dir = new Vector3(b.x - a.x, 0f, b.z - a.z);
            if (dir.sqrMagnitude > 0.001f)
            {
                seg.transform.rotation = Quaternion.LookRotation(dir);
            }
            seg.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void CreateHUD(
            out TMP_Text coinsText,
            out TMP_Text hpText,
            out TMP_Text scoreText,
            out TMP_Text waveText,
            out TMP_Text statusText)
        {
            GameObject canvasObj = new GameObject("TempestHUD");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasObj.AddComponent<GraphicRaycaster>();

            GameObject topBar = new GameObject("TopBar");
            topBar.transform.SetParent(canvasObj.transform, false);
            RectTransform barRect = topBar.AddComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0f, 1f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.anchoredPosition = Vector2.zero;
            barRect.sizeDelta = new Vector2(0f, 70f);
            Image barBg = topBar.AddComponent<Image>();
            barBg.color = new Color(0.06f, 0.05f, 0.1f, 0.78f);

            coinsText = CreateLabel(topBar.transform, "CoinsText", "Koin: 100", new Vector2(40f, -35f), new Vector2(0f, 0.5f));
            hpText = CreateLabel(topBar.transform, "HPText", "Castle HP: 10", new Vector2(260f, -35f), new Vector2(0f, 0.5f));
            scoreText = CreateLabel(topBar.transform, "ScoreText", "Skor: 0", new Vector2(520f, -35f), new Vector2(0f, 0.5f));
            waveText = CreateLabel(topBar.transform, "WaveText", "Wave: 0/5", new Vector2(760f, -35f), new Vector2(0f, 0.5f));

            GameObject statusObj = new GameObject("StatusText");
            statusObj.transform.SetParent(canvasObj.transform, false);
            RectTransform statusRect = statusObj.AddComponent<RectTransform>();
            statusRect.anchorMin = new Vector2(0.5f, 0.5f);
            statusRect.anchorMax = new Vector2(0.5f, 0.5f);
            statusRect.sizeDelta = new Vector2(700f, 100f);
            statusText = statusObj.AddComponent<TextMeshProUGUI>();
            statusText.fontSize = 42f;
            statusText.alignment = TextAlignmentOptions.Center;
            statusText.color = Color.white;
            statusText.text = string.Empty;
        }

        private static TMP_Text CreateLabel(Transform parent, string name, string initialText, Vector2 pos, Vector2 pivot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = new Vector2(220f, 50f);

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = 26f;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.text = initialText;
            return tmp;
        }

        private static Material CreateUrpMaterial(string matName, Color color)
        {
            string path = $"{MaterialsDir}/{matName}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void DestroyIfFound(string objName)
        {
            GameObject obj = GameObject.Find(objName);
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }

        private static void EnsureDirectory(string dir)
        {
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }

        public static void CreateEndGamePanel()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            GameObject hud = GameObject.Find("TempestHUD");
            CastleDefenseManager manager = Object.FindObjectOfType<CastleDefenseManager>();
            if (hud == null || manager == null)
            {
                Debug.LogError("[BriliSceneSetup] TempestHUD atau DefenseManager tidak ditemukan.");
                return;
            }

            Transform oldPanel = hud.transform.Find("EndGamePanel");
            if (oldPanel != null) Object.DestroyImmediate(oldPanel.gameObject);

            // Overlay gelap transparan penuh layar
            GameObject panel = new GameObject("EndGamePanel");
            panel.transform.SetParent(hud.transform, false);
            RectTransform panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            Image overlayImg = panel.AddComponent<Image>();
            overlayImg.color = new Color(0.04f, 0.03f, 0.08f, 0.78f);

            // Kotak dialog tengah
            GameObject card = new GameObject("Card");
            card.transform.SetParent(panel.transform, false);
            RectTransform cardRect = card.AddComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(460f, 300f);
            Image cardImg = card.AddComponent<Image>();
            cardImg.color = new Color(0.11f, 0.13f, 0.21f, 0.96f);
            Outline cardOutline = card.AddComponent<Outline>();
            cardOutline.effectColor = new Color(0.91f, 0.78f, 0.48f, 0.95f);
            cardOutline.effectDistance = new Vector2(2f, -2f);

            TMP_Text titleText = CreateCenteredLabel(card.transform, "EndGameTitle", "KALAH - Castle Hancur", new Vector2(0f, 90f), 34f, Color.white);
            TMP_Text scoreText = CreateCenteredLabel(card.transform, "EndGameScore", "Skor Akhir: 0", new Vector2(0f, 32f), 24f, new Color(0.91f, 0.78f, 0.48f));

            Button retryBtn = CreatePanelButton(card.transform, "Btn_Retry", "Coba Lagi", new Vector2(-105f, -65f), new Color(0.16f, 0.36f, 0.28f));
            Button menuBtn = CreatePanelButton(card.transform, "Btn_NexusMenu", "Main Menu", new Vector2(105f, -65f), new Color(0.24f, 0.17f, 0.32f));

            UnityEditor.Events.UnityEventTools.AddPersistentListener(retryBtn.onClick, manager.RestartGame);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(menuBtn.onClick, manager.GoToMainMenu);

            SerializedObject so = new SerializedObject(manager);
            so.FindProperty("endGamePanel").objectReferenceValue = panel;
            so.FindProperty("endGameTitleText").objectReferenceValue = titleText;
            so.FindProperty("endGameScoreText").objectReferenceValue = scoreText;
            so.ApplyModifiedPropertiesWithoutUndo();

            panel.SetActive(false);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[BriliSceneSetup] EndGamePanel created and wired.");
        }

        private static TMP_Text CreateCenteredLabel(Transform parent, string name, string text, Vector2 pos, float fontSize, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = new Vector2(420f, 55f);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            return tmp;
        }

        private static Button CreatePanelButton(Transform parent, string name, string label, Vector2 pos, Color bgColor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = new Vector2(180f, 56f);

            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.91f, 0.78f, 0.48f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);

            Button btn = go.AddComponent<Button>();

            GameObject txtObj = new GameObject("Text (TMP)");
            txtObj.transform.SetParent(go.transform, false);
            RectTransform txtRect = txtObj.AddComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = Vector2.zero;
            txtRect.offsetMax = Vector2.zero;
            TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 22f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;

            return btn;
        }
    }
}
