#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.AI;
using Unity.AI.Navigation;
using UnityEngine.Rendering.Universal;
using TMPro;
using MultiverseArcade.Core;
using MultiverseArcade.Prima;

namespace MultiverseArcade.Prima.Editor
{
    /// <summary>
    /// Builder visual dan layout untuk Restaurant Rush (Game Prima):
    /// - Menghasilkan tekstur prosedural (papan kayu, ubin dapur, taplak gingham, paving, rumput)
    /// - Merakit prefab karakter chibi (Pelayan & Pelanggan), furnitur bistro, dapur, dan makanan
    /// - Membangun interior restoran beserta lingkungan luar (trotoar, jalan, taman, pohon, bangunan sekitar)
    /// - Mem-bake NavMeshSurface khusus area restoran agar pergerakan pelayan dan pelanggan rapi
    /// </summary>
    public static class RestaurantRushBuilder
    {
        private const string SCENE_PRIMA = "Assets/Games/Prima/Scenes/Game_Prima.unity";
        private const string DATA_DIR = "Assets/Games/Prima/Data";
        private const string PREFAB_DIR = "Assets/Games/Prima/Prefabs";
        private const string MAT_DIR = "Assets/Games/Prima/Materials";
        private const string TEX_DIR = "Assets/Games/Prima/Textures";
        private const string AUDIO_DIR = "Assets/Games/Prima/Audio";
        private const string KENNEY_DIR = "Assets/Games/Prima/Models/Kenney_Characters";
        private const string KENNEY_PROPS_DIR = "Assets/Games/Prima/Models/Kenney_Props";

        [MenuItem("Multiverse/Build Restaurant Rush (Prima)", false, 1)]
        [MenuItem("Tools/Multiverse Arcade/Build Restaurant Rush (Prima)", false, 1)]
        public static void BuildRestaurantRush()
        {
            BuildRestaurantRushInternal(true);
        }

        public static void BuildRestaurantRushFromCommandLine()
        {
            Debug.Log("[RestaurantRushBuilder] Memulai eksekusi BuildRestaurantRush dari command line...");
            BuildRestaurantRushInternal(false);
            EditorApplication.Exit(0);
        }

        public static void BuildRestaurantRushInternal(bool interactive)
        {
            EnsureDirectories();
            Debug.Log("[RestaurantRushBuilder] === MEMBANGUN VISUAL, ASET, & LAYOUT RESTAURANT RUSH ===");

            // 1. Buat tekstur prosedural & siapkan Animator karakter Kenney
            GenerateProceduralTextures();
            AssetDatabase.Refresh();
            RuntimeAnimatorController charAnimCtrl = SetupKenneyCharactersAndAnimator();

            // 2. Pastikan ScriptableObject Level 1 s/d 5 tersedia
            CreateLevelDataAssets();

            // 3. Bangun ulang seluruh Prefab dengan detail stylized low-poly
            GameObject burgerPrefab = CreateFoodPrefab("PF_Burger", MenuItemType.Burger);
            GameObject pizzaPrefab = CreateFoodPrefab("PF_Pizza", MenuItemType.Pizza);
            GameObject drinkPrefab = CreateFoodPrefab("PF_Drink", MenuItemType.Drink);
            GameObject iceCreamPrefab = CreateFoodPrefab("PF_IceCream", MenuItemType.IceCream);

            GameObject tablePrefab = CreateTablePrefab(burgerPrefab);
            GameObject kitchenPrefab = CreateKitchenCounterPrefab();
            GameObject queuePrefab = CreateQueueAreaPrefab();
            GameObject dishStationPrefab = CreateDishStationPrefab();
            GameObject waiterPrefab = CreateWaiterPrefab(burgerPrefab, charAnimCtrl);
            GameObject customerPrefab = CreateCustomerPrefab(charAnimCtrl);

            // 4. Buat Scene bersih
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 5. Pencahayaan, Fog lembut, dan Kamera Isometrik
            CreateLightingAndEnvironment();
            CreateIsometricCamera();

            // 6. Bangun Lingkungan Luar (agar latar belakang hidup dan tidak kosong)
            BuildOutdoorEnvironment();

            // 7. Bangun World Layout Interior Restoran
            GameObject worldRoot = BuildRestaurantLayout(tablePrefab, kitchenPrefab, queuePrefab, dishStationPrefab);

            // 8. Tempatkan Pelayan & 2 Pelanggan Awal
            CreateCharactersInWorld(worldRoot.transform, waiterPrefab, customerPrefab);

            // 9. Bake NavMeshSurface khusus anak-anak Restaurant_World agar pelayan tetap di dalam restoran
            NavMeshSurface navSurface = worldRoot.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.Children;
            navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navSurface.BuildNavMesh();
            Debug.Log("[RestaurantRushBuilder] NavMeshSurface berhasil dibake untuk interior restoran.");

            // 10. Tambahkan Game Entry, Spawner, HUD, MatchManager & BGM Kafe
            SetupGameplaySystems(worldRoot, customerPrefab);

            // 11. Simpan Scene & Asset
            EditorSceneManager.SaveScene(scene, SCENE_PRIMA);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[RestaurantRushBuilder] Selesai! Scene tersimpan di {SCENE_PRIMA}");

            if (interactive)
            {
                EditorUtility.DisplayDialog("Restaurant Rush (Prima)",
                    "Tampilan visual, karakter, dan latar belakang Restaurant Rush berhasil diperbarui!\n\n" +
                    "- Tekstur prosedural: lantai kayu bistro, ubin dapur, taplak gingham, trotoar, dan rumput\n" +
                    "- Karakter chibi Pelayan (dengan WaiterInput aktif) & Pelanggan lebih rapi\n" +
                    "- Interior lengkap: jendela kafe, cerobong dapur, vas bunga, papan menu, kanopi\n" +
                    "- Latar belakang luar: trotoar, jalan aspal, taman pohon, lampu jalan, dan bangunan sekitar\n" +
                    "- NavMeshSurface selesai di-bake ulang", "Mantap!");
            }
        }

        private static void EnsureDirectories()
        {
            if (!Directory.Exists(DATA_DIR)) Directory.CreateDirectory(DATA_DIR);
            if (!Directory.Exists(PREFAB_DIR)) Directory.CreateDirectory(PREFAB_DIR);
            if (!Directory.Exists(MAT_DIR)) Directory.CreateDirectory(MAT_DIR);
            if (!Directory.Exists(TEX_DIR)) Directory.CreateDirectory(TEX_DIR);
            if (!Directory.Exists(AUDIO_DIR)) Directory.CreateDirectory(AUDIO_DIR);
            if (!Directory.Exists("Assets/Games/Prima/Scenes")) Directory.CreateDirectory("Assets/Games/Prima/Scenes");
        }

        // ==================== PROCEDURAL TEXTURES ====================
        private static void GenerateProceduralTextures()
        {
            SaveTexture("T_Floor_WoodPlanks", CreateWoodPlankTexture(256, 256));
            SaveTexture("T_Floor_KitchenTile", CreateCheckerTexture(256, 256, 32,
                new Color(0.93f, 0.91f, 0.87f), new Color(0.80f, 0.83f, 0.86f)));
            SaveTexture("T_TableCloth_Gingham", CreateGinghamTexture(128, 128,
                new Color(0.97f, 0.95f, 0.92f), new Color(0.82f, 0.24f, 0.22f)));
            SaveTexture("T_Outdoor_Sidewalk", CreateSidewalkTexture(256, 256));
            SaveTexture("T_Outdoor_Grass", CreateGrassTexture(256, 256));
        }

        private static void SaveTexture(string name, Texture2D tex)
        {
            string path = $"{TEX_DIR}/{name}.png";
            byte[] png = tex.EncodeToPNG();
            File.WriteAllBytes(path, png);
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
        }

        private static Texture2D CreateWoodPlankTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            int plankH = 32;
            for (int y = 0; y < h; y++)
            {
                int row = y / plankH;
                bool isHorizSeam = (y % plankH == 0 || y % plankH == plankH - 1);
                float rowTint = ((row * 37) % 11) * 0.008f - 0.04f;

                for (int x = 0; x < w; x++)
                {
                    int offset = (row % 2 == 0) ? 0 : 128;
                    int px = (x + offset) % w;
                    bool isVertSeam = (px == 0 || px == 1);

                    float grain = Mathf.PerlinNoise(x * 0.03f, y * 0.18f) * 0.07f;
                    Color baseCol = new Color(0.64f + rowTint + grain, 0.43f + rowTint * 0.7f + grain * 0.6f, 0.26f + rowTint * 0.5f + grain * 0.4f);

                    if (isHorizSeam || isVertSeam)
                    {
                        baseCol *= 0.68f;
                    }
                    tex.SetPixel(x, y, baseCol);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateCheckerTexture(int w, int h, int tileSize, Color a, Color b)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool grout = (x % tileSize == 0 || y % tileSize == 0);
                    bool even = ((x / tileSize) + (y / tileSize)) % 2 == 0;
                    Color col = even ? a : b;
                    if (grout) col *= 0.84f;
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateGinghamTexture(int w, int h, Color light, Color accent)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            int stripe = 16;
            Color mid = Color.Lerp(light, accent, 0.45f);
            for (int y = 0; y < h; y++)
            {
                bool yBand = (y / stripe) % 2 == 0;
                for (int x = 0; x < w; x++)
                {
                    bool xBand = (x / stripe) % 2 == 0;
                    Color col = (xBand && yBand) ? accent : ((xBand || yBand) ? mid : light);
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateSidewalkTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            int tile = 64;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool seam = (x % tile <= 1 || y % tile <= 1);
                    float n = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.05f;
                    Color col = new Color(0.76f + n, 0.74f + n, 0.70f + n);
                    if (seam) col *= 0.78f;
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateGrassTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.06f, y * 0.06f);
                    Color col = Color.Lerp(new Color(0.36f, 0.62f, 0.30f), new Color(0.48f, 0.72f, 0.36f), n);
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        // ==================== MATERIALS ====================
        private static Material CreateURPMaterial(string name, Color color, float smoothness = 0.45f,
            bool isEmission = false, Color emissionColor = default, string textureName = null, Vector2 tiling = default)
        {
            string matPath = $"{MAT_DIR}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (!string.IsNullOrEmpty(textureName))
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TEX_DIR}/{textureName}.png");
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    mat.mainTexture = tex;
                    Vector2 tile = tiling == default ? Vector2.one : tiling;
                    if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", tile);
                    mat.mainTextureScale = tile;
                }
            }

            if (isEmission && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor == default ? color * 1.4f : emissionColor);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateGlassMaterial(string name, Color tint)
        {
            Material mat = CreateURPMaterial(name, tint, 0.9f);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ==================== LEVEL DATA ASSETS ====================
        private static void CreateLevelDataAssets()
        {
            CreateOrUpdateLevel(1, "Tutorial Restoran", 100, 120f, 2, new[] { MenuItemType.Burger });
            CreateOrUpdateLevel(2, "Pelanggan Bertambah", 250, 150f, 3, new[] { MenuItemType.Burger, MenuItemType.Pizza });
            CreateOrUpdateLevel(3, "Jam Sibuk", 400, 150f, 4, new[] { MenuItemType.Burger, MenuItemType.Pizza, MenuItemType.Drink });
            CreateOrUpdateLevel(4, "Restoran Populer", 600, 180f, 5, new[] { MenuItemType.Burger, MenuItemType.Pizza, MenuItemType.Drink });
            CreateOrUpdateLevel(5, "Puncak Rush", 850, 180f, 6, new[] { MenuItemType.Burger, MenuItemType.Pizza, MenuItemType.Drink, MenuItemType.IceCream });
        }

        private static void CreateOrUpdateLevel(int levelNum, string title, int targetMoney, float duration, int tables, MenuItemType[] menus)
        {
            string path = $"{DATA_DIR}/SO_Level_{levelNum}.asset";
            SO_RestaurantLevel lvl = AssetDatabase.LoadAssetAtPath<SO_RestaurantLevel>(path);
            if (lvl == null)
            {
                lvl = ScriptableObject.CreateInstance<SO_RestaurantLevel>();
                lvl.levelNumber = levelNum;
                lvl.levelTitle = title;
                lvl.targetMoney = targetMoney;
                lvl.levelDuration = duration;
                lvl.activeTableCount = tables;
                lvl.availableMenus = menus;
                AssetDatabase.CreateAsset(lvl, path);
            }
        }

        // ==================== PREFABS CREATION ====================
        private static GameObject CreateFoodPrefab(string name, MenuItemType type)
        {
            string path = $"{PREFAB_DIR}/{name}.prefab";
            GameObject go = new GameObject(name);

            if (type == MenuItemType.Burger)
            {
                InstantiateKenneyProp("Prop_Plate", go.transform, Vector3.zero, Vector3.one * 1.4f, Quaternion.identity);
                InstantiateKenneyProp("Food_Burger", go.transform, new Vector3(0, 0.04f, 0), Vector3.one * 1.35f, Quaternion.identity);
            }
            else if (type == MenuItemType.Pizza)
            {
                InstantiateKenneyProp("Prop_Plate", go.transform, Vector3.zero, Vector3.one * 1.45f, Quaternion.identity);
                InstantiateKenneyProp("Food_Pizza", go.transform, new Vector3(0, 0.04f, 0), Vector3.one * 1.25f, Quaternion.identity);
            }
            else if (type == MenuItemType.Drink)
            {
                InstantiateKenneyProp("Food_Drink", go.transform, Vector3.zero, Vector3.one * 1.5f, Quaternion.identity);
            }
            else if (type == MenuItemType.IceCream)
            {
                InstantiateKenneyProp("Food_IceCream", go.transform, Vector3.zero, Vector3.one * 1.5f, Quaternion.identity);
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject CreateTablePrefab(GameObject sampleFoodPrefab)
        {
            string path = $"{PREFAB_DIR}/PF_DiningTable.prefab";
            GameObject root = new GameObject("PF_DiningTable");
            DiningTable dt = root.AddComponent<DiningTable>();

            Material woodMat = CreateURPMaterial("Mat_Table_Wood", new Color(0.46f, 0.28f, 0.15f), 0.45f);
            Material clothMat = CreateURPMaterial("Mat_TableCloth", Color.white, 0.2f, false, default, "T_TableCloth_Gingham", new Vector2(2f, 2f));
            Material cushionMat = CreateURPMaterial("Mat_Chair_Cushion", new Color(0.76f, 0.22f, 0.20f), 0.3f);
            Material vaseMat = CreateURPMaterial("Mat_Table_Vase", new Color(0.22f, 0.62f, 0.68f), 0.65f);
            Material flowerMat = CreateURPMaterial("Mat_Table_Flower", new Color(0.98f, 0.80f, 0.24f), 0.3f);
            Material dirtyPlateMat = CreateURPMaterial("Mat_Dirty_Plates", new Color(0.84f, 0.80f, 0.72f), 0.3f);

            // Kaki meja dengan alas bundar
            AddPart(root.transform, "TableBaseFoot", PrimitiveType.Cylinder, new Vector3(0, 0.04f, 0), new Vector3(0.75f, 0.04f, 0.75f), woodMat);
            AddPart(root.transform, "TableLeg", PrimitiveType.Cylinder, new Vector3(0, 0.46f, 0), new Vector3(0.22f, 0.44f, 0.22f), woodMat);

            // Daun meja kayu + taplak gingham di atasnya
            AddPart(root.transform, "TableWoodRim", PrimitiveType.Cylinder, new Vector3(0, 0.88f, 0), new Vector3(1.70f, 0.06f, 1.70f), woodMat);
            AddPart(root.transform, "TableTopCloth", PrimitiveType.Cylinder, new Vector3(0, 0.92f, 0), new Vector3(1.56f, 0.04f, 1.56f), clothMat);

            // Vas bunga mini sebagai pemanis meja
            AddPart(root.transform, "MiniVase", PrimitiveType.Cylinder, new Vector3(-0.48f, 1.04f, 0.25f), new Vector3(0.14f, 0.10f, 0.14f), vaseMat);
            AddPart(root.transform, "MiniFlower", PrimitiveType.Sphere, new Vector3(-0.48f, 1.18f, 0.25f), new Vector3(0.18f, 0.14f, 0.18f), flowerMat);

            // Visual piring kotor (aktif otomatis saat TableState.Dirty)
            GameObject dirtyVisual = new GameObject("DirtyPlatesVisual");
            dirtyVisual.transform.parent = root.transform;
            dirtyVisual.transform.localPosition = new Vector3(0, 0.97f, 0);
            AddPart(dirtyVisual.transform, "Plate1", PrimitiveType.Cylinder, new Vector3(0, 0.02f, 0), new Vector3(0.46f, 0.025f, 0.46f), dirtyPlateMat);
            AddPart(dirtyVisual.transform, "Plate2", PrimitiveType.Cylinder, new Vector3(0.06f, 0.06f, -0.04f), new Vector3(0.42f, 0.025f, 0.42f), dirtyPlateMat);
            dirtyVisual.SetActive(false);

            // Visual makanan tersaji (aktif otomatis saat TableState.Eating)
            GameObject servedVisual = new GameObject("ServedFoodVisual");
            servedVisual.transform.parent = root.transform;
            servedVisual.transform.localPosition = new Vector3(0, 0.96f, 0);
            if (sampleFoodPrefab != null)
            {
                GameObject foodInst = (GameObject)PrefabUtility.InstantiatePrefab(sampleFoodPrefab, servedVisual.transform);
                foodInst.transform.localPosition = Vector3.zero;
                foodInst.transform.localScale = Vector3.one * 1.15f;
            }
            servedVisual.SetActive(false);

            // Collider & NavMeshObstacle
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.55f, 0);
            col.size = new Vector3(1.8f, 1.1f, 1.8f);

            NavMeshObstacle obs = root.AddComponent<NavMeshObstacle>();
            obs.carving = true;
            obs.size = new Vector3(1.85f, 1.1f, 1.85f);

            // 2 Kursi Bistro
            Transform[] seats = new Transform[2];
            seats[0] = CreateChair("Chair_North", root.transform, new Vector3(0, 0, 1.18f), Quaternion.Euler(0, 180, 0), woodMat, cushionMat);
            seats[1] = CreateChair("Chair_South", root.transform, new Vector3(0, 0, -1.18f), Quaternion.identity, woodMat, cushionMat);

            GameObject foodPt = new GameObject("FoodAnchor");
            foodPt.transform.parent = root.transform;
            foodPt.transform.localPosition = new Vector3(0, 0.96f, 0);

            GameObject waiterSpot = new GameObject("WaiterStandSpot");
            waiterSpot.transform.parent = root.transform;
            waiterSpot.transform.localPosition = new Vector3(1.45f, 0, 0);

            // Label nomor meja di atas meja
            GameObject numGo = new GameObject("TableNumberLabel");
            numGo.transform.parent = root.transform;
            numGo.transform.localPosition = new Vector3(0, 1.28f, -0.45f);
            numGo.transform.localRotation = Quaternion.Euler(50, 0, 0);
            TextMeshPro tmp = numGo.AddComponent<TextMeshPro>();
            tmp.text = "Meja 1";
            tmp.fontSize = 2.2f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.24f, 0.14f, 0.08f);
            RectTransform rt = numGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(2.2f, 0.6f);

            dt.SetupTable(1, seats, foodPt.transform, waiterSpot.transform, tmp);
            AssignPrivateField(dt, "_dirtyPlatesVisual", dirtyVisual);
            AssignPrivateField(dt, "_servedFoodVisual", servedVisual);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Transform CreateChair(string name, Transform parent, Vector3 localPos, Quaternion localRot, Material woodMat, Material cushionMat)
        {
            GameObject chair = new GameObject(name);
            chair.transform.parent = parent;
            chair.transform.localPosition = localPos;
            chair.transform.localRotation = localRot;

            if (!InstantiateKenneyProp("Furn_ChairCushion", chair.transform, new Vector3(0.32f, 0f, -0.32f), Vector3.one * 1.55f, Quaternion.identity))
            {
                AddPart(chair.transform, "SeatBase", PrimitiveType.Cube, new Vector3(0, 0.44f, 0), new Vector3(0.62f, 0.08f, 0.62f), woodMat);
                AddPart(chair.transform, "Cushion", PrimitiveType.Cube, new Vector3(0, 0.50f, 0), new Vector3(0.56f, 0.07f, 0.56f), cushionMat);
            }

            return chair.transform;
        }

        private static GameObject CreateKitchenCounterPrefab()
        {
            string path = $"{PREFAB_DIR}/PF_KitchenCounter.prefab";
            GameObject root = new GameObject("PF_KitchenCounter");
            KitchenCounter kc = root.AddComponent<KitchenCounter>();

            Material counterWood = CreateURPMaterial("Mat_Counter_Wood", new Color(0.42f, 0.25f, 0.14f), 0.4f);
            Material panelTrim = CreateURPMaterial("Mat_Counter_Trim", new Color(0.28f, 0.16f, 0.09f), 0.45f);
            Material steelMat = CreateURPMaterial("Mat_Kitchen_Steel", new Color(0.84f, 0.87f, 0.90f), 0.75f);
            Material stoveMat = CreateURPMaterial("Mat_Kitchen_Stove", new Color(0.20f, 0.22f, 0.26f), 0.45f);
            Material burnerGlow = CreateURPMaterial("Mat_Burner_Glow", new Color(1.0f, 0.42f, 0.12f), 0.8f, true, new Color(1f, 0.35f, 0.06f) * 1.6f);
            Material plateMat = CreateURPMaterial("Mat_Plate_White", new Color(0.97f, 0.96f, 0.94f), 0.65f);

            // Badan counter + lis kayu depan
            AddPart(root.transform, "CounterBody", PrimitiveType.Cube, new Vector3(0, 0.5f, 0), new Vector3(6.2f, 1.0f, 1.3f), counterWood);
            AddPart(root.transform, "CounterBaseTrim", PrimitiveType.Cube, new Vector3(0, 0.08f, -0.02f), new Vector3(6.3f, 0.16f, 1.36f), panelTrim);
            AddPart(root.transform, "SteelTop", PrimitiveType.Cube, new Vector3(0, 1.06f, 0), new Vector3(6.4f, 0.12f, 1.45f), steelMat);

            // Unit kompor + 2 tungku + wajan mini
            AddPart(root.transform, "StoveUnit", PrimitiveType.Cube, new Vector3(-1.85f, 1.15f, 0), new Vector3(1.85f, 0.08f, 1.05f), stoveMat);
            AddPart(root.transform, "Burner_L", PrimitiveType.Cylinder, new Vector3(-2.30f, 1.20f, 0), new Vector3(0.45f, 0.02f, 0.45f), burnerGlow);
            AddPart(root.transform, "Burner_R", PrimitiveType.Cylinder, new Vector3(-1.40f, 1.20f, 0), new Vector3(0.45f, 0.02f, 0.45f), burnerGlow);
            AddPart(root.transform, "PanPot", PrimitiveType.Cylinder, new Vector3(-2.30f, 1.32f, 0), new Vector3(0.42f, 0.11f, 0.42f), steelMat);

            // Cerobong asap gantung (Cooker Hood) di atas kompor
            AddPart(root.transform, "CookerHoodChimney", PrimitiveType.Cube, new Vector3(-1.85f, 3.25f, 0.15f), new Vector3(0.75f, 0.9f, 0.65f), steelMat);
            AddPart(root.transform, "CookerHoodCanopy", PrimitiveType.Cube, new Vector3(-1.85f, 2.70f, 0.05f), new Vector3(2.1f, 0.28f, 1.15f), steelMat);

            // Tumpukan piring bersih & bell dapur di tengah-kanan
            AddPart(root.transform, "CleanPlatesStack", PrimitiveType.Cylinder, new Vector3(0.3f, 1.22f, 0.25f), new Vector3(0.45f, 0.12f, 0.45f), plateMat);
            AddPart(root.transform, "ServiceBell", PrimitiveType.Sphere, new Vector3(1.1f, 1.16f, -0.35f), new Vector3(0.18f, 0.12f, 0.18f),
                CreateURPMaterial("Mat_Brass_Lamp", new Color(0.82f, 0.66f, 0.24f), 0.75f));

            // Rak tiket pesanan di kanan
            AddPart(root.transform, "TicketRackBar", PrimitiveType.Cube, new Vector3(1.9f, 1.55f, 0), new Vector3(1.5f, 0.08f, 0.08f), steelMat);
            AddPart(root.transform, "TicketRackPostL", PrimitiveType.Cylinder, new Vector3(1.25f, 1.34f, 0), new Vector3(0.06f, 0.24f, 0.06f), steelMat);
            AddPart(root.transform, "TicketRackPostR", PrimitiveType.Cylinder, new Vector3(2.55f, 1.34f, 0), new Vector3(0.06f, 0.24f, 0.06f), steelMat);

            // Titik interaksi
            GameObject dropSpot = new GameObject("OrderDropSpot");
            dropSpot.transform.parent = root.transform;
            dropSpot.transform.localPosition = new Vector3(1.8f, 1.15f, 0);

            GameObject pickSpot = new GameObject("FoodPickSpot");
            pickSpot.transform.parent = root.transform;
            pickSpot.transform.localPosition = new Vector3(0f, 1.15f, 0);

            GameObject waiterSpot = new GameObject("WaiterStandSpot");
            waiterSpot.transform.parent = root.transform;
            waiterSpot.transform.localPosition = new Vector3(0f, 0f, -1.35f);

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.6f, 0);
            col.size = new Vector3(6.4f, 1.2f, 1.45f);

            NavMeshObstacle obs = root.AddComponent<NavMeshObstacle>();
            obs.carving = true;
            obs.size = new Vector3(6.5f, 1.2f, 1.55f);

            kc.SetupCounter(dropSpot.transform, pickSpot.transform, waiterSpot.transform);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateQueueAreaPrefab()
        {
            string path = $"{PREFAB_DIR}/PF_EntranceQueue.prefab";
            GameObject root = new GameObject("PF_EntranceQueue");
            QueueArea qa = root.AddComponent<QueueArea>();

            Material rugMat = CreateURPMaterial("Mat_Welcome_Rug", new Color(0.68f, 0.18f, 0.18f), 0.2f);
            Material rugBorderMat = CreateURPMaterial("Mat_Welcome_RugBorder", new Color(0.92f, 0.78f, 0.36f), 0.3f);
            Material spotMat = CreateURPMaterial("Mat_Queue_Spot", new Color(0.94f, 0.80f, 0.38f), 0.35f);
            Material brassMat = CreateURPMaterial("Mat_Brass_Lamp", new Color(0.82f, 0.66f, 0.24f), 0.75f);

            // Keset pintu masuk dengan bingkai emas
            AddPart(root.transform, "WelcomeRugBorder", PrimitiveType.Cube, new Vector3(0, 0.01f, 0), new Vector3(2.6f, 0.02f, 1.5f), rugBorderMat);
            AddPart(root.transform, "WelcomeRug", PrimitiveType.Cube, new Vector3(0, 0.02f, 0), new Vector3(2.3f, 0.02f, 1.2f), rugMat);

            // 2 Tiang pembatas antrean (stanchions) di sisi kanan antrean
            AddPart(root.transform, "StanchionPost1", PrimitiveType.Cylinder, new Vector3(0.95f, 0.45f, 1.4f), new Vector3(0.08f, 0.45f, 0.08f), brassMat);
            AddPart(root.transform, "StanchionPost2", PrimitiveType.Cylinder, new Vector3(0.95f, 0.45f, 4.6f), new Vector3(0.08f, 0.45f, 0.08f), brassMat);
            AddPart(root.transform, "StanchionRope", PrimitiveType.Cylinder, new Vector3(0.95f, 0.75f, 3.0f), new Vector3(0.05f, 1.6f, 0.05f), rugMat, Quaternion.Euler(90, 0, 0));

            Transform[] spots = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                GameObject spot = AddPart(root.transform, $"QueueSpot_{i + 1}", PrimitiveType.Cylinder,
                    new Vector3(0, 0.015f, 1.5f + (i * 1.4f)), new Vector3(0.75f, 0.015f, 0.75f), spotMat);
                spots[i] = spot.transform;
            }

            qa.SetupSpots(spots);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateDishStationPrefab()
        {
            string path = $"{PREFAB_DIR}/PF_DishStation.prefab";
            GameObject root = new GameObject("PF_DishStation");
            DishStation ds = root.AddComponent<DishStation>();

            Material steelMat = CreateURPMaterial("Mat_Kitchen_Steel", new Color(0.84f, 0.87f, 0.90f), 0.75f);
            Material woodMat = CreateURPMaterial("Mat_Counter_Wood", new Color(0.42f, 0.25f, 0.14f), 0.4f);
            Material waterMat = CreateURPMaterial("Mat_Sink_Water", new Color(0.35f, 0.75f, 0.92f), 0.85f);

            AddPart(root.transform, "Table", PrimitiveType.Cube, new Vector3(0, 0.45f, 0), new Vector3(1.9f, 0.9f, 1.25f), woodMat);
            AddPart(root.transform, "SinkCounter", PrimitiveType.Cube, new Vector3(0, 0.94f, 0), new Vector3(1.96f, 0.1f, 1.32f), steelMat);
            AddPart(root.transform, "SinkWater", PrimitiveType.Cube, new Vector3(-0.25f, 0.99f, 0), new Vector3(0.95f, 0.03f, 0.8f), waterMat);

            // Keran air
            AddPart(root.transform, "FaucetBase", PrimitiveType.Cylinder, new Vector3(-0.25f, 1.18f, 0.45f), new Vector3(0.07f, 0.22f, 0.07f), steelMat);
            AddPart(root.transform, "FaucetSpout", PrimitiveType.Cube, new Vector3(-0.25f, 1.36f, 0.30f), new Vector3(0.07f, 0.07f, 0.34f), steelMat);

            GameObject dishes = AddPart(root.transform, "DishesStack", PrimitiveType.Cylinder,
                new Vector3(0.55f, 1.10f, 0), new Vector3(0.45f, 0.12f, 0.45f),
                CreateURPMaterial("Mat_Dirty_Plates", new Color(0.84f, 0.80f, 0.72f), 0.3f));

            GameObject waiterSpot = new GameObject("WaiterStandSpot");
            waiterSpot.transform.parent = root.transform;
            waiterSpot.transform.localPosition = new Vector3(0, 0, -1.9f);

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.5f, 0);
            col.size = new Vector3(2.0f, 1.0f, 1.35f);

            NavMeshObstacle obs = root.AddComponent<NavMeshObstacle>();
            obs.carving = true;
            obs.size = new Vector3(2.1f, 1.0f, 1.45f);

            ds.SetupStation(waiterSpot.transform, dishes);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static RuntimeAnimatorController SetupKenneyCharactersAndAnimator()
        {
            if (!Directory.Exists(KENNEY_DIR)) return null;

            string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { KENNEY_DIR });
            foreach (string guid in fbxGuids)
            {
                string fbxPath = AssetDatabase.GUIDToAssetPath(guid);
                ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer == null) continue;

                bool changed = false;
                if (importer.animationType != ModelImporterAnimationType.Human)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    changed = true;
                }

                bool isAnimFile = fbxPath.Contains("/Animations/");
                if (isAnimFile)
                {
                    ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
                    if (clips != null && clips.Length > 0)
                    {
                        for (int i = 0; i < clips.Length; i++)
                        {
                            if (!clips[i].loopTime)
                            {
                                clips[i].loopTime = true;
                                changed = true;
                            }
                        }
                        if (changed) importer.clipAnimations = clips;
                    }
                }

                if (changed) importer.SaveAndReimport();
            }

            string ctrlPath = $"{KENNEY_DIR}/AC_Character.controller";
            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);

            AnimationClip idleClip = LoadFirstClip($"{KENNEY_DIR}/Animations/idle.fbx");
            AnimationClip walkClip = LoadFirstClip($"{KENNEY_DIR}/Animations/walk.fbx");

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idleState = sm.AddState("Idle");
            idleState.motion = idleClip;
            sm.defaultState = idleState;

            AnimatorState walkState = sm.AddState("Walk");
            walkState.motion = walkClip;

            AnimatorStateTransition toWalk = idleState.AddTransition(walkState);
            toWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            toWalk.hasExitTime = false;
            toWalk.duration = 0.12f;

            AnimatorStateTransition toIdle = walkState.AddTransition(idleState);
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            toIdle.hasExitTime = false;
            toIdle.duration = 0.12f;

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static Avatar LoadAvatar(string fbxPath)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (Object obj in assets)
            {
                if (obj is Avatar av) return av;
            }
            return null;
        }

        private static AnimationClip LoadFirstClip(string fbxPath)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (Object obj in assets)
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }
            return null;
        }

        private static Material CreateKenneySkinMaterial(string matName, string skinFileName)
        {
            string matPath = $"{MAT_DIR}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            mat.color = Color.white;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{KENNEY_DIR}/Skins/{skinFileName}");
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreateWaiterPrefab(GameObject sampleFoodPrefab, RuntimeAnimatorController animCtrl)
        {
            string path = $"{PREFAB_DIR}/PF_Waiter.prefab";
            GameObject root = new GameObject("PF_Waiter");
            WaiterController wc = root.AddComponent<WaiterController>();
            WaiterInput wi = root.AddComponent<WaiterInput>();
            wi.SetAudioClips(
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO_DIR}/sfx_order_take.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO_DIR}/sfx_food_ready.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO_DIR}/sfx_dish_clean.wav")
            );

            Material trayMat = CreateURPMaterial("Mat_Silver_Tray", new Color(0.88f, 0.90f, 0.93f), 0.85f);
            Material dirtyPlateMat = CreateURPMaterial("Mat_Dirty_Plates", new Color(0.84f, 0.80f, 0.72f), 0.3f);

            GameObject kenneyModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{KENNEY_DIR}/Models/character-medium.fbx");
            if (kenneyModel != null)
            {
                GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(kenneyModel, root.transform);
                modelInst.name = "CharacterModel";
                modelInst.transform.localPosition = Vector3.zero;
                modelInst.transform.localRotation = Quaternion.identity;
                modelInst.transform.localScale = Vector3.one * 0.62f;

                Material waiterSkin = CreateKenneySkinMaterial("Mat_Kenney_Waiter", "skater-masculine.png");
                foreach (Renderer r in modelInst.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = waiterSkin;
                }

                Animator anim = modelInst.GetComponent<Animator>();
                if (anim == null) anim = modelInst.AddComponent<Animator>();
                anim.avatar = LoadAvatar($"{KENNEY_DIR}/Models/character-medium.fbx");
                anim.runtimeAnimatorController = animCtrl;
                anim.applyRootMotion = false;
                AssignPrivateField(wc, "_animator", anim);
            }
            else
            {
                Material skinMat = CreateURPMaterial("Mat_Skin_Tone", new Color(0.98f, 0.82f, 0.68f), 0.25f);
                Material shirtMat = CreateURPMaterial("Mat_Waiter_Shirt", new Color(0.96f, 0.96f, 0.97f), 0.3f);
                AddPart(root.transform, "Body", PrimitiveType.Capsule, new Vector3(0, 0.9f, 0), new Vector3(0.55f, 0.8f, 0.55f), shirtMat);
                AddPart(root.transform, "Head", PrimitiveType.Sphere, new Vector3(0, 1.7f, 0), new Vector3(0.5f, 0.5f, 0.5f), skinMat);
            }

            // Nampan + visual makanan & piring kotor yang dikendalikan WaiterController
            GameObject trayPoint = new GameObject("TrayHoldPoint");
            trayPoint.transform.parent = root.transform;
            trayPoint.transform.localPosition = new Vector3(0, 0.95f, 0.52f);
            AddPart(trayPoint.transform, "Tray", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.62f, 0.025f, 0.62f), trayMat);

            GameObject carryingFood = new GameObject("CarryingFoodVisual");
            carryingFood.transform.parent = trayPoint.transform;
            carryingFood.transform.localPosition = new Vector3(0, 0.03f, 0);
            if (sampleFoodPrefab != null)
            {
                GameObject foodInst = (GameObject)PrefabUtility.InstantiatePrefab(sampleFoodPrefab, carryingFood.transform);
                foodInst.transform.localPosition = Vector3.zero;
            }
            carryingFood.SetActive(false);

            GameObject carryingDishes = new GameObject("CarryingDishesVisual");
            carryingDishes.transform.parent = trayPoint.transform;
            carryingDishes.transform.localPosition = new Vector3(0, 0.03f, 0);
            AddPart(carryingDishes.transform, "Dirty1", PrimitiveType.Cylinder, new Vector3(0, 0.03f, 0), new Vector3(0.45f, 0.03f, 0.45f), dirtyPlateMat);
            AddPart(carryingDishes.transform, "Dirty2", PrimitiveType.Cylinder, new Vector3(0.03f, 0.09f, 0), new Vector3(0.42f, 0.03f, 0.42f), dirtyPlateMat);
            carryingDishes.SetActive(false);

            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 1.0f, 0);
            col.radius = 0.36f;
            col.height = 2.0f;

            AssignPrivateField(wc, "_trayHoldPoint", trayPoint.transform);
            AssignPrivateField(wc, "_carryingFoodVisual", carryingFood);
            AssignPrivateField(wc, "_carryingDishesVisual", carryingDishes);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateCustomerPrefab(RuntimeAnimatorController animCtrl)
        {
            string path = $"{PREFAB_DIR}/PF_Customer.prefab";
            GameObject root = new GameObject("PF_Customer");
            CustomerController cc = root.AddComponent<CustomerController>();
            cc.SetAudioClips(
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO_DIR}/sfx_coin_earn.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO_DIR}/sfx_angry_leave.wav")
            );

            Material bubbleMat = CreateURPMaterial("Mat_Order_Bubble", new Color(1.0f, 0.96f, 0.82f), 0.4f, true, new Color(1f, 0.92f, 0.6f) * 0.5f);

            GameObject kenneyModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{KENNEY_DIR}/Models/character-feminine.fbx");
            if (kenneyModel != null)
            {
                GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(kenneyModel, root.transform);
                modelInst.name = "CharacterModel";
                modelInst.transform.localPosition = Vector3.zero;
                modelInst.transform.localRotation = Quaternion.identity;
                modelInst.transform.localScale = Vector3.one * 0.60f;

                Material custSkin = CreateKenneySkinMaterial("Mat_Kenney_Customer_F", "skater-feminine.png");
                foreach (Renderer r in modelInst.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = custSkin;
                }

                Animator anim = modelInst.GetComponent<Animator>();
                if (anim == null) anim = modelInst.AddComponent<Animator>();
                anim.avatar = LoadAvatar($"{KENNEY_DIR}/Models/character-feminine.fbx");
                anim.runtimeAnimatorController = animCtrl;
                anim.applyRootMotion = false;
                AssignPrivateField(cc, "_animator", anim);
            }
            else
            {
                Material skinMat = CreateURPMaterial("Mat_Skin_Tone", new Color(0.98f, 0.82f, 0.68f), 0.25f);
                Material shirtMat = CreateURPMaterial("Mat_Customer_Shirt_Blue", new Color(0.24f, 0.56f, 0.88f), 0.3f);
                AddPart(root.transform, "Body", PrimitiveType.Capsule, new Vector3(0, 0.9f, 0), new Vector3(0.5f, 0.8f, 0.5f), shirtMat);
                AddPart(root.transform, "Head", PrimitiveType.Sphere, new Vector3(0, 1.65f, 0), new Vector3(0.45f, 0.45f, 0.45f), skinMat);
            }

            // Anchor UI, Bar Kesabaran, & Label Pesanan di atas kepala
            GameObject headUI = new GameObject("HeadUIPoint");
            headUI.transform.parent = root.transform;
            headUI.transform.localPosition = new Vector3(0, 2.35f, 0);

            GameObject orderBubble = AddPart(headUI.transform, "OrderBubbleVisual", PrimitiveType.Sphere,
                new Vector3(0, 0.36f, 0), new Vector3(0.32f, 0.32f, 0.16f), bubbleMat);
            orderBubble.SetActive(false);

            BuildCustomerHeadCanvas(headUI.transform, cc);

            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 0.95f, 0);
            col.radius = 0.34f;
            col.height = 1.9f;

            AssignPrivateField(cc, "_headUIPoint", headUI.transform);
            AssignPrivateField(cc, "_orderBubbleVisual", orderBubble);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ==================== LIGHTING, CAMERA & OUTDOOR BACKGROUND ====================
        private static void CreateLightingAndEnvironment()
        {
            GameObject lightGo = new GameObject("Directional Light (Sun)");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1.0f, 0.94f, 0.84f);
            light.intensity = 1.3f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(52, -32, 0);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.78f, 0.90f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.56f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.28f, 0.24f);

            // Fog jarak jauh halus agar cakrawala luar menyatu lembut
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.76f, 0.86f, 0.94f);
            RenderSettings.fogStartDistance = 32f;
            RenderSettings.fogEndDistance = 80f;
        }

        private static void CreateIsometricCamera()
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.68f, 0.84f, 0.95f);
            cam.fieldOfView = 46f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 120f;

            camGo.transform.position = new Vector3(0, 16.5f, -13.8f);
            camGo.transform.rotation = Quaternion.Euler(49f, 0f, 0f);

            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
        }

        private static void BuildOutdoorEnvironment()
        {
            GameObject env = new GameObject("Outdoor_Environment");

            Material grassMat = CreateURPMaterial("Mat_Outdoor_Grass", Color.white, 0.2f, false, default, "T_Outdoor_Grass", new Vector2(18f, 18f));
            Material sidewalkMat = CreateURPMaterial("Mat_Outdoor_Sidewalk", Color.white, 0.3f, false, default, "T_Outdoor_Sidewalk", new Vector2(10f, 10f));
            Material roadMat = CreateURPMaterial("Mat_Outdoor_Road", new Color(0.24f, 0.26f, 0.30f), 0.35f);
            Material stripeMat = CreateURPMaterial("Mat_Road_Stripe", new Color(0.95f, 0.94f, 0.88f), 0.3f);

            // 1. Hamparan rumput luas (90 x 90) sehingga tidak pernah ada ruang kosong
            AddPart(env.transform, "Outdoor_GrassField", PrimitiveType.Cube, new Vector3(0, -0.35f, 4f), new Vector3(95f, 0.2f, 95f), grassMat);

            // 2. Trotoar paving mengelilingi bangunan restoran
            AddPart(env.transform, "Outdoor_Sidewalk", PrimitiveType.Cube, new Vector3(0, -0.22f, 0.5f), new Vector3(26f, 0.16f, 24f), sidewalkMat);

            // 3. Jalan aspal di depan (Selatan) & di belakang/samping
            AddPart(env.transform, "Outdoor_Road_Front", PrimitiveType.Cube, new Vector3(0, -0.26f, -15.5f), new Vector3(95f, 0.12f, 7.5f), roadMat);
            for (int i = -6; i <= 6; i++)
            {
                AddPart(env.transform, $"RoadStripe_{i}", PrimitiveType.Cube, new Vector3(i * 6f, -0.19f, -15.5f), new Vector3(3.2f, 0.02f, 0.35f), stripeMat);
            }

            // 4. Deretan pohon Kenney (CC0) + semak & bunga di sekeliling restoran
            Vector3[] treePositions = new Vector3[]
            {
                new Vector3(-15.5f, -0.2f, 8.5f),
                new Vector3(-16.5f, -0.2f, -1.5f),
                new Vector3(-14.5f, -0.2f, -9.5f),
                new Vector3(15.5f, -0.2f, 8.5f),
                new Vector3(16.5f, -0.2f, -2.0f),
                new Vector3(14.5f, -0.2f, -9.5f),
                new Vector3(-8.5f, -0.2f, 15.5f),
                new Vector3(8.5f, -0.2f, 15.5f),
                new Vector3(0f, -0.2f, 17.5f)
            };
            for (int t = 0; t < treePositions.Length; t++)
            {
                CreateStylizedTree(env.transform, $"Outdoor_Tree_{t + 1}", treePositions[t], 2.3f + (t % 3) * 0.35f, t % 2 == 0);
            }

            // Semak & bunga hias di dekat trotoar depan & samping
            Vector3[] bushPositions = new Vector3[]
            {
                new Vector3(-12.2f, -0.14f, -6.5f),
                new Vector3(12.2f, -0.14f, -6.5f),
                new Vector3(-12.2f, -0.14f, 2.0f),
                new Vector3(12.2f, -0.14f, 2.0f),
                new Vector3(-4.0f, -0.14f, -10.8f),
                new Vector3(4.0f, -0.14f, -10.8f),
            };
            for (int b = 0; b < bushPositions.Length; b++)
            {
                InstantiateKenneyProp("Bush_Detailed", env.transform, bushPositions[b], Vector3.one * 1.4f, Quaternion.Euler(0, b * 45f, 0));
                string flowerObj = (b % 2 == 0) ? "Flower_Red" : "Flower_Yellow";
                InstantiateKenneyProp(flowerObj, env.transform, bushPositions[b] + new Vector3(0.8f, 0f, -0.6f), Vector3.one * 1.5f, Quaternion.identity);
            }

            // 5. Lampu jalan vintage di trotoar depan & samping
            CreateStreetLamp(env.transform, "StreetLamp_SW", new Vector3(-11.5f, -0.14f, -10.5f));
            CreateStreetLamp(env.transform, "StreetLamp_SE", new Vector3(11.5f, -0.14f, -10.5f));
            CreateStreetLamp(env.transform, "StreetLamp_NW", new Vector3(-11.8f, -0.14f, 6.5f));
            CreateStreetLamp(env.transform, "StreetLamp_NE", new Vector3(11.8f, -0.14f, 6.5f));

            // 6. Bangunan toko/kafe tetangga Kenney (CC0) di sisi kiri, kanan, dan belakang
            CreateNeighborBuilding(env.transform, "Bldg_Commercial_A", new Vector3(-23f, -0.25f, 12f), 4.2f, Quaternion.Euler(0, 90, 0));
            CreateNeighborBuilding(env.transform, "Bldg_Commercial_B", new Vector3(23f, -0.25f, 12f), 4.2f, Quaternion.Euler(0, -90, 0));
            CreateNeighborBuilding(env.transform, "Bldg_Commercial_C", new Vector3(-10.5f, -0.25f, 23f), 4.5f, Quaternion.identity);
            CreateNeighborBuilding(env.transform, "Bldg_Commercial_D", new Vector3(10.5f, -0.25f, 23f), 4.5f, Quaternion.identity);
        }

        private static void CreateStylizedTree(Transform parent, string name, Vector3 pos, float scale, bool detailed)
        {
            GameObject tree = new GameObject(name);
            tree.transform.parent = parent;
            tree.transform.localPosition = pos;

            string treeAsset = detailed ? "Tree_Detailed" : "Tree_Default";
            if (!InstantiateKenneyProp(treeAsset, tree.transform, Vector3.zero, Vector3.one * scale, Quaternion.Euler(0, pos.x * 17f, 0)))
            {
                Material trunkMat = CreateURPMaterial("Mat_Tree_Trunk", new Color(0.42f, 0.26f, 0.14f), 0.25f);
                Material leaf1 = CreateURPMaterial("Mat_Tree_Leaf1", new Color(0.22f, 0.58f, 0.26f), 0.3f);
                AddPart(tree.transform, "Trunk", PrimitiveType.Cylinder, new Vector3(0, 1.1f, 0), new Vector3(0.45f, 1.1f, 0.45f), trunkMat);
                AddPart(tree.transform, "CanopyLow", PrimitiveType.Sphere, new Vector3(0, 2.5f, 0), new Vector3(2.4f, 1.9f, 2.4f), leaf1);
            }
        }

        private static void CreateStreetLamp(Transform parent, string name, Vector3 pos)
        {
            GameObject lamp = new GameObject(name);
            lamp.transform.parent = parent;
            lamp.transform.localPosition = pos;

            Material poleMat = CreateURPMaterial("Mat_Lamp_Pole", new Color(0.18f, 0.20f, 0.24f), 0.5f);
            Material glowMat = CreateURPMaterial("Mat_Warm_Glow", new Color(1.0f, 0.92f, 0.65f), 0.8f, true, new Color(1f, 0.85f, 0.45f) * 1.6f);

            AddPart(lamp.transform, "PoleBase", PrimitiveType.Cylinder, new Vector3(0, 0.3f, 0), new Vector3(0.32f, 0.3f, 0.32f), poleMat);
            AddPart(lamp.transform, "Pole", PrimitiveType.Cylinder, new Vector3(0, 2.2f, 0), new Vector3(0.12f, 2.2f, 0.12f), poleMat);
            AddPart(lamp.transform, "LanternCap", PrimitiveType.Cylinder, new Vector3(0, 4.55f, 0), new Vector3(0.55f, 0.12f, 0.55f), poleMat);
            AddPart(lamp.transform, "LanternBulb", PrimitiveType.Sphere, new Vector3(0, 4.25f, 0), new Vector3(0.42f, 0.45f, 0.42f), glowMat);
        }

        private static void CreateNeighborBuilding(Transform parent, string objName, Vector3 pos, float scale, Quaternion rot)
        {
            GameObject b = new GameObject(objName);
            b.transform.parent = parent;
            b.transform.localPosition = pos;
            b.transform.localRotation = rot;

            if (!InstantiateKenneyProp(objName, b.transform, Vector3.zero, Vector3.one * scale, Quaternion.identity))
            {
                Material wallMat = CreateURPMaterial($"Mat_Bldg_{objName}", new Color(0.92f, 0.86f, 0.78f), 0.25f);
                AddPart(b.transform, "Body", PrimitiveType.Cube, new Vector3(0, 3.5f, 0), new Vector3(9f, 7f, 8f), wallMat);
            }
        }

        // ==================== INTERIOR RESTAURANT LAYOUT ====================
        private static GameObject BuildRestaurantLayout(GameObject tablePrefab, GameObject kitchenPrefab, GameObject queuePrefab, GameObject dishPrefab)
        {
            GameObject root = new GameObject("Restaurant_World");

            Material floorWood = CreateURPMaterial("Mat_Floor_Wood", Color.white, 0.45f, false, default, "T_Floor_WoodPlanks", new Vector2(4.5f, 3.0f));
            Material floorKitchen = CreateURPMaterial("Mat_Floor_Kitchen", Color.white, 0.6f, false, default, "T_Floor_KitchenTile", new Vector2(6f, 2f));
            Material wallMat = CreateURPMaterial("Mat_Wall_Cozy", new Color(0.95f, 0.90f, 0.82f), 0.2f);
            Material wallWoodTrim = CreateURPMaterial("Mat_Wall_WoodTrim", new Color(0.42f, 0.25f, 0.14f), 0.4f);
            Material glassMat = CreateGlassMaterial("Mat_Cafe_WindowGlass", new Color(0.68f, 0.86f, 0.96f, 0.45f));

            // 1. Lantai Dining (18x12) & Lantai Kitchen (18x5)
            GameObject diningFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            diningFloor.name = "Floor_DiningArea";
            diningFloor.transform.parent = root.transform;
            diningFloor.transform.localScale = new Vector3(18f, 0.2f, 12f);
            diningFloor.transform.localPosition = new Vector3(0, -0.1f, -2f);
            diningFloor.GetComponent<Renderer>().sharedMaterial = floorWood;

            GameObject kitchenFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            kitchenFloor.name = "Floor_KitchenArea";
            kitchenFloor.transform.parent = root.transform;
            kitchenFloor.transform.localScale = new Vector3(18f, 0.2f, 5f);
            kitchenFloor.transform.localPosition = new Vector3(0, -0.1f, 6.5f);
            kitchenFloor.GetComponent<Renderer>().sharedMaterial = floorKitchen;

            // 2. Dinding Pembatas + Lis Kayu Bawah (Wainscoting)
            CreateWall(root.transform, "Wall_North_Back", new Vector3(0, 1.85f, 9.1f), new Vector3(18.4f, 3.7f, 0.4f), wallMat);
            AddPart(root.transform, "Wall_North_Trim", PrimitiveType.Cube, new Vector3(0, 0.55f, 8.88f), new Vector3(18.0f, 1.1f, 0.08f), wallWoodTrim);

            // Dinding depan rendah agar kamera isometrik bebas memandang seluruh ruangan
            CreateWall(root.transform, "Wall_South_Front", new Vector3(1.5f, 0.55f, -8.1f), new Vector3(15.4f, 1.1f, 0.35f), wallWoodTrim);
            CreateWall(root.transform, "Wall_East_Right", new Vector3(9.1f, 1.85f, 0.5f), new Vector3(0.4f, 3.7f, 17.4f), wallMat);
            CreateWall(root.transform, "Wall_West_Left", new Vector3(-9.1f, 1.85f, 0.5f), new Vector3(0.4f, 3.7f, 17.4f), wallMat);

            // Jendela kafe di dinding kiri & kanan
            CreateCafeWindow(root.transform, "Window_West_1", new Vector3(-8.88f, 2.15f, -1.5f), Quaternion.Euler(0, 90, 0), wallWoodTrim, glassMat);
            CreateCafeWindow(root.transform, "Window_East_1", new Vector3(8.88f, 2.15f, -1.5f), Quaternion.Euler(0, 90, 0), wallWoodTrim, glassMat);

            // 3. Kanopi (Awning) garis merah-putih di atas pintu masuk (Kiri Depan)
            CreateEntranceAwning(root.transform, new Vector3(-7.2f, 2.5f, -8.4f));

            // 4. Partisi Dapur & Papan Nama "RESTAURANT RUSH" (celah pintu lebar 3.6 unit di kanan menuju DishStation)
            CreateWall(root.transform, "Kitchen_Partition_Left", new Vector3(-6.0f, 1.35f, 4.0f), new Vector3(6.0f, 2.7f, 0.3f), wallWoodTrim);
            CreateWall(root.transform, "Kitchen_Partition_Right", new Vector3(4.2f, 1.35f, 4.0f), new Vector3(2.2f, 2.7f, 0.3f), wallWoodTrim);
            CreateKitchenSignboard(root.transform, new Vector3(0, 3.25f, 3.9f));

            // 5. Kitchen Counter & Dish Station
            GameObject kitchenGo = (GameObject)PrefabUtility.InstantiatePrefab(kitchenPrefab, root.transform);
            kitchenGo.name = "KitchenCounter_Main";
            kitchenGo.transform.localPosition = new Vector3(0, 0, 4.0f);

            GameObject dishGo = (GameObject)PrefabUtility.InstantiatePrefab(dishPrefab, root.transform);
            dishGo.name = "DishStation_Sink";
            dishGo.transform.localPosition = new Vector3(7.2f, 0, 6.2f);

            // 6. Area Antrean di Pintu Masuk
            GameObject queueGo = (GameObject)PrefabUtility.InstantiatePrefab(queuePrefab, root.transform);
            queueGo.name = "Entrance_QueueArea";
            queueGo.transform.localPosition = new Vector3(-7.2f, 0, -6.8f);

            // 7. 6 Meja Makan
            Vector3[] tablePositions = new Vector3[]
            {
                new Vector3(-4.5f, 0, 1.2f),
                new Vector3(4.5f, 0, 1.2f),
                new Vector3(-4.5f, 0, -2.6f),
                new Vector3(4.5f, 0, -2.6f),
                new Vector3(0f, 0, -0.7f),
                new Vector3(0f, 0, -4.5f)
            };

            for (int t = 0; t < tablePositions.Length; t++)
            {
                GameObject tableGo = (GameObject)PrefabUtility.InstantiatePrefab(tablePrefab, root.transform);
                tableGo.name = $"Table_{t + 1}";
                tableGo.transform.localPosition = tablePositions[t];
                DiningTable dt = tableGo.GetComponent<DiningTable>();
                if (dt != null)
                {
                    AssignPrivateField(dt, "_tableNumber", t + 1);
                    TextMeshPro tmp = tableGo.GetComponentInChildren<TextMeshPro>();
                    if (tmp != null) tmp.text = $"Meja {t + 1}";
                }

                CreateHangingLamp(root.transform, $"HangingLamp_Table_{t + 1}", new Vector3(tablePositions[t].x, 3.35f, tablePositions[t].z));
            }

            // 8. Kasir, Properti Dapur Tambahan, & Dekorasi Tanaman Sudut
            CreateCashierCounter(root.transform, new Vector3(6.8f, 0, -6.0f));
            InstantiateKenneyProp("Furn_Fridge", root.transform, new Vector3(-7.6f, 0, 7.6f), Vector3.one * 2.1f, Quaternion.identity);
            InstantiateKenneyProp("Furn_KitchenCabinet", root.transform, new Vector3(-4.5f, 0, 7.8f), Vector3.one * 2.1f, Quaternion.identity);
            InstantiateKenneyProp("Furn_CoffeeMachine", root.transform, new Vector3(-4.2f, 1.05f, 7.8f), Vector3.one * 1.8f, Quaternion.identity);
            CreatePlantPot(root.transform, "Plant_Corner_NW", new Vector3(-7.8f, 0, 3.0f));
            CreatePlantPot(root.transform, "Plant_Corner_NE", new Vector3(8.2f, 0, 1.8f));
            CreatePlantPot(root.transform, "Plant_Entrance", new Vector3(-5.0f, 0, -7.0f));

            return root;
        }

        private static void CreateCafeWindow(Transform parent, string name, Vector3 pos, Quaternion rot, Material frameMat, Material glassMat)
        {
            GameObject win = new GameObject(name);
            win.transform.parent = parent;
            win.transform.localPosition = pos;
            win.transform.localRotation = rot;

            AddPart(win.transform, "Glass", PrimitiveType.Cube, Vector3.zero, new Vector3(3.2f, 1.6f, 0.08f), glassMat);
            AddPart(win.transform, "FrameTop", PrimitiveType.Cube, new Vector3(0, 0.82f, 0), new Vector3(3.4f, 0.14f, 0.18f), frameMat);
            AddPart(win.transform, "FrameBottom", PrimitiveType.Cube, new Vector3(0, -0.82f, 0), new Vector3(3.4f, 0.14f, 0.22f), frameMat);
            AddPart(win.transform, "FrameMid", PrimitiveType.Cube, Vector3.zero, new Vector3(0.10f, 1.6f, 0.14f), frameMat);
        }

        private static void CreateEntranceAwning(Transform parent, Vector3 pos)
        {
            GameObject awning = new GameObject("Entrance_Awning");
            awning.transform.parent = parent;
            awning.transform.localPosition = pos;

            Material redMat = CreateURPMaterial("Mat_Awning_Red", new Color(0.84f, 0.20f, 0.20f), 0.3f);
            Material creamMat = CreateURPMaterial("Mat_Awning_Cream", new Color(0.97f, 0.95f, 0.90f), 0.3f);

            for (int i = 0; i < 6; i++)
            {
                float x = -1.25f + (i * 0.5f);
                AddPart(awning.transform, $"Stripe_{i}", PrimitiveType.Cube, new Vector3(x, 0, 0),
                    new Vector3(0.5f, 0.12f, 1.3f), (i % 2 == 0) ? redMat : creamMat, Quaternion.Euler(22, 0, 0));
            }
        }

        private static void CreateKitchenSignboard(Transform parent, Vector3 pos)
        {
            GameObject sign = new GameObject("Restaurant_Signboard");
            sign.transform.parent = parent;
            sign.transform.localPosition = pos;

            Material boardMat = CreateURPMaterial("Mat_Sign_Board", new Color(0.18f, 0.14f, 0.12f), 0.35f);
            Material frameMat = CreateURPMaterial("Mat_Brass_Lamp", new Color(0.82f, 0.66f, 0.24f), 0.75f);

            AddPart(sign.transform, "Frame", PrimitiveType.Cube, Vector3.zero, new Vector3(6.6f, 0.95f, 0.14f), frameMat);
            AddPart(sign.transform, "Back", PrimitiveType.Cube, new Vector3(0, 0, -0.04f), new Vector3(6.3f, 0.78f, 0.10f), boardMat);

            GameObject textGo = new GameObject("SignText");
            textGo.transform.parent = sign.transform;
            textGo.transform.localPosition = new Vector3(0, 0, -0.11f);
            TextMeshPro tmp = textGo.AddComponent<TextMeshPro>();
            tmp.text = "RESTAURANT RUSH";
            tmp.fontSize = 4.2f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.98f, 0.86f, 0.48f);
            RectTransform rt = textGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(6.2f, 0.75f);
        }

        private static GameObject CreateWall(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.transform.parent = parent;
            wall.transform.localScale = size;
            wall.transform.localPosition = pos;
            wall.GetComponent<Renderer>().sharedMaterial = mat;
            return wall;
        }

        private static void CreateHangingLamp(Transform parent, string name, Vector3 pos)
        {
            GameObject lamp = new GameObject(name);
            lamp.transform.parent = parent;
            lamp.transform.localPosition = pos;

            Material brassMat = CreateURPMaterial("Mat_Brass_Lamp", new Color(0.82f, 0.66f, 0.24f), 0.75f);
            Material warmGlowMat = CreateURPMaterial("Mat_Warm_Glow", new Color(1.0f, 0.92f, 0.65f), 0.8f, true, new Color(1.0f, 0.85f, 0.45f) * 1.6f);

            AddPart(lamp.transform, "Cord", PrimitiveType.Cylinder, new Vector3(0, 0.55f, 0), new Vector3(0.04f, 0.55f, 0.04f), brassMat);
            AddPart(lamp.transform, "Shade", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.55f, 0.20f, 0.55f), brassMat);
            AddPart(lamp.transform, "Bulb", PrimitiveType.Sphere, new Vector3(0, -0.10f, 0), new Vector3(0.24f, 0.24f, 0.24f), warmGlowMat);

            GameObject lightGo = new GameObject("WarmLight");
            lightGo.transform.parent = lamp.transform;
            lightGo.transform.localPosition = new Vector3(0, -0.25f, 0);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.86f, 0.58f);
            l.intensity = 0.9f;
            l.range = 6.0f;
            l.shadows = LightShadows.None;
        }

        private static void CreateCashierCounter(Transform parent, Vector3 pos)
        {
            GameObject cashier = new GameObject("CashierStation");
            cashier.transform.parent = parent;
            cashier.transform.localPosition = pos;

            Material woodMat = CreateURPMaterial("Mat_Counter_Wood", new Color(0.42f, 0.25f, 0.14f), 0.4f);
            Material posMat = CreateURPMaterial("Mat_POS_Terminal", new Color(0.18f, 0.20f, 0.26f), 0.6f);
            Material screenMat = CreateURPMaterial("Mat_POS_Screen", new Color(0.32f, 0.78f, 0.65f), 0.8f, true, new Color(0.2f, 0.6f, 0.5f));

            AddPart(cashier.transform, "Desk", PrimitiveType.Cube, new Vector3(0, 0.5f, 0), new Vector3(2.2f, 1.0f, 1.2f), woodMat);
            if (!InstantiateKenneyProp("Prop_CashRegister", cashier.transform, new Vector3(0, 1.0f, 0), Vector3.one * 1.6f, Quaternion.Euler(0, 160, 0)))
            {
                AddPart(cashier.transform, "RegisterPOS", PrimitiveType.Cube, new Vector3(0, 1.2f, 0), new Vector3(0.65f, 0.42f, 0.48f), posMat, Quaternion.Euler(14, -22, 0));
            }

            BoxCollider col = cashier.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.55f, 0);
            col.size = new Vector3(2.2f, 1.1f, 1.2f);

            NavMeshObstacle obs = cashier.AddComponent<NavMeshObstacle>();
            obs.carving = true;
            obs.size = new Vector3(2.3f, 1.2f, 1.3f);
        }

        private static void CreatePlantPot(Transform parent, string name, Vector3 pos)
        {
            GameObject pot = new GameObject(name);
            pot.transform.parent = parent;
            pot.transform.localPosition = pos;

            if (!InstantiateKenneyProp("Furn_PottedPlant", pot.transform, Vector3.zero, Vector3.one * 2.4f, Quaternion.identity))
            {
                Material potMat = CreateURPMaterial("Mat_Plant_Pot", new Color(0.74f, 0.36f, 0.18f), 0.3f);
                Material leafMat = CreateURPMaterial("Mat_Plant_Leaves", new Color(0.18f, 0.58f, 0.26f), 0.35f);
                AddPart(pot.transform, "Pot", PrimitiveType.Cylinder, new Vector3(0, 0.32f, 0), new Vector3(0.68f, 0.32f, 0.68f), potMat);
                AddPart(pot.transform, "Foliage1", PrimitiveType.Sphere, new Vector3(0, 0.90f, 0), new Vector3(0.95f, 0.85f, 0.95f), leafMat);
            }

            BoxCollider col = pot.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.55f, 0);
            col.size = new Vector3(0.9f, 1.1f, 0.9f);

            NavMeshObstacle obs = pot.AddComponent<NavMeshObstacle>();
            obs.carving = true;
            obs.size = new Vector3(1.0f, 1.2f, 1.0f);
        }

        private static void CreateCharactersInWorld(Transform parent, GameObject waiterPrefab, GameObject customerPrefab)
        {
            GameObject waiter = (GameObject)PrefabUtility.InstantiatePrefab(waiterPrefab, parent);
            waiter.name = "Player_Waiter";
            waiter.transform.localPosition = new Vector3(0f, 0f, 1.6f);
            waiter.transform.localRotation = Quaternion.Euler(0, 180, 0);

            GameObject cust1 = (GameObject)PrefabUtility.InstantiatePrefab(customerPrefab, parent);
            cust1.name = "Customer_InQueue_1";
            cust1.transform.localPosition = new Vector3(-7.2f, 0f, -5.3f);

            GameObject cust2 = (GameObject)PrefabUtility.InstantiatePrefab(customerPrefab, parent);
            cust2.name = "Customer_InQueue_2";
            cust2.transform.localPosition = new Vector3(-7.2f, 0f, -3.9f);

            Material cust2Skin = CreateKenneySkinMaterial("Mat_Kenney_Customer_M", "adventurer.png");
            foreach (Renderer r in cust2.GetComponentsInChildren<Renderer>())
            {
                if (r.gameObject.name != "OrderBubbleVisual")
                {
                    r.sharedMaterial = cust2Skin;
                }
            }
        }

        // ==================== HELPERS ====================
        private static void BuildCustomerHeadCanvas(Transform headUI, CustomerController cc)
        {
            GameObject canvasGo = new GameObject("PatienceCanvas");
            canvasGo.transform.parent = headUI;
            canvasGo.transform.localPosition = Vector3.zero;
            canvasGo.transform.localScale = Vector3.one * 0.01f;

            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform crt = canvasGo.GetComponent<RectTransform>();
            crt.sizeDelta = new Vector2(180f, 64f);

            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // Background bar
            GameObject bgGo = new GameObject("BarBG");
            bgGo.transform.parent = canvasGo.transform;
            bgGo.transform.localScale = Vector3.one;
            Image bgImg = bgGo.AddComponent<Image>();
            bgImg.sprite = uiSprite;
            bgImg.color = new Color(0.12f, 0.12f, 0.15f, 0.85f);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchoredPosition = new Vector2(0f, -12f);
            bgRt.sizeDelta = new Vector2(150f, 18f);

            // Fill bar
            GameObject fillGo = new GameObject("BarFill");
            fillGo.transform.parent = bgGo.transform;
            fillGo.transform.localScale = Vector3.one;
            Image fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = uiSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 1.0f;
            fillImg.color = new Color(0.22f, 0.80f, 0.32f);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(-2f, -2f);

            // Label pesanan/status di atas bar
            GameObject txtGo = new GameObject("OrderLabel");
            txtGo.transform.parent = canvasGo.transform;
            txtGo.transform.localScale = Vector3.one;
            TextMeshProUGUI tmp = txtGo.AddComponent<TextMeshProUGUI>();
            tmp.text = "Antre";
            tmp.fontSize = 22f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            RectTransform txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchoredPosition = new Vector2(0f, 14f);
            txtRt.sizeDelta = new Vector2(180f, 30f);

            AssignPrivateField(cc, "_patienceFillImage", fillImg);
            AssignPrivateField(cc, "_orderText", tmp);
        }

        private static void SetupGameplaySystems(GameObject worldRoot, GameObject customerPrefab)
        {
            // 1. EventSystem (aman jika masuk dari The Nexus lewat SingleEventSystem)
            if (Object.FindObjectOfType<EventSystem>() == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<StandaloneInputModule>();
                esGo.AddComponent<SingleEventSystem>();
            }

            // 2. Game Entry & BGM
            GameObject gameCtrl = new GameObject("RestaurantGameController");
            gameCtrl.AddComponent<RestaurantGameEntry>();

            AudioClip bgmClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO_DIR}/bgm_cozy_bistro.wav");
            if (bgmClip != null)
            {
                AudioSource bgmSource = gameCtrl.AddComponent<AudioSource>();
                bgmSource.clip = bgmClip;
                bgmSource.loop = true;
                bgmSource.volume = 0.45f;
                bgmSource.playOnAwake = true;
            }

            // 3. Level Data 1 s/d 5
            SO_RestaurantLevel[] levels = new SO_RestaurantLevel[5];
            for (int i = 0; i < 5; i++)
            {
                levels[i] = AssetDatabase.LoadAssetAtPath<SO_RestaurantLevel>($"{DATA_DIR}/SO_Level_{i + 1}.asset");
            }

            // 4. CustomerSpawner
            GameObject spawnerGo = new GameObject("CustomerSpawner");
            CustomerSpawner spawner = spawnerGo.AddComponent<CustomerSpawner>();
            QueueArea queueArea = worldRoot.GetComponentInChildren<QueueArea>();
            CustomerController custPrefabComp = customerPrefab != null ? customerPrefab.GetComponent<CustomerController>() : null;
            AudioClip doorBell = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO_DIR}/sfx_door_bell.wav");
            spawner.SetupSpawner(levels[0], custPrefabComp, queueArea, queueArea != null ? queueArea.transform : spawnerGo.transform, doorBell);

            // 5. RestaurantHUD Canvas
            RestaurantHUD hud = BuildRestaurantHUD();

            // 6. Kumpulkan 6 DiningTable sesuai urutan Meja 1..6
            DiningTable[] tables = new DiningTable[6];
            for (int i = 0; i < 6; i++)
            {
                Transform tTr = worldRoot.transform.Find($"Table_{i + 1}");
                if (tTr != null) tables[i] = tTr.GetComponent<DiningTable>();
            }

            // 7. RestaurantMatchManager
            WaiterController waiter = worldRoot.GetComponentInChildren<WaiterController>();
            WaiterInput waiterInput = worldRoot.GetComponentInChildren<WaiterInput>();
            RestaurantMatchManager matchMgr = gameCtrl.AddComponent<RestaurantMatchManager>();
            matchMgr.SetupManager(levels, spawner, waiter, waiterInput, tables, hud);
            matchMgr.SetAudioClips(
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO_DIR}/sfx_level_win.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO_DIR}/sfx_level_lose.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{AUDIO_DIR}/sfx_score_up.wav")
            );
        }

        private static RestaurantHUD BuildRestaurantHUD()
        {
            GameObject canvasGo = new GameObject("RestaurantHUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasGo.AddComponent<GraphicRaycaster>();

            RestaurantHUD hud = canvasGo.AddComponent<RestaurantHUD>();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // Top Bar
            GameObject topBar = CreateHUDPanel(canvasGo.transform, "TopBar", new Vector2(0.5f, 1f), new Vector2(0, -45), new Vector2(960, 68),
                new Color(0.12f, 0.10f, 0.14f, 0.85f), uiSprite);

            TextMeshProUGUI levelTxt = CreateHUDText(topBar.transform, "LevelText", "Level 1", new Vector2(-360, 0), new Vector2(180, 50), 28, new Color(0.98f, 0.85f, 0.45f));
            TextMeshProUGUI moneyTxt = CreateHUDText(topBar.transform, "MoneyText", "Koin: 0 / 100", new Vector2(-110, 0), new Vector2(280, 50), 28, Color.white);
            TextMeshProUGUI comboTxt = CreateHUDText(topBar.transform, "ComboText", "Kombo: x1", new Vector2(150, 0), new Vector2(180, 50), 26, new Color(0.45f, 0.95f, 0.65f));
            TextMeshProUGUI timerTxt = CreateHUDText(topBar.transform, "TimerText", "Waktu: 02:00", new Vector2(360, 0), new Vector2(220, 50), 28, Color.white);

            // Bottom Hint Bar
            GameObject bottomBar = CreateHUDPanel(canvasGo.transform, "BottomHintBar", new Vector2(0.5f, 0f), new Vector2(0, 38), new Vector2(900, 52),
                new Color(0.12f, 0.10f, 0.14f, 0.80f), uiSprite);
            TextMeshProUGUI hintTxt = CreateHUDText(bottomBar.transform, "HintText", "Klik pelanggan di antrean, lalu klik Meja kosong.", Vector2.zero, new Vector2(860, 44), 22, new Color(0.98f, 0.95f, 0.85f));

            // Result Overlay Full-Screen (membekukan & meredupkan seluruh layar saat level selesai)
            GameObject resultOverlay = new GameObject("ResultOverlay");
            resultOverlay.transform.parent = canvasGo.transform;
            Image overlayImg = resultOverlay.AddComponent<Image>();
            overlayImg.color = new Color(0.05f, 0.04f, 0.08f, 0.80f);
            RectTransform ovRt = resultOverlay.GetComponent<RectTransform>();
            ovRt.anchorMin = Vector2.zero;
            ovRt.anchorMax = Vector2.one;
            ovRt.offsetMin = Vector2.zero;
            ovRt.offsetMax = Vector2.zero;

            GameObject resultCard = CreateHUDPanel(resultOverlay.transform, "ResultCard", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680, 440),
                new Color(0.14f, 0.11f, 0.18f, 0.98f), uiSprite);

            TextMeshProUGUI resTitle = CreateHUDText(resultCard.transform, "ResultTitle", "LEVEL SELESAI", new Vector2(0, 145), new Vector2(620, 60), 36, new Color(0.98f, 0.86f, 0.48f));
            TextMeshProUGUI resStats = CreateHUDText(resultCard.transform, "ResultStats", "Total Pendapatan: 0 / 100", new Vector2(0, 45), new Vector2(560, 100), 26, Color.white);

            Button retryBtn = CreateUIButton(resultCard.transform, "RetryButton", "Ulangi Level", new Vector2(-155, -80), new Vector2(240, 58), new Color(0.24f, 0.56f, 0.84f), uiSprite);
            Button nextBtn = CreateUIButton(resultCard.transform, "NextLevelButton", "Level Berikutnya", new Vector2(155, -80), new Vector2(240, 58), new Color(0.22f, 0.72f, 0.40f), uiSprite);
            Button returnBtn = CreateUIButton(resultCard.transform, "ReturnHubButton", "Kembali ke Nexus", new Vector2(0, -155), new Vector2(320, 56), new Color(0.55f, 0.34f, 0.22f), uiSprite);

            resultOverlay.SetActive(false);

            hud.SetupHUD(levelTxt, moneyTxt, timerTxt, comboTxt, hintTxt, resultOverlay, resTitle, resStats, retryBtn, nextBtn, returnBtn);
            return hud;
        }

        private static GameObject CreateHUDPanel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Sprite sprite)
        {
            GameObject go = new GameObject(name);
            go.transform.parent = parent;
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = color;

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private static TextMeshProUGUI CreateHUDText(Transform parent, string name, string text, Vector2 pos, Vector2 size, float fontSize, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.parent = parent;
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return tmp;
        }

        private static Button CreateUIButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color bgColor, Sprite sprite)
        {
            GameObject go = new GameObject(name);
            go.transform.parent = parent;
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = bgColor;

            Button btn = go.AddComponent<Button>();
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            CreateHUDText(go.transform, "Text", label, Vector2.zero, size, 24, Color.white);
            return btn;
        }

        private static bool InstantiateKenneyProp(string objName, Transform parent, Vector3 localPos, Vector3 localScale, Quaternion localRot)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{KENNEY_PROPS_DIR}/{objName}.obj");
            if (asset == null) return false;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            inst.name = objName;
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = localRot;
            inst.transform.localScale = localScale;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit != null)
            {
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
                {
                    Material[] mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] != null && mats[i].shader != urpLit)
                        {
                            Color col = mats[i].HasProperty("_Color") ? mats[i].color : Color.white;
                            Texture tex = mats[i].HasProperty("_MainTex") ? mats[i].mainTexture : null;
                            mats[i].shader = urpLit;
                            if (mats[i].HasProperty("_BaseColor")) mats[i].SetColor("_BaseColor", col);
                            if (mats[i].HasProperty("_BaseMap") && tex != null) mats[i].SetTexture("_BaseMap", tex);
                            if (mats[i].HasProperty("_Smoothness")) mats[i].SetFloat("_Smoothness", 0.35f);
                            EditorUtility.SetDirty(mats[i]);
                        }
                    }
                }
            }

            foreach (Collider c in inst.GetComponentsInChildren<Collider>())
            {
                Object.DestroyImmediate(c);
            }
            return true;
        }

        private static GameObject AddPart(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat, Quaternion localRot = default)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.parent = parent;
            part.transform.localPosition = localPos;
            part.transform.localScale = localScale;
            part.transform.localRotation = (localRot == default) ? Quaternion.identity : localRot;
            part.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            return part;
        }

        private static void AssignPrivateField(Object target, string fieldName, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void AssignPrivateField(Object target, string fieldName, int value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
            {
                prop.intValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
#endif
