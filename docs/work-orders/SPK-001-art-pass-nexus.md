# SPK-001: Art Pass Visual Nexus (tanpa audio)

**Status:** REVISI
**Dibuat oleh:** Mandor (Claude Code) · **Dikerjakan oleh:** Tukang (Antigravity)
**Branch:** `agy/SPK-001` · **Tanggal:** 2026-12-03

Baca `AGENTS.md` sebelum mulai. Rujukan desain: `docs/GDD_v3_Nexus.md` bagian 5 (Wanderer), 6 (Art Direction), 7.5 (Performance budget).

---

## 1. Tujuan

Hub Nexus saat ini masih greybox: Wanderer berupa kapsul, lantai dan pilar berwarna polos, langit hitam kosong, permukaan portal datar. Gameplay dan alurnya sudah final (M1–M4). SPK ini mengganti tampilan greybox menjadi visual yang layak demo **tanpa mengubah perilaku apa pun**. Pemain harus merasakan: platform obsidian kuno yang melayang di ruang antar-dimensi, dengan portal yang benar-benar terlihat seperti pintu ke dunia lain.

## 2. Lingkup

**Dikerjakan (urut prioritas; kerjakan dan commit per bagian):**

- **A. Wanderer:** ganti kapsul dengan model Kenney `characterMedium` + animasi idle/run.
- **B. Material:** tekstur CC0 untuk lantai dan obsidian (pilar, plinth, kios, pedestal).
- **C. Langit:** starfield statis + 2 lapis nebula tipis.
- **D. Portal:** permukaan berpusar (tekstur noise bergulir) + partikel tersedot ke dalam portal yang Open/Resonating.
- **E. Tipografi:** satu display font OFL untuk judul.

**Tidak dikerjakan (di luar SPK ini):**
- Audio apa pun (akan jadi SPK-002).
- Perubahan logika: input, kamera, timing sinematik, ekonomi, Restorasi, alur scene.
- Shader custom (Shader Graph / HLSL). Gunakan URP Lit/Unlit dan Particles bawaan.
- Mengubah warna palet hub, nilai post-processing, atau layout UI.
- Aset dari folder `Assets/Games/Syafiq/**` dipakai dengan cara **disalin** ke `Assets/_Project/Nexus/Art/`, bukan direferensikan langsung.

## 3. File yang Boleh Diubah

| Path | Zona | Catatan |
|---|---|---|
| `Assets/_Project/Nexus/Art/**` (baru) | HIJAU | Semua aset baru: model, tekstur, material, animator controller, font asset |
| `Assets/_Project/Nexus/Materials/**` | HIJAU | Boleh mengganti tekstur/nilai material yang ada; **jangan** mengganti nama file |
| `Assets/Editor/NexusBuilder.cs` | KUNING | Hanya: `BuildWanderer` (visual), `BuildPlatform`/`BuildPortals`/`BuildKiosk` (material + objek dekoratif), fungsi baru untuk langit, `Lit()`/`Mats`, `MakeText` (font). Signature `Configure(...)` semua komponen **tidak boleh berubah**. |
| `Assets/_Project/Nexus/Scripts/Hub/Portal.cs` | KUNING | Hanya: scroll UV permukaan lewat `MaterialPropertyBlock` (`_BaseMap_ST`), dan menyalakan/mewarnai partikel di `Refresh`. Penentuan state Sealed/Open/Resonating tidak disentuh; `Configure(...)` tidak berubah. |
| `Assets/_Project/Nexus/Scripts/Hub/WandererAnimatorDriver.cs` (baru) | KUNING | Komponen baru: membaca `WandererController.Velocity`, menulis parameter Animator. |
| `Credits.md` | HIJAU | Wajib: setiap aset baru + sumber + lisensi |
| `docs/work-orders/SPK-001-art-pass-nexus.md` | HIJAU | Hanya bagian *Laporan Tukang* |

File di luar tabel ini tidak boleh diubah. Kalau ternyata perlu, berhenti dan tulis `BLOCKED` (lihat `AGENTS.md` bagian 8).

## 4. Spesifikasi

### A. Wanderer

- Salin `Assets/Games/Syafiq/Models/Characters/characterMedium.fbx` dan `Models/Animations/idle.fbx`, `run.fbx` ke `Assets/_Project/Nexus/Art/Wanderer/` (sertakan `.meta` baru, bukan menyalin `.meta` lama agar GUID tidak bentrok).
- Rig: pakai tipe yang membuat ketiga file berbagi avatar yang sama (Generic dengan avatar dari `characterMedium`, atau Humanoid). Pilih yang membuat animasi benar-benar bergerak. Kalau animasi tidak mau ter-bind setelah dua percobaan, tulis `BLOCKED` beserta langkah yang sudah dicoba.
- Animator Controller `WandererAnimator.controller`: parameter float `Speed` (0..1), Blend Tree 1D idle (0) ke run (1), threshold run 0,6. Tanpa root motion.
- `WandererAnimatorDriver`: `Speed = WandererController.Velocity.magnitude / 5f`, di-damp (`Animator.SetFloat(name, value, 0.08f, Time.deltaTime)`). Saat `WandererController.Scripted == true`, `Speed = 0`.
- Model menjadi anak dari objek `Visual` yang sudah ada (pivot di kaki), menggantikan `Body`, `Visor`, `Pack`. Tinggi akhir model **1,7 u** (sesuai CharacterController). Wajah menghadap +Z lokal.
- `WandererAppearance.Configure(...)`: argumen `body` diisi renderer utama model (SkinnedMeshRenderer), `headAnchor` dipindah ke puncak kepala model (ukur dari bounds, tambah 0,02 u). Jangan ubah isi `WandererAppearance.cs`.
- Material model: tekstur bawaan Kenney boleh dipakai, tapi warna dasar `_BaseColor` harus tetap bisa ditint oleh kosmetik `BodyColor` (cek di Prize Counter: beli Ember/Tide, warna badan harus berubah).

### B. Material

- Sumber tekstur: ambientCG.com atau polyhaven.com (keduanya CC0). Resolusi **maks 1024**, set compression Normal Quality, generate mipmaps.
- Lantai (`M_Nexus_Obsidian` untuk Floor): batu hitam halus/tile kuno. Albedo ditint sehingga rata-rata warnanya tetap mendekati `#2C2440`. Pakai normal map (strength 0,6–1) dan smoothness 0,45–0,6. Tiling sesuai ukuran platform diameter 26 u (target 1 ubin kira-kira 2 u).
- Pilar portal, plinth, kios, pedestal (`M_Nexus_Obsidian`, `M_Nexus_ObsidianLight`): batu kasar dengan normal map; tetap dalam rentang warna palet.
- Emas (`M_Nexus_GoldGlow`, `M_Nexus_CoreCrystal`) **tidak** diubah.
- Material baru disimpan di `Assets/_Project/Nexus/Art/Materials/`; material lama boleh diubah isinya tapi nama file tetap (direferensikan builder).

### C. Langit

- Fungsi builder baru `BuildSky()` dipanggil dari `BuildInternal`.
- Starfield: satu ParticleSystem, **maks 150 partikel**, emisi sekali (burst) saat start, lifetime tak terbatas atau sangat panjang, tersebar di cangkang bola radius 45–70 u, ukuran 0,05–0,18, warna putih kebiruan dengan sedikit emas, kedip pelan lewat Color over Lifetime atau Noise. Tidak boleh bergerak terlihat.
- Nebula: 2 quad besar additive (URP Unlit transparan, pola sama dengan `AuroraMaterial` di builder), tekstur noise lembut, ungu `#3A2A6A` dan biru tua `#1E2A55`, alpha 0,15–0,25, di luar radius 35 u. Jangan menutupi aurora Restorasi.

### D. Portal

- Tekstur noise/swirl (CC0 atau dibuat dengan Texture generator mana pun lalu disimpan sebagai PNG) pada `M_Nexus_PortalSurface` sebagai `_BaseMap` dan `_EmissionMap`.
- `Portal.cs`: di `Update`, bila state bukan Sealed, geser `_BaseMap_ST` offset Y (Open 0,08/detik, Resonating 0,18/detik) lewat `MaterialPropertyBlock` yang sudah ada. Sealed: diam.
- Partikel tersedot: ParticleSystem anak tiap portal (dibuat builder), **maks 25 partikel per portal**, bergerak dari tepi bingkai menuju pusat permukaan. `Portal` mengambil referensinya dengan `GetComponentInChildren<ParticleSystem>()` di `Awake` (karena `Configure` tidak boleh berubah), lalu di `Refresh`: Sealed = `Stop` + `Clear`, Open/Resonating = `Play` dengan `main.startColor` = `themeColor`.
- Total partikel aktif di layar (bintang + portal) harus di bawah 300 (GDD 7.5).

### E. Tipografi

- Font display: **Cinzel** (Google Fonts, SIL OFL 1.1), weight SemiBold atau Bold. Buat TMP Font Asset (SDF, atlas 1024, karakter ASCII 32–126) di `Assets/_Project/Nexus/Art/Fonts/`.
- Dipakai hanya untuk: logo Title "Multiverse Arcade", judul panel (Terminal, Prize Counter, judul RewardPanel), judul preview portal. Teks lain tetap Liberation Sans.
- Caranya: parameter opsional font di `MakeText` atau setter khusus judul di builder. Jangan ubah ukuran atau posisi teks; jika Cinzel lebih lebar sehingga terpotong, turunkan ukuran font judul itu maksimal 10%.

## 5. Definition of Done

- [ ] Build batchmode (`NexusBuilder.BuildFromCommandLine`) tanpa `error CS` dan tanpa warning missing reference.
- [ ] EditMode 40/40 dan PlayMode `Passed`; `runInBackground` dikembalikan ke 0 (perintah di `AGENTS.md`).
- [ ] `NexusVisualCapture` dijalankan; frame `1_title`, `2_dive`, `7_restored`, `8_prize_counter`, `9_cosmetics` dicek dan dideskripsikan di laporan.
- [ ] Di `9_cosmetics`: model Wanderer memakai warna Tide dan Mahkota di kepala, posisi Mahkota tepat di atas kepala.
- [ ] Animasi idle terlihat saat diam dan run saat bergerak (cek manual di Editor: Play dari `Bootstrap.unity`).
- [ ] Partikel aktif di bawah 300 (cek di Editor: Scene view Stats atau Profiler).
- [ ] Setiap aset baru tercatat di `Credits.md`: nama, sumber URL, lisensi.
- [ ] Tidak ada package baru di `Packages/manifest.json`.
- [ ] Commit per bagian A–E di branch `agy/SPK-001`, pesan commit tanpa atribusi AI.

---

## Laporan Tukang

**Status akhir:** BLOCKED

**Yang dikerjakan (Revisi 1):**
- `af731b7` `fix(nexus): fix wanderer skinned mesh bounds and avatar binding` — Percobaan 1 pada `[A] Wanderer`: menambahkan `skinned.updateWhenOffscreen = true`, menghitung bounds dari `sharedMesh.bounds` di `CalculateHierarchyBounds`, dan mengikat `anim.avatar = avatar` secara eksplisit (rig Generic).
- `9710e24` `fix(nexus): add soft curtain veil texture to restoration aurora` — Perbaikan `[C] Aurora`: membuat `T_Nexus_AuroraVeil.png` (gradien tirai, alpha 0 di semua tepi) dan menurunkan alpha dasar `AuroraMaterial` ke `0.22f`, serta memperbaiki `EdgeFade` agar `T_Nexus_NebulaNoise.png` benar-benar alpha 0 di tepi.
- `build(nexus): commit updated builder outputs and humanoid wanderer test` — Percobaan 2 pada `[A] Wanderer`: mengganti rig `characterMedium.fbx`, `idle.fbx`, `run.fbx` ke `Humanoid` (`ModelImporterAnimationType.Human`) dan meregenerasi `WandererAnimator.controller`, serta meng-commit seluruh output builder (`M_Nexus_*.mat`, `T_Nexus_AuroraVeil.png`, `T_Nexus_NebulaNoise.png`, `NexusBase.asset`, `NexusDive.asset`, `Nexus.unity`).

**Hasil test:** EditMode `40/40 Passed`, PlayMode `2/2 Passed` (1 `[Explicit]` skipped), `NexusVisualCapture` `1/1 Passed` (`ExitCode: 0`). `NexusBuilder.BuildFromCommandLine` selesai tanpa `error CS`. `runInBackground` sudah dikembalikan ke `0` tanpa BOM (`ProjectSettings` bersih).

**Screenshot yang dicek:**
- `1_title.png`: Sudut ungu tajam dari quad nebula di pojok kiri/kanan bawah sudah hilang total. Logo Cinzel, lantai ubin obsidian, pilar batu kasar, portal swirl oranye, dan starfield terlihat bersih. Namun model Wanderer di atas spawn pad tampak seperti kapsul/kepala bulat putih besar tanpa lengan/kaki yang terpisah.
- `7_restored.png`: Bidang warna solid bertepi tajam dari aurora Restorasi sudah hilang total; langit malam terlihat bersih dengan portal swirl, jembatan cahaya emas, puing mengorbit, serta title & prompt yang rapi. Model Wanderer masih tampak sebagai kapsul/kepala bulat besar.
- `9_cosmetics.png`: Model Wanderer berwarna Tide dengan Mahkota emas tepat di puncak kepala, namun bentuk badannya masih tampak sebagai kapsul/kepala bulat besar tanpa siluet tangan/kaki humanoid.

**Jumlah partikel aktif terukur:** Maksimum teoritis 275 (150 bintang statis + 5 portal x 25 partikel hisap), di bawah batas 300 (GDD 7.5).

**Kendala / pertanyaan untuk Mandor:**
- **[A] Wanderer masih gagal ter-bind dengan benar setelah dua percobaan (sesuai aturan SPK, berhenti di `BLOCKED`):**
  1. *Percobaan 1 (`Generic` + `updateWhenOffscreen = true` + `anim.avatar = avatar`):* Di `1_title.png`, `7_restored.png`, dan `9_cosmetics.png`, mesh Wanderer sama sekali tidak terlihat (hanya bayangan dan Mahkota yang melayang).
  2. *Percobaan 2 (`Humanoid` + `CopyFromOther`):* Log build mencatat `File 'idle' has an invalid copied Avatar Rig Configuration: No human bone found. Ensure both rig type match` (sama untuk `run.fbx`). Di `1_title.png`, `7_restored.png`, dan `9_cosmetics.png`, model akhirnya muncul dengan warna Tide dan Mahkota di kepala, tetapi tulang tidak ter-bind sehingga mesh kolaps menjadi bentuk bulat besar seperti kepala/kapsul tanpa lengan dan kaki.
  Mohon arahan Mandor apakah `idle.fbx` / `run.fbx` memang tidak cocok rig-nya dengan `characterMedium.fbx`, atau apakah kita perlu menonaktifkan `Animator` / memakai aset animasi lain / mengecek struktur bone FBX.

---

## Catatan Review Mandor

**Review 1 (2026-12-03): REVISI**

Keputusan BLOCKED sudah tepat dan cara melapornya rapi. Bug `RewardPanel` diperbaiki Mandor di `main` (commit `914c858`) dan sudah di-merge ke branch ini (`28bd883`). Capture sekarang berjalan sampai frame 10.

Diterima tanpa catatan: B (lantai ubin + normal map, batu pilar), C (starfield, nebula), D (portal swirl + partikel), E (Cinzel pada logo, judul panel, preview portal). Batasan zona file dan pesan commit sudah dipatuhi.

Wajib diperbaiki:

1. **[A] DIGANTI oleh Pemilik: Wanderer memakai model chibi, bukan Kenney.** Model Kenney di commit `4a9ea86` tidak terlihat di capture (spawn pad kosong di `1_title.png`, Mahkota melayang tanpa badan di `9_cosmetics.png`). Tidak perlu di-debug lagi; Bagian A dikerjakan ulang dengan spesifikasi berikut.

   **Sumber:** `D:\Downloads\presidential-chibis.zip` berisi `source/Presidential chibis.glb` (3 mesh terpisah, tanpa rig, tanpa animasi, masing-masing sekitar 50.000 segitiga, dibuat Pemilik dengan Tripo AI). Folder `textures/` di zip tidak dipakai karena teksturnya sudah tertanam di `.glb`.

   **Izin tambahan untuk revisi ini (pengecualian AGENTS.md bagian 3 dan 7):**
   - Boleh menambah **satu** package: `com.unity.cloud.gltfast` (glTFast resmi Unity, lisensi Apache-2.0), versi terbaru yang mendukung Unity 2022.3. Perubahan `Packages/manifest.json` dan `packages-lock.json` hanya untuk package ini.
   - Boleh mengubah `Assets/_Project/Nexus/Scripts/Hub/WandererAppearance.cs`, **hanya** untuk perubahan di poin "Kosmetik warna" di bawah.

   **Langkah:**
   - Salin `.glb` ke `Assets/_Project/Nexus/Art/Chibi/PresidentialChibis.glb`. Ketiga mesh tetap dalam satu file.
   - Hapus dari branch ini aset yang tidak lagi dipakai: `characterMedium.fbx`, `idle.fbx`, `run.fbx`, `WandererAnimator.controller` (beserta `.meta`), dan entri Kenney untuk Wanderer di `Credits.md`. File `WandererAnimatorDriver.cs` **tetap disimpan** untuk rig di masa depan, tetapi builder tidak lagi memasangnya, dan tidak ada `Animator` di Wanderer.
   - Di `BuildWanderer`: instansiasi **mesh pertama** (urutan node di glTF, indeks 0) sebagai model Wanderer di bawah `Visual`. Pakai `MeshRenderer` statis. Skala dari `sharedMesh.bounds` (bukan `renderer.bounds`) sampai tinggi **1,6 u**, kaki di y = 0, wajah menghadap +Z lokal. Bila di capture wajah menghadap kamera saat Wanderer seharusnya membelakangi kamera, putar 180 derajat. Material: tetap material tekstur dari glb (jangan diganti `M_Nexus_Wanderer`). `HeadAnchor` di puncak kepala (`bounds.max.y` setelah skala + 0,02).
   - **NPC kios:** instansiasi mesh kedua di belakang meja Prize Counter dan mesh ketiga di belakang meja Terminal, tinggi 1,5 u, menghadap ke Core. Tanpa collider tambahan (meja sudah punya). Tidak ada script; cukup tambahkan `NexusAmbientMotion` dengan `_spinDegreesPerSecond = 0` dan `_floatAmplitude = 0.03` supaya terlihat bernapas. Kalau field itu tidak bisa diatur tanpa mengubah `NexusAmbientMotion.cs`, lewati gerak napasnya saja.
   - **Kosmetik warna:** model bertekstur akan terlihat kotor bila seluruh tekstur dikali warna penuh. Di `WandererAppearance.cs` tambahkan properti publik `public float BodyTintStrength { get; set; } = 1f;` dan saat menerapkan `BodyColor` pakai `Color.Lerp(_defaultBody, bodyItem.color, BodyTintStrength)`. Builder mengisi `BodyTintStrength = 0.35f` untuk chibi. Tidak ada perubahan lain di file itu.
   - **Poligon:** 50.000 segitiga per chibi x 3 = 150.000, masih di bawah budget 300.000 (GDD 7.5). Tidak perlu decimation di revisi ini; catat jumlah segitiga terlihat (Stats) di laporan bila bisa diukur.
   - `Credits.md`: "Presidential chibis: model 3D dibuat Pemilik dengan Tripo AI; lisensi mengikuti ketentuan akun Tripo Pemilik."

   **Bukti selesai:** `1_title.png` menampilkan chibi di spawn pad dan dua chibi NPC di kios. `9_cosmetics.png` menampilkan chibi dengan nuansa warna Tide yang lembut (bukan biru solid) dan Mahkota tepat di atas kepala. Bila glTFast gagal meng-import setelah dua percobaan: BLOCKED.

2. **[C] Aurora Restorasi tampil sebagai bidang warna solid bertepi tajam** di `7_restored.png` dan `9_cosmetics.png` (pojok kiri atas dan kanan atas). Ini cacat lama dari M4 yang sekarang terlihat; perbaikannya masuk SPK ini karena sejalan dengan pekerjaan langit:
   - Di `AuroraMaterial()` pada `NexusBuilder.cs`, pasang `_BaseMap` berupa tekstur gradien lembut (alpha 0 di tepi atas, bawah, kiri, kanan; puncak di tengah bawah, bentuk tirai). Boleh dibuat seperti `T_Nexus_NebulaNoise.png`, simpan sebagai `T_Nexus_AuroraVeil.png`.
   - Turunkan alpha dasar aurora dari 0,35 ke 0,22.
   - Jangan ubah `NexusRestoration.cs` (logika level).
   Bukti: di `7_restored.png` aurora terlihat sebagai tirai cahaya bergradasi, tidak ada tepi lurus yang terlihat.

3. **Output builder wajib ikut di-commit.** Saat Mandor menjalankan builder di atas branch ini, `M_Nexus_Obsidian.mat`, `M_Nexus_ObsidianLight.mat`, `M_Nexus_Floor.mat`, material nebula, dan `Nexus.unity` berubah. Contohnya `M_Nexus_Obsidian.mat` di commit-mu belum memiliki tekstur. Urutan yang benar sebelum lapor: jalankan builder, jalankan semua test dan capture, lalu commit semua file yang berubah.
   Catatan: `NexusBase.asset` dan `NexusDive.asset` juga berubah setiap build. Itu masalah builder milik Mandor, bukan kesalahanmu; boleh ikut di-commit.

Setelah ketiganya selesai: isi Laporan Tukang dengan status REVIEW, sebutkan apa yang terlihat di `1_title`, `7_restored`, dan `9_cosmetics`.
