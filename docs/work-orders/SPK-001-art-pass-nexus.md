# SPK-001: Art Pass Visual Nexus (tanpa audio)

**Status:** OPEN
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

**Status akhir:** <REVIEW / BLOCKED>

**Yang dikerjakan:**
- <ringkas per commit>

**Hasil test:** EditMode <x/40>, PlayMode <x/x>

**Screenshot yang dicek:** <nama file + apa yang terlihat>

**Jumlah partikel aktif terukur:** <angka>

**Kendala / pertanyaan untuk Mandor:**
- <kosongkan bila tidak ada>

---

## Catatan Review Mandor

<diisi Mandor>
