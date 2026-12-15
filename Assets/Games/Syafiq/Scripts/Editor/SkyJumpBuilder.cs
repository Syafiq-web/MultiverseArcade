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
    // SkyJumpBuilder: scene dibuat oleh kode.
    // Scene Game_Syafiq tidak disusun dengan drag-and-drop, tapi dibangun oleh skrip ini lewat menu
    // Multiverse > Build Lompat Awan. Builder membuat ulang semuanya dari nol: lampu, kamera, Nimbo,
    // cetakan pijakan/kristal/roket, HUD, partikel, latar, lalu menyambungkannya lewat Configure.
    // Keuntungannya: scene bisa dibuat ulang kapan saja dengan hasil sama, dan perubahan tercatat di kode.
    // Akibatnya: edit manual langsung di scene akan hilang saat builder dijalankan lagi.
    // Skrip ini hanya ada di Unity Editor (folder Editor), tidak ikut ke game yang di-build.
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
        private const string TextureDir = Root + "/Textures/SkyJump";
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

        // Urutan membangun scene.
        // 1. Buat scene kosong.   2. Lampu dan kamera (+ warna langit, awan samping).
        // 3. Nimbo dan roketnya.  4. Spawner beserta cetakan pijakan dan kristal (nonaktif).
        // 5. HUD.                 6. Partikel.          7. Latar burung, pesawat, bintang.
        // 8. SkyJumpGame dan sambungkan semuanya (Configure, ConfigureEffects, ConfigureAudio).
        // 9. Simpan scene ke Assets/Games/Syafiq/Scenes/Game_Syafiq.unity.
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
            SkyEffects effects = BuildEffects(jumper.transform);
            SkyBackdrop backdrop = BuildBackdrop(cam);

            var game = new GameObject("SkyJumpGame").AddComponent<SkyJumpGame>();
            game.Configure(jumper, spawner, cam, hud);
            game.ConfigureEffects(effects, backdrop);
            game.ConfigureAudio(
                new[] { Clip("sfx_sky_bounce_1"), Clip("sfx_sky_bounce_2"), Clip("sfx_sky_bounce_3") },
                Clip("sfx_sky_spring"), Clip("sfx_sky_vanish"), Clip("sfx_sky_crumble"),
                new[] { Clip("sfx_sky_crystal_1"), Clip("sfx_sky_crystal_2") },
                Clip("sfx_sky_countdown"), Clip("sfx_sky_start"), Clip("sfx_sky_gameover"));
            game.ConfigureMusic(Clip("bgm_sky_up_in_the_sky"));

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
            // Tepi awan: satu gumpalan besar per baris, kadang ditemani gumpalan kecil yang menjorok ke dalam.
            // Ukuran, jarak, dan kedalaman diacak tetap (seed) supaya tidak terlihat seperti tumpukan bata.
            const int rows = 8;
            const float step = 2.6f;
            var rng = new System.Random(7);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            foreach (float side in new[] { -1f, 1f })
            {
                var wall = Prim(PrimitiveType.Quad, "Wall", go.transform,
                    new Vector3(side * 18f, 0f, CameraDistance - 1.5f), new Vector3(20f, 30f, 1f), wallMat);
                walls.Add(wall.GetComponent<Renderer>());
                for (int i = 0; i < rows; i++)
                {
                    float y = -5f + i * step + R(-0.5f, 0.5f);
                    float scale = R(0.85f, 1.25f);
                    AddBank(side, new Vector3(side * R(10.2f, 10.9f), y, R(-2.2f, -1.6f)), new Vector3(6f, 2.3f, 2f) * scale);
                    if (rng.NextDouble() < 0.55)
                        AddBank(side, new Vector3(side * R(8.1f, 8.6f), y + R(-0.9f, 0.4f), -2.4f), new Vector3(2.6f, 1.1f, 1.2f) * R(0.8f, 1.15f));
                }
            }

            void AddBank(float side, Vector3 position, Vector3 size)
            {
                Transform cloud = Model($"Cloud_{rng.Next(1, 4)}", "BankCloud", bankRoot, size, bankMat);
                cloud.position = position;
                cloud.rotation = Quaternion.Euler(0f, side > 0f ? 180f : 0f, 0f);
                clouds.Add(cloud);
                bankRenderers.AddRange(cloud.GetComponentsInChildren<Renderer>());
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

        // ---------------------------------------------------------------- Efek dan latar

        private static SkyEffects BuildEffects(Transform nimbo)
        {
            var root = new GameObject("Effects");
            ParticleSystem puff = Burst("Puff", root.transform, "T_Sky_circle_05", 0.55f, 2.6f, 0f, false);
            ParticleSystem debris = Burst("Debris", root.transform, "T_Sky_circle_05", 0.9f, 0.6f, 1.4f, false);
            ParticleSystem sparks = Burst("Sparks", root.transform, "T_Sky_star_06", 0.5f, 1.2f, 0.9f, true);
            ParticleSystem glitter = Burst("Glitter", root.transform, "T_Sky_star_06", 0.55f, 3f, 0f, true);

            // Asap roket: dipancarkan terus dari bawah Nimbo selama roket menyala.
            ParticleSystem trail = Burst("RocketTrail", nimbo, "T_Sky_circle_05", 0.7f, 0.8f, -0.2f, false);
            trail.transform.localPosition = new Vector3(0f, -0.3f, 0.4f);
            var main = trail.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.3f, 1.9f);
            main.startColor = new Color(1f, 0.95f, 0.88f);
            var emission = trail.emission;
            emission.enabled = false;
            emission.rateOverTime = 90f;
            var shape = trail.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.12f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var size = trail.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));

            var fx = root.AddComponent<SkyEffects>();
            fx.Configure(puff, debris, sparks, glitter, trail, new[] { Hex("FFFFFF"), Hex("A9D6F7"), Hex("FFE3A3"), Hex("E8A9DD") });
            return fx;
        }

        /// <param name="gravity">Pengali gravitasi; negatif membuat partikel melayang naik.</param>
        private static ParticleSystem Burst(string name, Transform parent, string texture, float lifetime, float drag, float gravity, bool additive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.maxParticles = 200;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.75f, lifetime);
            main.startSpeed = 0f;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 0f;
            limit.dampen = Mathf.Clamp01(drag * 0.06f);
            limit.drag = drag;

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            color.color = grad;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.35f));
            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMaterial($"M_Fx_{name}", texture, additive);
            r.sortingFudge = -10f;
            return ps;
        }

        private static Material ParticleMaterial(string name, string texture, bool additive)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_Surface", 1f);
            // 0 = alpha biasa untuk debu dan serpihan, 2 = aditif untuk kilau yang bercahaya.
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetTexture("_BaseMap", ParticleTexture($"{TextureDir}/{texture}.png"));
            // Tekstur abu-abu (puncak sekitar 80%); dinaikkan sedikit agar debu dan asap tampak putih bersih.
            mat.SetColor("_BaseColor", additive ? Color.white : new Color(1.25f, 1.25f, 1.25f, 1f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Tekstur Kenney berlatar hitam tanpa alpha; terangnya dijadikan alpha supaya tepinya lembut.</summary>
        private static Texture2D ParticleTexture(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.alphaSource != TextureImporterAlphaSource.FromGrayScale)
            {
                importer.alphaSource = TextureImporterAlphaSource.FromGrayScale;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return Load<Texture2D>(path);
        }

        private static SkyBackdrop BuildBackdrop(SkyCamera cam)
        {
            var root = new GameObject("Backdrop");

            // Burung: siluet ungu tua, sayap berengsel di badan agar bisa dikepakkan.
            Material birdMat = Mat("M_Sky_Bird", Hex("4A3B6E"), Unlit);
            Transform flock = Empty("FlockTemplate", root.transform, Vector3.zero);
            Vector2[] slots = { new Vector2(0f, 0f), new Vector2(-0.9f, -0.45f), new Vector2(-1.8f, -0.9f), new Vector2(-0.9f, 0.5f), new Vector2(-1.8f, 1f) };
            foreach (Vector2 slot in slots)
            {
                Transform bird = Empty("Bird", flock, new Vector3(slot.x, slot.y, 0f));
                foreach (float s in new[] { -1f, 1f })
                {
                    Transform hinge = Empty(s < 0f ? "WingL" : "WingR", bird, Vector3.zero);
                    Prim(PrimitiveType.Cube, "Feathers", hinge, new Vector3(s * 0.26f, 0f, 0f), new Vector3(0.5f, 0.05f, 0.16f), birdMat);
                }
                Prim(PrimitiveType.Sphere, "Body", bird, Vector3.zero, new Vector3(0.32f, 0.13f, 0.13f), birdMat);
            }
            flock.gameObject.SetActive(false);

            // Pesawat kecil di kejauhan dengan garis asap putih di belakangnya.
            Material planeMat = Mat("M_Sky_Plane", Hex("F4F1FA"));
            Material planeStripe = Mat("M_Sky_PlaneStripe", Hex("E07A5F"));
            Transform plane = Empty("PlaneTemplate", root.transform, Vector3.zero);
            var fuselage = Prim(PrimitiveType.Capsule, "Body", plane, Vector3.zero, new Vector3(0.28f, 0.95f, 0.28f), planeMat);
            fuselage.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Prim(PrimitiveType.Cube, "Wing", plane, new Vector3(0.05f, 0f, 0f), new Vector3(0.34f, 0.05f, 1.6f), planeMat);
            Prim(PrimitiveType.Cube, "Tail", plane, new Vector3(-0.78f, 0.22f, 0f), new Vector3(0.22f, 0.38f, 0.05f), planeStripe);
            Prim(PrimitiveType.Cube, "Stripe", plane, new Vector3(0.1f, 0.02f, -0.15f), new Vector3(1.2f, 0.06f, 0.02f), planeStripe);
            var contrail = Empty("Contrail", plane, new Vector3(-0.9f, 0f, 0f)).gameObject.AddComponent<TrailRenderer>();
            contrail.time = 2.4f;
            contrail.widthCurve = AnimationCurve.Linear(0f, 0.18f, 1f, 0.45f);
            contrail.minVertexDistance = 0.2f;
            contrail.sharedMaterial = ParticleMaterial("M_Fx_Contrail", "T_Sky_circle_05", false);
            var trailColor = new Gradient();
            trailColor.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
            contrail.colorGradient = trailColor;
            plane.gameObject.SetActive(false);

            // Bintang: anak kamera, ditabur saat main dan memudar masuk menurut ketinggian.
            var starGo = new GameObject("Stars");
            starGo.transform.SetParent(cam.transform, false);
            starGo.transform.localPosition = new Vector3(0f, 0f, 55f);
            var stars = starGo.AddComponent<ParticleSystem>();
            stars.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = stars.main;
            main.playOnAwake = true;
            main.loop = true;
            main.maxParticles = 200;
            main.startSpeed = 0f;
            main.startLifetime = 100000f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = stars.emission;
            emission.rateOverTime = 0f;
            var shape = stars.shape;
            shape.enabled = false;
            var starRenderer = starGo.GetComponent<ParticleSystemRenderer>();
            starRenderer.sharedMaterial = ParticleMaterial("M_Fx_Stars", "T_Sky_star_06", true);

            var backdrop = root.AddComponent<SkyBackdrop>();
            backdrop.Configure(cam, flock, plane, stars);
            return backdrop;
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
            // Status (kiri) dan bonus (kanan) menempel di samping skor; posisinya diatur SkyJumpHUD tiap frame.
            var status = Text("Status", play.transform, "", 58f, Color.white, top, new Vector2(-120f, -78f), new Vector2(560f, 100f));
            status.rectTransform.pivot = new Vector2(1f, 0.5f);
            status.alignment = TextAlignmentOptions.Right;
            var bonus = Text("Bonus", play.transform, "", 64f, Hex("FFE07A"), top, new Vector2(120f, -78f), new Vector2(420f, 100f));
            bonus.rectTransform.pivot = new Vector2(0f, 0.5f);
            bonus.alignment = TextAlignmentOptions.Left;
            // Garis tepi gelap: teks putih tetap terbaca saat awan putih lewat di belakangnya.
            foreach (var t in new[] { score, details, status, bonus }) t.fontSharedMaterial = OutlineMaterial();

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
            hud.Configure(play, score, details, status, bonus, result, card, title, total, info, replay, exit);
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
