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
    // Alat di Unity Editor untuk menyusun scene Game_Syafiq lewat kode.
    // Edit manual di scene akan hilang kalau alat ini dijalankan lagi.
    public static class SkyJumpBuilder
    {
        // Folder utama game
        private const string Root = "Assets/Games/Syafiq";
        // Lokasi scene
        private const string ScenePath = Root + "/Scenes/Game_Syafiq.unity";
        // Folder model 3D
        private const string ModelDir = Root + "/Models/SkyJump";
        // Folder suara
        private const string AudioDir = Root + "/Audio/SkyJump";
        // Folder warna (material)
        private const string MaterialDir = Root + "/Materials/SkyJump";
        // Folder font
        private const string FontDir = Root + "/Fonts/SkyJump";
        // Folder gambar
        private const string TextureDir = Root + "/Textures/SkyJump";

        // Nama shader tanpa cahaya
        private const string Unlit = "Universal Render Pipeline/Unlit";
        // Jarak kamera dari permainan: 21 m
        private const float CameraDistance = 21f;

        // Font untuk semua tulisan
        private static TMP_FontAsset _font;

        // Logika menu Multiverse > Build Lompat Awan
        [MenuItem("Multiverse/Build Lompat Awan", false, 1)]
        // Fungsi yang jalan saat menu diklik
        public static void BuildFromMenu()
        {
            // Tawarkan simpan scene yang terbuka dulu, baru susun scene
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
        }

        // Logika menyusun scene lewat command line
        public static void BuildFromCommandLine()
        {
            // Coba susun scene
            try
            {
                // Jalankan penyusunan
                Build();
                // Tutup Unity dengan tanda berhasil
                EditorApplication.Exit(0);
            }
            // Kalau ada error
            catch (Exception ex)
            {
                // Catat error-nya
                Debug.LogException(ex);
                // Tutup Unity dengan tanda gagal
                EditorApplication.Exit(1);
            }
        }

        // Urutan membangun scene
        private static void Build()
        {
            // Buat folder material kalau belum ada
            Directory.CreateDirectory(MaterialDir);
            // Perbarui daftar aset Unity
            AssetDatabase.Refresh();
            // Siapkan font
            _font = EnsureFont();
            // Buat scene kosong
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Pasang lampu
            BuildLight();
            // Pasang kamera
            SkyCamera cam = BuildCamera();
            // Buat Nimbo
            JumperController jumper = BuildNimbo();
            // Buat pemasang awan beserta cetakannya
            PlatformSpawner spawner = BuildSpawner();
            // Buat tampilan skor
            SkyJumpHUD hud = BuildHud();
            // Buat partikel
            SkyEffects effects = BuildEffects(jumper.transform);
            // Buat hiasan latar
            SkyBackdrop backdrop = BuildBackdrop(cam);

            // Pasang pengatur utama game
            var game = new GameObject("SkyJumpGame").AddComponent<SkyJumpGame>();
            // Sambungkan Nimbo, awan, kamera, dan tampilan
            game.Configure(jumper, spawner, cam, hud);
            // Sambungkan partikel dan latar
            game.ConfigureEffects(effects, backdrop);
            // Sambungkan semua efek suara
            game.ConfigureAudio(
                new[] { Clip("sfx_sky_bounce_1"), Clip("sfx_sky_bounce_2"), Clip("sfx_sky_bounce_3") },
                Clip("sfx_sky_spring"), Clip("sfx_sky_vanish"), Clip("sfx_sky_crumble"),
                new[] { Clip("sfx_sky_crystal_1"), Clip("sfx_sky_crystal_2") },
                Clip("sfx_sky_countdown"), Clip("sfx_sky_start"), Clip("sfx_sky_gameover"));
            // Sambungkan musik latar
            game.ConfigureMusic(Clip("bgm_sky_up_in_the_sky"));

            // Pasang EventSystem supaya tombol bisa diklik
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule), typeof(SingleEventSystem));

            // Simpan scene, berhenti dengan error kalau gagal
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException($"Gagal menyimpan {ScenePath}");
            // Simpan semua aset
            AssetDatabase.SaveAssets();
            // Tulis pesan berhasil di Console
            Debug.Log($"[SkyJumpBuilder] Scene Lompat Awan tersimpan di {ScenePath}");
        }

        // Membuat cahaya matahari dan cahaya sekitar
        private static void BuildLight()
        {
            // Buat objek matahari
            var light = new GameObject("Sun").AddComponent<Light>();
            // Cahaya searah seperti matahari
            light.type = LightType.Directional;
            // Warna cahaya kekuningan
            light.color = Hex("FFF1DC");
            // Terang cahaya
            light.intensity = 1.05f;
            // Tanpa bayangan
            light.shadows = LightShadows.None;
            // Arah datangnya cahaya
            light.transform.rotation = Quaternion.Euler(42f, 28f, 0f);

            // Tanpa gambar langit, warnanya diatur kamera
            RenderSettings.skybox = null;
            // Cahaya sekitar memakai tiga warna
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Warna cahaya dari atas
            RenderSettings.ambientSkyColor = Hex("B9B4E6");
            // Warna cahaya dari samping
            RenderSettings.ambientEquatorColor = Hex("9A8FC4");
            // Warna cahaya dari bawah
            RenderSettings.ambientGroundColor = Hex("7C6FA8");
        }

        // Membuat kamera, dinding, dan awan di kedua sisi layar
        private static SkyCamera BuildCamera()
        {
            // Buat objek kamera utama
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            // Posisi kamera
            go.transform.position = new Vector3(0f, 4.2f, -CameraDistance);
            // Pasang komponen kamera
            var cam = go.AddComponent<Camera>();
            // Background memakai satu warna
            cam.clearFlags = CameraClearFlags.SolidColor;
            // Lebar sudut pandang kamera
            cam.fieldOfView = 35f;
            // Jarak terdekat yang terlihat
            cam.nearClipPlane = 1f;
            // Jarak terjauh yang terlihat
            cam.farClipPlane = 80f;
            // Pengaturan kamera untuk URP
            go.AddComponent<UniversalAdditionalCameraData>();
            // Pendengar suara
            go.AddComponent<AudioListener>();

            // Warna dinding samping
            Material wallMat = Mat("M_Sky_Wall", Color.white, Unlit);
            // Warna awan samping
            Material bankMat = Mat("M_Sky_Bank", Color.white);
            // Daftar dinding samping
            var walls = new List<Renderer>();
            // Daftar awan samping
            var clouds = new List<Transform>();
            // Daftar penampil gambar awan samping
            var bankRenderers = new List<Renderer>();
            // Induk untuk semua awan samping
            var bankRoot = new GameObject("CloudBanks").transform;

            // Jumlah baris awan samping
            const int rows = 8;
            // Jarak antar baris
            const float step = 2.6f;
            // Pengacak dengan hasil yang selalu sama
            var rng = new System.Random(7);
            // Angka acak di antara dua nilai
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            // Ulangi untuk sisi kiri dan kanan
            foreach (float side in new[] { -1f, 1f })
            {
                // Pasang dinding, penutup saat Nimbo pindah sisi
                var wall = Prim(PrimitiveType.Quad, "Wall", go.transform,
                    new Vector3(side * 18f, 0f, CameraDistance - 1.5f), new Vector3(20f, 30f, 1f), wallMat);
                // Masukkan ke daftar dinding
                walls.Add(wall.GetComponent<Renderer>());
                // Ulangi untuk setiap baris
                for (int i = 0; i < rows; i++)
                {
                    // Tinggi baris, sedikit diacak
                    float y = -5f + i * step + R(-0.5f, 0.5f);
                    // Ukuran awan, sedikit diacak
                    float scale = R(0.85f, 1.25f);
                    // Pasang awan samping yang besar
                    AddBank(side, new Vector3(side * R(10.2f, 10.9f), y, R(-2.2f, -1.6f)), new Vector3(6f, 2.3f, 2f) * scale);
                    // Kadang-kadang tambah awan kecil
                    if (rng.NextDouble() < 0.55)
                        // Pasang awan kecil yang lebih ke dalam
                        AddBank(side, new Vector3(side * R(8.1f, 8.6f), y + R(-0.9f, 0.4f), -2.4f), new Vector3(2.6f, 1.1f, 1.2f) * R(0.8f, 1.15f));
                }
            }

            // Memasang satu awan samping
            void AddBank(float side, Vector3 position, Vector3 size)
            {
                // Pilih salah satu dari tiga model awan
                Transform cloud = Model($"Cloud_{rng.Next(1, 4)}", "BankCloud", bankRoot, size, bankMat);
                // Taruh di posisinya
                cloud.position = position;
                // Balik arahnya untuk sisi kanan
                cloud.rotation = Quaternion.Euler(0f, side > 0f ? 180f : 0f, 0f);
                // Masukkan ke daftar awan samping
                clouds.Add(cloud);
                // Masukkan penampil gambarnya ke daftar
                bankRenderers.AddRange(cloud.GetComponentsInChildren<Renderer>());
            }

            // Pasang script kamera
            var sky = go.AddComponent<SkyCamera>();
            // Sambungkan kamera, warna langit tiap area, dan awan samping
            sky.Configure(cam, new[] { Hex("F0A58F"), Hex("A678B8"), Hex("3E3A86"), Hex("1E2058"), Hex("0B0B22") },
                clouds.ToArray(), rows * step, bankRenderers.ToArray(), walls.ToArray());
            // Kembalikan script kamera
            return sky;
        }

        // Membuat karakter Nimbo dari bentuk dasar Unity
        private static JumperController BuildNimbo()
        {
            // Warna badan: hijau mint
            Material mint = Mat("M_Nimbo_Body", Hex("8FE3C8"));
            // Warna perut: mint muda
            Material belly = Mat("M_Nimbo_Belly", Hex("D9FBEF"));
            // Warna mata dan mulut: gelap
            Material dark = Mat("M_Nimbo_Dark", Hex("17332C"));
            // Warna pipi: pink
            Material pink = Mat("M_Nimbo_Cheek", Hex("F59AB5"));
            // Warna kilau mata: putih
            Material white = Mat("M_Nimbo_Shine", Color.white, Unlit);

            // Induk Nimbo
            var root = new GameObject("Nimbo").transform;
            // Induk semua bagian tubuh
            Transform visual = Empty("Visual", root, Vector3.zero);
            // Badan
            Prim(PrimitiveType.Sphere, "Body", visual, new Vector3(0f, 0.56f, 0f), new Vector3(1f, 1.12f, 0.95f), mint);
            // Perut
            Prim(PrimitiveType.Sphere, "Belly", visual, new Vector3(0f, 0.38f, -0.13f), new Vector3(0.68f, 0.6f, 0.74f), belly);
            // Ulangi untuk sisi kiri dan kanan
            foreach (float s in new[] { -1f, 1f })
            {
                // Mata
                Prim(PrimitiveType.Sphere, "Eye", visual, new Vector3(s * 0.18f, 0.72f, -0.42f), new Vector3(0.14f, 0.19f, 0.1f), dark);
                // Kilau mata
                Prim(PrimitiveType.Sphere, "Shine", visual, new Vector3(s * 0.18f - 0.025f, 0.765f, -0.468f), Vector3.one * 0.05f, white);
                // Pipi
                Prim(PrimitiveType.Sphere, "Cheek", visual, new Vector3(s * 0.32f, 0.59f, -0.36f), new Vector3(0.14f, 0.09f, 0.08f), pink);
                // Tangan
                Prim(PrimitiveType.Sphere, "Hand", visual, new Vector3(s * 0.52f, 0.46f, -0.08f), new Vector3(0.24f, 0.3f, 0.24f), mint);
                // Kaki
                Prim(PrimitiveType.Sphere, "Foot", visual, new Vector3(s * 0.22f, 0.08f, -0.08f), new Vector3(0.3f, 0.18f, 0.36f), mint);
            }
            // Mulut
            Prim(PrimitiveType.Sphere, "Mouth", visual, new Vector3(0f, 0.6f, -0.46f), new Vector3(0.1f, 0.06f, 0.06f), dark);

            // Induk jambul
            Transform crest = Empty("Crest", visual, new Vector3(0f, 1.06f, 0f));
            // Jambul bawah
            Prim(PrimitiveType.Sphere, "Puff1", crest, new Vector3(0f, 0.08f, 0f), Vector3.one * 0.3f, mint);
            // Jambul tengah
            Prim(PrimitiveType.Sphere, "Puff2", crest, new Vector3(0.07f, 0.25f, 0f), Vector3.one * 0.22f, mint);
            // Jambul atas
            Prim(PrimitiveType.Sphere, "Puff3", crest, new Vector3(0.18f, 0.33f, 0f), Vector3.one * 0.14f, mint);

            // Buat roket di punggung
            Transform rocket = BuildRocket(visual);
            // Posisi roket
            rocket.localPosition = new Vector3(0f, 0.5f, 0.75f);
            // Ukuran roket
            rocket.localScale = Vector3.one * 1.9f;
            // Sembunyikan sampai roket diambil
            rocket.gameObject.SetActive(false);

            // Pasang script gerak Nimbo
            var jumper = root.gameObject.AddComponent<JumperController>();
            // Sambungkan badan, jambul, dan roket
            jumper.Configure(visual, crest, rocket.gameObject);
            // Kembalikan script gerak Nimbo
            return jumper;
        }

        // Membuat model roket dari bentuk dasar Unity
        private static Transform BuildRocket(Transform parent)
        {
            // Warna badan roket: krem
            Material body = Mat("M_Rocket_Body", Hex("FFF3E0"));
            // Warna ujung dan sirip: merah
            Material red = Mat("M_Rocket_Red", Hex("E8583F"));
            // Warna jendela: biru
            Material glass = Mat("M_Rocket_Window", Hex("3F7FC4"));
            // Warna api: kuning
            Material flame = Mat("M_Rocket_Flame", Hex("FFC247"), Unlit);

            // Induk roket
            Transform root = Empty("Rocket", parent, Vector3.zero);
            // Badan roket
            Prim(PrimitiveType.Capsule, "Body", root, Vector3.zero, new Vector3(0.48f, 0.5f, 0.48f), body);
            // Ujung roket
            Prim(PrimitiveType.Sphere, "Nose", root, new Vector3(0f, 0.36f, 0f), new Vector3(0.44f, 0.5f, 0.44f), red);
            // Jendela
            Prim(PrimitiveType.Sphere, "Window", root, new Vector3(0f, 0.02f, -0.2f), new Vector3(0.2f, 0.2f, 0.12f), glass);
            // Ulangi untuk sirip kiri dan kanan
            foreach (float s in new[] { -1f, 1f })
            {
                // Sirip
                var fin = Prim(PrimitiveType.Cube, "Fin", root, new Vector3(s * 0.27f, -0.32f, 0f), new Vector3(0.1f, 0.34f, 0.2f), red);
                // Miringkan sirip
                fin.transform.localRotation = Quaternion.Euler(0f, 0f, s * 24f);
            }
            // Api di bawah roket
            Prim(PrimitiveType.Sphere, "Flame", root, new Vector3(0f, -0.62f, 0f), new Vector3(0.26f, 0.5f, 0.26f), flame);
            // Kembalikan roketnya
            return root;
        }

        // Membuat cetakan awan dan item
        private static PlatformSpawner BuildSpawner()
        {
            // Daftar warna awan, urutannya sama dengan daftar jenis awan
            Material[] mats =
            {
                // Awan biasa: putih
                Mat("M_Cloud_Normal", Hex("FFFFFF")),
                // Awan bergerak: biru
                Mat("M_Cloud_Moving", Hex("8CC7F5")),
                // Awan pegas: kuning
                Mat("M_Cloud_Spring", Hex("FFE3A3")),
                // Awan hilang: pink
                Mat("M_Cloud_Vanishing", Hex("E3A0D8"))
            };

            // Induk untuk semua awan
            var root = new GameObject("PlatformSpawner").transform;
            // Buat cetakan awan
            var platform = new GameObject("PlatformTemplate").AddComponent<Platform>();
            // Tempelkan ke induknya
            platform.transform.SetParent(root, false);
            // Induk model awan, untuk diubah ukurannya
            Transform cloud = Empty("Cloud", platform.transform, Vector3.zero);
            // Pasang model awan hasil download
            Transform mesh = Model("Cloud_1", "Mesh", cloud, new Vector3(1.06f, 0.85f, 1.2f), mats[0]);
            // Geser ke belakang supaya tidak menutupi Nimbo
            mesh.localPosition = new Vector3(0f, -0.33f, 1.1f);
            // Pasang model pegas
            Transform spring = Model("Bouncer", "Spring", platform.transform, new Vector3(0.95f, 0.7f, 0.95f), null);
            // Posisi pegas
            spring.localPosition = new Vector3(0f, 0.08f, 0.95f);
            // Sambungkan model, pegas, dan daftar warna
            platform.Configure(cloud, cloud.GetComponentsInChildren<Renderer>(), spring.gameObject, mats);
            // Sembunyikan, karena hanya cetakan
            platform.gameObject.SetActive(false);

            // Buat cetakan item
            var pickup = new GameObject("PickupTemplate").AddComponent<SkyPickup>();
            // Tempelkan ke induknya
            pickup.transform.SetParent(root, false);
            // Pasang model kristal hasil download
            Transform gem = Model("Gem_Pink", "Crystal", pickup.transform, new Vector3(0.68f, 1f, 0.68f), Mat("M_Crystal", Hex("38E0D0")));
            // Buat model roket
            Transform rocket = BuildRocket(pickup.transform);
            // Ukuran roket
            rocket.localScale = Vector3.one * 1.3f;
            // Sambungkan kristal dan roket
            pickup.Configure(gem.gameObject, rocket.gameObject);
            // Sembunyikan, karena hanya cetakan
            pickup.gameObject.SetActive(false);

            // Pasang script pemasang awan
            var spawner = root.gameObject.AddComponent<PlatformSpawner>();
            // Sambungkan cetakan awan dan item
            spawner.Configure(platform, pickup);
            // Kembalikan script pemasang awan
            return spawner;
        }

        // Membuat semua partikel
        private static SkyEffects BuildEffects(Transform nimbo)
        {
            // Induk semua partikel
            var root = new GameObject("Effects");
            // Debu saat mendarat
            ParticleSystem puff = Burst("Puff", root.transform, "T_Sky_circle_05", 0.55f, 2.6f, 0f, false);
            // Serpihan awan pink
            ParticleSystem debris = Burst("Debris", root.transform, "T_Sky_circle_05", 0.9f, 0.6f, 1.4f, false);
            // Percikan awan kuning
            ParticleSystem sparks = Burst("Sparks", root.transform, "T_Sky_star_06", 0.5f, 1.2f, 0.9f, true);
            // Kilau kristal
            ParticleSystem glitter = Burst("Glitter", root.transform, "T_Sky_star_06", 0.55f, 3f, 0f, true);

            // Asap roket, menempel pada Nimbo
            ParticleSystem trail = Burst("RocketTrail", nimbo, "T_Sky_circle_05", 0.7f, 0.8f, -0.2f, false);
            // Posisi asap di bawah Nimbo
            trail.transform.localPosition = new Vector3(0f, -0.3f, 0.4f);
            // Ambil pengaturan utama asap
            var main = trail.main;
            // Kecepatan asap
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            // Ukuran asap
            main.startSize = new ParticleSystem.MinMaxCurve(1.3f, 1.9f);
            // Warna asap
            main.startColor = new Color(1f, 0.95f, 0.88f);
            // Ambil pengaturan jumlah asap
            var emission = trail.emission;
            // Matikan sampai roket diambil
            emission.enabled = false;
            // Jumlah asap per detik
            emission.rateOverTime = 90f;
            // Ambil pengaturan bentuk semburan
            var shape = trail.shape;
            // Aktifkan bentuk semburan
            shape.enabled = true;
            // Semburan berbentuk kerucut
            shape.shapeType = ParticleSystemShapeType.Cone;
            // Lebar sudut semburan
            shape.angle = 14f;
            // Lebar lubang semburan
            shape.radius = 0.12f;
            // Arahkan ke bawah
            shape.rotation = new Vector3(90f, 0f, 0f);
            // Ambil pengaturan perubahan ukuran
            var size = trail.sizeOverLifetime;
            // Aktifkan perubahan ukuran
            size.enabled = true;
            // Asap makin lama makin besar
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));

            // Pasang script partikel
            var fx = root.AddComponent<SkyEffects>();
            // Sambungkan semua partikel dan warna debu
            fx.Configure(puff, debris, sparks, glitter, trail, new[] { Hex("FFFFFF"), Hex("A9D6F7"), Hex("FFE3A3"), Hex("E8A9DD") });
            // Kembalikan script partikel
            return fx;
        }

        // Membuat satu jenis partikel
        private static ParticleSystem Burst(string name, Transform parent, string texture, float lifetime, float drag, float gravity, bool additive)
        {
            // Buat objek partikel
            var go = new GameObject(name);
            // Tempelkan ke induknya
            go.transform.SetParent(parent, false);
            // Pasang komponen partikel
            var ps = go.AddComponent<ParticleSystem>();
            // Hentikan dulu sebelum diatur
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            // Ambil pengaturan utama
            var main = ps.main;
            // Langsung aktif saat game mulai
            main.playOnAwake = true;
            // Aktif terus
            main.loop = true;
            // Paling banyak 200 partikel
            main.maxParticles = 200;
            // Lama hidup partikel, sedikit diacak
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.75f, lifetime);
            // Kecepatan awal nol, nanti diatur script
            main.startSpeed = 0f;
            // Pengaruh gravitasi
            main.gravityModifier = gravity;
            // Partikel tidak ikut bergerak bersama induknya
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            // Ambil pengaturan jumlah partikel
            var emission = ps.emission;
            // Tidak muncul sendiri, hanya saat dipanggil script
            emission.rateOverTime = 0f;
            // Ambil pengaturan bentuk semburan
            var shape = ps.shape;
            // Matikan, posisinya diatur script
            shape.enabled = false;

            // Ambil pengaturan batas kecepatan
            var limit = ps.limitVelocityOverLifetime;
            // Aktifkan
            limit.enabled = true;
            // Kecepatan akhirnya nol
            limit.limit = 0f;
            // Seberapa cepat partikel melambat
            limit.dampen = Mathf.Clamp01(drag * 0.06f);
            // Hambatan udara
            limit.drag = drag;

            // Ambil pengaturan perubahan warna
            var color = ps.colorOverLifetime;
            // Aktifkan
            color.enabled = true;
            // Siapkan perubahan warna
            var grad = new Gradient();
            // Warna tetap putih, lalu memudar sampai hilang
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            // Terapkan perubahan warna
            color.color = grad;
            // Ambil pengaturan perubahan ukuran
            var size = ps.sizeOverLifetime;
            // Aktifkan
            size.enabled = true;
            // Partikel makin lama makin kecil
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.35f));
            // Ambil pengaturan putaran
            var rotation = ps.rotationOverLifetime;
            // Aktifkan
            rotation.enabled = true;
            // Putar pelan ke arah acak
            rotation.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

            // Ambil penampil gambar partikel
            var r = go.GetComponent<ParticleSystemRenderer>();
            // Pasang gambar partikelnya
            r.sharedMaterial = ParticleMaterial($"M_Fx_{name}", texture, additive);
            // Tampilkan di depan objek lain
            r.sortingFudge = -10f;
            // Kembalikan partikelnya
            return ps;
        }

        // Membuat material transparan untuk partikel
        private static Material ParticleMaterial(string name, string texture, bool additive)
        {
            // Lokasi file material
            string path = $"{MaterialDir}/{name}.mat";
            // Cari material yang sudah ada
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            // Kalau belum ada
            if (mat == null)
            {
                // Buat material partikel baru
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                // Simpan sebagai file
                AssetDatabase.CreateAsset(mat, path);
            }
            // Jadikan transparan
            mat.SetFloat("_Surface", 1f);
            // Pilih mode campur: bercahaya atau biasa
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            // Campur menurut transparansi gambar
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            // Mode bercahaya menambah terang, mode biasa menutupi
            mat.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            // Jangan menutupi objek transparan lain
            mat.SetInt("_ZWrite", 0);
            // Aktifkan mode transparan di shader
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            // Gambar setelah objek padat
            mat.renderQueue = (int)RenderQueue.Transparent;
            // Pasang gambar partikel
            mat.SetTexture("_BaseMap", ParticleTexture($"{TextureDir}/{texture}.png"));
            // Warna dasar, dibuat lebih terang untuk debu dan asap
            mat.SetColor("_BaseColor", additive ? Color.white : new Color(1.25f, 1.25f, 1.25f, 1f));
            // Tandai berubah supaya tersimpan
            EditorUtility.SetDirty(mat);
            // Kembalikan materialnya
            return mat;
        }

        // Mengatur gambar partikel: latar hitamnya dijadikan transparan
        private static Texture2D ParticleTexture(string path)
        {
            // Ambil pengaturan impor gambar
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            // Kalau belum pernah diatur
            if (importer.alphaSource != TextureImporterAlphaSource.FromGrayScale)
            {
                // Bagian gelap gambar dijadikan transparan
                importer.alphaSource = TextureImporterAlphaSource.FromGrayScale;
                // Gunakan transparansinya
                importer.alphaIsTransparency = true;
                // Gambar tidak diulang di tepi
                importer.wrapMode = TextureWrapMode.Clamp;
                // Simpan dan impor ulang
                importer.SaveAndReimport();
            }
            // Kembalikan gambarnya
            return Load<Texture2D>(path);
        }

        // Membuat cetakan burung, pesawat, dan bintang
        private static SkyBackdrop BuildBackdrop(SkyCamera cam)
        {
            // Induk semua hiasan latar
            var root = new GameObject("Backdrop");

            // Warna burung: ungu tua
            Material birdMat = Mat("M_Sky_Bird", Hex("4A3B6E"), Unlit);
            // Cetakan kawanan burung
            Transform flock = Empty("FlockTemplate", root.transform, Vector3.zero);
            // Posisi lima burung dalam kawanan
            Vector2[] slots = { new Vector2(0f, 0f), new Vector2(-0.9f, -0.45f), new Vector2(-1.8f, -0.9f), new Vector2(-0.9f, 0.5f), new Vector2(-1.8f, 1f) };
            // Ulangi untuk setiap posisi
            foreach (Vector2 slot in slots)
            {
                // Buat satu burung
                Transform bird = Empty("Bird", flock, new Vector3(slot.x, slot.y, 0f));
                // Ulangi untuk sayap kiri dan kanan
                foreach (float s in new[] { -1f, 1f })
                {
                    // Engsel sayap, supaya bisa mengepak
                    Transform hinge = Empty(s < 0f ? "WingL" : "WingR", bird, Vector3.zero);
                    // Sayap
                    Prim(PrimitiveType.Cube, "Feathers", hinge, new Vector3(s * 0.26f, 0f, 0f), new Vector3(0.5f, 0.05f, 0.16f), birdMat);
                }
                // Badan burung
                Prim(PrimitiveType.Sphere, "Body", bird, Vector3.zero, new Vector3(0.32f, 0.13f, 0.13f), birdMat);
            }
            // Sembunyikan, karena hanya cetakan
            flock.gameObject.SetActive(false);

            // Warna pesawat: putih
            Material planeMat = Mat("M_Sky_Plane", Hex("F4F1FA"));
            // Warna garis pesawat: oranye
            Material planeStripe = Mat("M_Sky_PlaneStripe", Hex("E07A5F"));
            // Cetakan pesawat
            Transform plane = Empty("PlaneTemplate", root.transform, Vector3.zero);
            // Badan pesawat
            var fuselage = Prim(PrimitiveType.Capsule, "Body", plane, Vector3.zero, new Vector3(0.28f, 0.95f, 0.28f), planeMat);
            // Rebahkan badannya
            fuselage.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            // Sayap pesawat
            Prim(PrimitiveType.Cube, "Wing", plane, new Vector3(0.05f, 0f, 0f), new Vector3(0.34f, 0.05f, 1.6f), planeMat);
            // Ekor pesawat
            Prim(PrimitiveType.Cube, "Tail", plane, new Vector3(-0.78f, 0.22f, 0f), new Vector3(0.22f, 0.38f, 0.05f), planeStripe);
            // Garis di badan pesawat
            Prim(PrimitiveType.Cube, "Stripe", plane, new Vector3(0.1f, 0.02f, -0.15f), new Vector3(1.2f, 0.06f, 0.02f), planeStripe);

            // Garis asap di belakang pesawat
            var contrail = Empty("Contrail", plane, new Vector3(-0.9f, 0f, 0f)).gameObject.AddComponent<TrailRenderer>();
            // Lama asap bertahan
            contrail.time = 2.4f;
            // Lebar asap, makin ke belakang makin lebar
            contrail.widthCurve = AnimationCurve.Linear(0f, 0.18f, 1f, 0.45f);
            // Kerapatan titik asap
            contrail.minVertexDistance = 0.2f;
            // Pasang gambar asap
            contrail.sharedMaterial = ParticleMaterial("M_Fx_Contrail", "T_Sky_circle_05", false);
            // Siapkan perubahan warna asap
            var trailColor = new Gradient();
            // Warna putih, lalu memudar
            trailColor.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
            // Terapkan ke asap
            contrail.colorGradient = trailColor;
            // Sembunyikan, karena hanya cetakan
            plane.gameObject.SetActive(false);

            // Buat objek bintang
            var starGo = new GameObject("Stars");
            // Tempelkan ke kamera supaya selalu ikut
            starGo.transform.SetParent(cam.transform, false);
            // Taruh jauh di belakang
            starGo.transform.localPosition = new Vector3(0f, 0f, 55f);
            // Pasang komponen partikel
            var stars = starGo.AddComponent<ParticleSystem>();
            // Hentikan dulu sebelum diatur
            stars.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            // Ambil pengaturan utama
            var main = stars.main;
            // Langsung aktif saat game mulai
            main.playOnAwake = true;
            // Aktif terus
            main.loop = true;
            // Paling banyak 200 bintang
            main.maxParticles = 200;
            // Bintang tidak bergerak
            main.startSpeed = 0f;
            // Dibuat sangat lama supaya tidak hilang
            main.startLifetime = 100000f;
            // Posisinya mengikuti kamera
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            // Ambil pengaturan jumlah
            var emission = stars.emission;
            // Tidak muncul sendiri, ditabur oleh script
            emission.rateOverTime = 0f;
            // Ambil pengaturan bentuk semburan
            var shape = stars.shape;
            // Matikan, posisinya diatur script
            shape.enabled = false;
            // Ambil penampil gambar bintang
            var starRenderer = starGo.GetComponent<ParticleSystemRenderer>();
            // Pasang gambar bintang
            starRenderer.sharedMaterial = ParticleMaterial("M_Fx_Stars", "T_Sky_star_06", true);

            // Pasang script latar
            var backdrop = root.AddComponent<SkyBackdrop>();
            // Sambungkan kamera, burung, pesawat, dan bintang
            backdrop.Configure(cam, flock, plane, stars);
            // Kembalikan script latar
            return backdrop;
        }

        // Membuat tampilan skor dan kartu hasil
        private static SkyJumpHUD BuildHud()
        {
            // Buat kanvas tampilan
            var go = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            // Tampil di depan layar
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            // Ambil pengatur ukuran layar
            var scaler = go.GetComponent<CanvasScaler>();
            // Ukuran tulisan menyesuaikan layar
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            // Ukuran layar acuan
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            // Menyesuaikan tinggi layar
            scaler.matchWidthOrHeight = 1f;

            // Titik acuan: tengah atas layar
            var top = new Vector2(0.5f, 1f);
            // Titik acuan: tengah layar
            var middle = new Vector2(0.5f, 0.5f);
            // Kelompok tampilan saat bermain
            var play = Group("Play", go.transform);
            // Angka skor
            var score = Text("Score", play.transform, "0", 104f, Color.white, top, new Vector2(0f, -78f), new Vector2(700f, 120f));
            // Tulisan ketinggian dan kristal
            var details = Text("Details", play.transform, "", 34f, Hex("FFF1DC"), top, new Vector2(0f, -150f), new Vector2(700f, 50f));
            // Tulisan pesan
            var status = Text("Status", play.transform, "", 58f, Color.white, top, new Vector2(-120f, -78f), new Vector2(560f, 100f));
            // Pesan menempel dari sisi kanannya
            status.rectTransform.pivot = new Vector2(1f, 0.5f);
            // Rata kanan
            status.alignment = TextAlignmentOptions.Right;
            // Tulisan bonus
            var bonus = Text("Bonus", play.transform, "", 64f, Hex("FFE07A"), top, new Vector2(120f, -78f), new Vector2(420f, 100f));
            // Bonus menempel dari sisi kirinya
            bonus.rectTransform.pivot = new Vector2(0f, 0.5f);
            // Rata kiri
            bonus.alignment = TextAlignmentOptions.Left;

            // Beri garis tepi gelap supaya terbaca di depan awan
            foreach (var t in new[] { score, details, status, bonus }) t.fontSharedMaterial = OutlineMaterial();

            // Kelompok kartu hasil
            var result = Group("Result", go.transform);
            // Sembunyikan dulu
            result.alpha = 0f;
            // Matikan tombolnya dulu
            result.interactable = result.blocksRaycasts = false;
            // Latar gelap di belakang kartu
            result.gameObject.AddComponent<Image>().color = new Color(0.07f, 0.06f, 0.16f, 0.55f);

            // Buat kartu hasil
            var card = new GameObject("Card", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            // Tempelkan ke kelompoknya
            card.SetParent(result.transform, false);
            // Ukuran kartu
            card.sizeDelta = new Vector2(620f, 700f);
            // Warna krem dengan sudut membulat
            Round(card.GetComponent<Image>(), Hex("FFF8EE"), 0.12f);

            // Warna tulisan: ungu tua
            Color ink = Hex("352C63");
            // Judul hasil
            var title = Text("Title", card, "", 54f, ink, middle, new Vector2(0f, 270f), new Vector2(560f, 70f));
            // Skor akhir
            var total = Text("Total", card, "", 150f, Hex("D8603F"), middle, new Vector2(0f, 145f), new Vector2(560f, 170f));
            // Rincian hasil
            var info = Text("Info", card, "", 34f, Hex("6A5F96"), middle, new Vector2(0f, -25f), new Vector2(560f, 160f));
            // Tombol Main lagi
            Button replay = MakeButton("Replay", card, "Main lagi", new Vector2(0f, -175f), ink, Color.white);
            // Tombol Kembali ke Nexus
            Button exit = MakeButton("Exit", card, "Kembali ke Nexus", new Vector2(0f, -275f), Hex("E9DFF5"), ink);

            // Pasang script tampilan
            var hud = go.AddComponent<SkyJumpHUD>();
            // Sambungkan semua tulisan dan tombol
            hud.Configure(play, score, details, status, bonus, result, card, title, total, info, replay, exit);
            // Kembalikan script tampilan
            return hud;
        }

        // Membuat kelompok tampilan selebar layar
        private static CanvasGroup Group(string name, Transform parent)
        {
            // Buat objek kelompok
            var rt = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            // Tempelkan ke induknya
            rt.SetParent(parent, false);
            // Mulai dari pojok kiri bawah
            rt.anchorMin = Vector2.zero;
            // Sampai pojok kanan atas
            rt.anchorMax = Vector2.one;
            // Tanpa jarak dari tepi
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            // Kembalikan kelompoknya
            return rt.GetComponent<CanvasGroup>();
        }

        // Membuat satu tulisan
        private static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
            Vector2 anchor, Vector2 position, Vector2 box)
        {
            // Buat objek tulisan
            var go = new GameObject(name, typeof(RectTransform));
            // Tempelkan ke induknya
            go.transform.SetParent(parent, false);
            // Pasang komponen tulisan
            var t = go.AddComponent<TextMeshProUGUI>();
            // Pilih font
            t.font = _font;
            // Isi tulisannya
            t.text = text;
            // Ukuran huruf
            t.fontSize = size;
            // Huruf tebal
            t.fontStyle = FontStyles.Bold;
            // Warna tulisan
            t.color = color;
            // Rata tengah
            t.alignment = TextAlignmentOptions.Center;
            // Tulisan tidak menghalangi klik
            t.raycastTarget = false;
            // Ambil pengatur posisi
            var rt = t.rectTransform;
            // Titik acuan posisi
            rt.anchorMin = rt.anchorMax = anchor;
            // Posisi tulisan
            rt.anchoredPosition = position;
            // Ukuran kotak tulisan
            rt.sizeDelta = box;
            // Kembalikan tulisannya
            return t;
        }

        // Membuat satu tombol
        private static Button MakeButton(string name, Transform parent, string label, Vector2 position, Color fill, Color ink)
        {
            // Buat objek tombol
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            // Tempelkan ke induknya
            go.transform.SetParent(parent, false);
            // Ambil pengatur posisi
            var rt = (RectTransform)go.transform;
            // Posisi tombol
            rt.anchoredPosition = position;
            // Ukuran tombol
            rt.sizeDelta = new Vector2(460f, 82f);
            // Warna tombol dengan sudut membulat
            Round(go.GetComponent<Image>(), fill, 0.16f);

            // Ambil komponen tombol
            var button = go.GetComponent<Button>();
            // Matikan navigasi keyboard supaya Spasi tidak terbaca dua kali
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            // Ambil pengaturan warna
            var colors = button.colors;
            // Warna saat kursor di atas tombol
            colors.highlightedColor = new Color(0.86f, 0.86f, 0.86f);
            // Warna saat ditekan
            colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
            // Warna saat terpilih
            colors.selectedColor = Color.white;
            // Terapkan warnanya
            button.colors = colors;
            // Tulisan di dalam tombol
            Text("Label", go.transform, label, 36f, ink, new Vector2(0.5f, 0.5f), Vector2.zero, rt.sizeDelta);
            // Kembalikan tombolnya
            return button;
        }

        // Membuat sudut gambar membulat
        private static void Round(Image image, Color color, float cornerDensity)
        {
            // Pakai gambar kotak bersudut bulat bawaan Unity
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            // Sudutnya tidak ikut melar
            image.type = Image.Type.Sliced;
            // Besar lengkungan sudut
            image.pixelsPerUnitMultiplier = cornerDensity;
            // Warna gambar
            image.color = color;
        }

        // Menyiapkan font Baloo 2, dibuat sekali lalu dipakai lagi
        private static TMP_FontAsset EnsureFont()
        {
            // Lokasi file font
            string path = $"{FontDir}/Baloo2 SDF.asset";
            // Cari font yang sudah ada
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            // Kalau sudah ada, pakai itu
            if (existing != null) return existing;

            // Buat font Unity dari file Baloo 2
            var asset = TMP_FontAsset.CreateFontAsset(Load<Font>($"{FontDir}/Baloo2-wght.ttf"), 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
            // Siapkan huruf, angka, dan tanda baca
            string ascii = new string(Enumerable.Range(32, 95).Select(i => (char)i).ToArray());
            // Masukkan semuanya, beri peringatan kalau ada yang hilang
            if (!asset.TryAddCharacters(ascii, out string missing)) Debug.LogWarning($"[SkyJumpBuilder] Glyph hilang: {missing}");
            // Kunci isi font
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            // Simpan sebagai file
            AssetDatabase.CreateAsset(asset, path);
            // Beri nama gambar font
            asset.atlasTextures[0].name = "Baloo2 SDF Atlas";
            // Simpan gambar font ke dalam filenya
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            // Beri nama material font
            asset.material.name = "Baloo2 SDF Material";
            // Simpan material font ke dalam filenya
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            // Tandai berubah supaya tersimpan
            EditorUtility.SetDirty(asset);
            // Simpan semua aset
            AssetDatabase.SaveAssets();
            // Kembalikan fontnya
            return asset;
        }

        // Membuat garis tepi gelap untuk tulisan
        private static Material OutlineMaterial()
        {
            // Lokasi file material garis tepi
            string path = $"{FontDir}/Baloo2 SDF Outline.mat";
            // Cari material yang sudah ada
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            // Kalau sudah ada, pakai itu
            if (mat != null) return mat;
            // Salin dari material font
            mat = new Material(_font.material);
            // Aktifkan garis tepi
            mat.EnableKeyword("OUTLINE_ON");
            // Tebalkan huruf sedikit
            mat.SetFloat("_FaceDilate", 0.15f);
            // Tebal garis tepi
            mat.SetFloat("_OutlineWidth", 0.22f);
            // Warna garis tepi: ungu gelap
            mat.SetColor("_OutlineColor", Hex("2A2352"));
            // Simpan sebagai file
            AssetDatabase.CreateAsset(mat, path);
            // Kembalikan materialnya
            return mat;
        }

        // Memuat aset, dan berhenti dengan error kalau tidak ditemukan
        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            // Cari aset di lokasinya
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            // Berhenti dengan error kalau tidak ada
            if (asset == null) throw new FileNotFoundException($"Aset tidak ditemukan: {path}");
            // Kembalikan asetnya
            return asset;
        }

        // Memuat file suara
        private static AudioClip Clip(string name) => Load<AudioClip>($"{AudioDir}/{name}.ogg");

        // Mengubah kode warna menjadi warna Unity
        private static Color Hex(string hex) =>
            ColorUtility.TryParseHtmlString("#" + hex, out Color c) ? c : throw new ArgumentException(hex);

        // Membuat material berwarna, atau memakai yang sudah ada
        private static Material Mat(string name, Color color, string shader = "Universal Render Pipeline/Lit")
        {
            // Lokasi file material
            string path = $"{MaterialDir}/{name}.mat";
            // Cari material yang sudah ada
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            // Kalau belum ada
            if (mat == null)
            {
                // Buat material baru
                mat = new Material(Shader.Find(shader));
                // Simpan sebagai file
                AssetDatabase.CreateAsset(mat, path);
            }
            // Pasang warnanya
            mat.SetColor("_BaseColor", color);
            // Kurangi kilap permukaannya
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
            // Tandai berubah supaya tersimpan
            EditorUtility.SetDirty(mat);
            // Kembalikan materialnya
            return mat;
        }

        // Membuat objek kosong
        private static Transform Empty(string name, Transform parent, Vector3 position)
        {
            // Buat objek kosong
            var t = new GameObject(name).transform;
            // Tempelkan ke induknya
            t.SetParent(parent, false);
            // Taruh di posisinya
            t.localPosition = position;
            // Kembalikan objeknya
            return t;
        }

        // Membuat bentuk dasar (bola, kotak, kapsul)
        private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material mat)
        {
            // Buat bentuk dasar Unity
            var go = GameObject.CreatePrimitive(type);
            // Beri nama
            go.name = name;
            // Hapus Collider bawaannya karena tidak dipakai
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            // Tempelkan ke induknya
            go.transform.SetParent(parent, false);
            // Posisinya
            go.transform.localPosition = position;
            // Ukurannya
            go.transform.localScale = scale;
            // Warnanya
            go.GetComponent<Renderer>().sharedMaterial = mat;
            // Kembalikan bentuknya
            return go;
        }

        // Memasang model 3D dan menyesuaikan ukurannya
        private static Transform Model(string model, string name, Transform parent, Vector3 size, Material mat)
        {
            // Buat induk model
            Transform holder = Empty(name, null, Vector3.zero);
            // Buat pengatur ukuran
            Transform fit = Empty("Fit", holder, Vector3.zero);
            // Pasang file model 3D
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"{ModelDir}/{model}.fbx"));
            // Tempelkan ke pengatur ukuran
            go.transform.SetParent(fit, true);
            // Ambil semua bagian model
            var renderers = go.GetComponentsInChildren<Renderer>();
            // Ukuran bagian pertama
            Bounds b = renderers[0].bounds;
            // Gabungkan ukuran semua bagian
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            // Geser model ke tengah
            go.transform.position -= b.center;
            // Sesuaikan dengan ukuran yang diminta
            fit.localScale = new Vector3(size.x / b.size.x, size.y / b.size.y, size.z / b.size.z);
            // Kalau warnanya ditentukan
            if (mat != null)
                // Ganti warna semua bagian
                foreach (var r in renderers) r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
            // Tempelkan ke induk tujuannya
            holder.SetParent(parent, false);
            // Kembalikan modelnya
            return holder;
        }
    }
}
