# Multiverse Arcade — GDD v3.0: The Nexus & Meta-Layer

**Status:** Draft v3.0 · **Pemilik:** Syafiq (Integrator) · **Branch:** `main`
**Cakupan:** Lapisan hub dan meta-progression. Dokumen ini **menggantikan** GDD v2.0 bagian 2.1 (struktur scene: MainMenu, GameSelection, Loading) dan menambah sistem baru. Bagian lain v2.0 (standar teknis, kolaborasi, QA, desain game masing-masing) tetap berlaku.

---

## 0. Ringkasan Perubahan v2.0 → v3.0

| Area | v2.0 | v3.0 |
|---|---|---|
| Hub | Menu UGUI datar: tombol + 5 kartu | **The Nexus**: dunia 3D kecil yang bisa dijelajahi, 5 portal dimensi |
| Pilih game | Klik kartu | Jalan ke portal (eksplorasi) atau **Quick Jump** (Tab, maks. 3 input) |
| Transisi | Progress bar | **Portal Dive** (masuk) dan **Return Sequence** (keluar) |
| Alasan pindah game | Tidak ada | **Shards** (mata uang bersama), **Sigil** (15 bintang lintas game), **Resonansi Harian** |
| Progres jangka panjang | High score per game | **Restorasi Nexus**: hub berubah visual sesuai Sigil yang terkumpul |
| Kontrak game anggota | `IArcadeGame` | `IArcadeGame` **tidak berubah** + satu panggilan `GameResult` di akhir match |

Prinsip migrasi: backend global (GameManager, SceneLoader, SaveManager, AudioManager, SettingsManager, EventBus, GameRegistry) **dipakai ulang**. Yang diganti adalah lapisan pengalaman.

---

## 1. Fantasi dan Pilar

**Fantasi pemain:** "Aku adalah Wanderer, penjaga Nexus yang retak. Lima dimensi terhubung ke sini. Setiap kali aku menaklukkan satu dimensi, Nexus pulih sedikit."

Pilar hub:
1. **Hub adalah tempat, bukan menu.** Setiap fungsi (pilih game, toko, pengaturan) punya objek fisik di dunia.
2. **Setiap dimensi punya suara dan warna sendiri.** Mendekati portal harus terasa seperti mendekati dunia lain.
3. **Ada alasan untuk kembali dan berpindah.** Meta-layer memberi hadiah untuk keberagaman, bukan untuk grinding satu game.
4. **Tetap cepat.** Pemain yang sudah tahu mau main apa bisa masuk game dalam 3 input (pilar v2.0 tetap berlaku).
5. **Ringan untuk tim.** Anggota lain cukup mengisi data dan mengirim satu hasil match.

---

## 2. Dunia: The Nexus

### 2.1 Tata letak

Platform melingkar obsidian yang melayang di ruang hampa antar-dimensi. Radius area jalan **12 u**; menyeberang dari ujung ke ujung sekitar 5 detik.

```
                 [Portal 1]
        [Portal 5]          [Portal 2]
                  (CORE)
        [Portal 4]          [Portal 3]

   [Prize Counter]   (spawn)   [Terminal]
```

| Objek | Fungsi | Catatan |
|---|---|---|
| **Nexus Core** | Kristal raksasa di tengah; visual progres (lihat 4.4) | Pusat komposisi, sumber cahaya utama |
| **5 Portal** | Satu per game, formasi pentagon menghadap Core | Warna, partikel, dan musik mengikuti `GameInfo` |
| **Prize Counter** | Toko kosmetik (belanja Shards) | Kios dengan NPC robot sederhana |
| **Terminal** | Settings, Credits, Quit | Menggantikan tombol menu lama |
| **Spawn Pad** | Titik awal dan titik kembali dari game | Di sisi selatan, kamera melihat semua portal |

### 2.2 Portal

Setiap portal punya tiga state:

| State | Kondisi | Visual |
|---|---|---|
| **Sealed** | `GameInfo.isEnabled = false` | Bingkai retak, permukaan gelap beku, label nama pemilik + "Sealed" |
| **Open** | Game siap | Permukaan berpusar dengan warna `themeColor`, partikel tersedot ke dalam |
| **Resonating** | Game pilihan Resonansi Harian | Seperti Open + cincin cahaya berdenyut, bonus Shards 2x |

Saat pemain masuk radius **3 u**, muncul **Portal Preview** (world-space panel di samping portal):
- Judul, genre, kontrol singkat
- High score pribadi dan Sigil yang sudah didapat (0–3)
- Preview gameplay (lihat 7.3)
- Prompt `[E] Enter`

### 2.3 Audio spasial

Setiap portal memutar **music stem** game-nya sebagai 3D AudioSource (rolloff logaritmik, max distance 10 u). Di tengah hub hanya terdengar ambience drone Nexus. Berjalan dari portal ke portal otomatis menghasilkan crossfade alami tanpa kode transisi musik.

---

## 3. Alur Pengalaman

### 3.1 State machine aplikasi (v3.0)

```
Boot → Title → Nexus ⇄ (PortalDive → Loading → InGame ⇄ Paused → Result → ReturnSequence) → Nexus
                     ⇄ PrizeCounter / Terminal (overlay, tetap di Nexus)
```

`AppState` baru: `Boot, Title, Nexus, Loading, InGame, Paused, Quit`. `MainMenu` dan `GameSelection` dihapus setelah Nexus lolos smoke test (lihat 10).

### 3.2 Urutan per langkah

1. **Title.** Kamera fly-in pelan dari luar Nexus. Logo muncul, lalu "Press any key". Tidak ada tombol menu di sini.
2. **Nexus.** Kamera turun ke belakang Wanderer di Spawn Pad. Kontrol aktif.
3. **Portal Dive.** Tekan E di portal. Kontrol terkunci, kamera push-in ke permukaan portal (0,8 s), post-process ramp (radial blur + chromatic aberration + lens distortion), pitch audio turun, flash warna `themeColor`, lalu loading async.
4. **Loading.** Layar "terowongan dimensi" (shader full-screen di GlobalCanvas) dengan progress tipis. Tidak ada scene Loading terpisah.
5. **InGame.** Sepenuhnya milik game anggota, seperti v2.0.
6. **Return Sequence.** Setelah game mengirim `GameResult` dan pemain keluar, Wanderer "terlempar" keluar dari portal ke depan portal tersebut. Panel hadiah muncul: Shards dihitung naik, Shards terbang ke counter HUD, Sigil baru menyala di bingkai portal, dan Core bereaksi bila level restorasi naik.

### 3.3 Quick Jump (jalur cepat)

`Tab` membuka radial menu 5 portal. Pilih, lalu Portal Dive dimulai. Bila pemain jauh dari portal, layar berkedip warna dimensi dan Wanderer dipindah ke depan portal lebih dulu, agar kamera tidak menembus Core.
Jalur tercepat: **any key → Tab → klik portal = 3 input.** Memenuhi target v2.0.

### 3.4 Kontrol hub

| Aksi | Keyboard/Mouse | Gamepad |
|---|---|---|
| Gerak | WASD | Left stick |
| Interaksi | E | A / Cross |
| Quick Jump | Tab | Y / Triangle |
| Menu (Terminal cepat) | Esc | Start |

---

## 4. Meta-Layer

### 4.1 Shards (mata uang bersama)

Shards **dihitung oleh hub**, bukan oleh game. Game hanya melaporkan fakta (`GameResult`); `RewardService` yang menentukan hadiah. Ini menjaga ekonomi seimbang lintas lima game buatan orang berbeda.

```
shards = participation + performance + winBonus
participation = 10                       (match selesai, bukan quit di awal)
performance   = 0 / 10 / 20 / 35         (di bawah Bronze / Bronze / Silver / Gold)
winBonus      = 15                       (jika game punya konsep menang dan result.won)
x2 jika game sedang Resonating dan ini match pertama hari itu di game tersebut
cap 100 per match
```

Match dianggap "quit di awal" jika `durationSec < 30` dan tidak `completed`; pemain hanya dapat 0.

**Kalibrasi target:** satu match 3–5 menit menghasilkan sekitar 30–60 Shards. Item termurah terbeli setelah 2–3 match.

### 4.2 Sigil (15 bintang lintas game)

Setiap game punya 3 Sigil: **Bronze, Silver, Gold**, berdasarkan skor yang ambang batasnya ditentukan pemilik game di `GameInfo.sigilThresholds`. Sigil bersifat permanen (high-water mark).

Total 15 Sigil adalah tujuan jangka panjang utama, dan **sengaja mendorong pemain mencoba semua game**, karena Gold di satu game saja hanya memberi 3/15.

### 4.3 Resonansi Harian

Setiap hari satu portal yang Open dipilih **deterministik dari tanggal lokal** (hash tanggal mod jumlah game aktif). Tidak perlu server, dan semua pemain di hari yang sama mendapat portal yang sama (bisa dibahas bareng teman).

### 4.4 Restorasi Nexus

Jumlah Sigil mengubah dunia hub secara bertahap:

| Level | Sigil | Perubahan visual |
|---|---|---|
| 0 Fractured | 0–2 | Core redup dan retak, puing melayang acak, langit gelap |
| 1 Awakening | 3–5 | Core berpendar, retakan mulai bercahaya |
| 2 Stabilizing | 6–9 | Puing menyusun diri menjadi cincin orbit, jembatan cahaya ke portal |
| 3 Resonant | 10–14 | Aurora dimensi di langit, Core berputar |
| 4 Restored | 15 | Core utuh, sekuens sinematik singkat + kosmetik eksklusif "Nexus Warden" |

Setiap kenaikan level diputar sebagai momen kecil saat Return Sequence (kamera menoleh ke Core 1,5 s).

### 4.5 Prize Counter

Katalog kosmetik berbasis ScriptableObject (`SO_Cosmetic`). Hanya visual, tidak ada efek gameplay di game anggota.

| Kategori | Contoh | Harga |
|---|---|---|
| Warna Wanderer | Palet tubuh dan aksen | 80–150 |
| Trail | Jejak langkah, partikel | 150–300 |
| Headgear | Helm, mahkota, antena | 200–400 |
| Emote | Pose/animasi di hub (tombol 1–4) | 250 |
| Portal Frame | Bingkai alternatif untuk portal tertentu | 400–600 |
| Eksklusif | "Nexus Warden" (15 Sigil), tidak dijual | — |

Larangan desain: tidak ada gacha, tidak ada loot box, tidak ada uang nyata.

Implementasi M4 memuat kategori Warna, Trail, dan Headgear (8 item dijual + Nexus Warden). Emote dan Portal Frame masuk backlog.

### 4.6 Backlog (bukan MVP)

- Leaderboard Monolith (papan skor fisik di hub, lokal per perangkat)
- Daily challenge spesifik ("Raih Silver di Arena Clash")
- Foto mode di hub

---

## 5. Wanderer (avatar hub)

- Model low-poly humanoid dari paket CC0 yang sudah ada di project (Kenney), dicatat di `Credits.md`.
- `CharacterController`, kecepatan 5 u/s, akselerasi 0,08 s, deselerasi 0,06 s.
- Game feel: body lean saat berbelok, debu kecil saat mulai lari, idle breathing, kepala menoleh ke portal terdekat dalam radius 5 u.
- Kamera: follow 3/4 sudut tetap (pitch 35°, jarak 8 u), SmoothDamp 0,15 s. Saat masuk radius portal, kamera bergeser framing agar portal dan pemain sama-sama terlihat.

---

## 6. Art & Audio Direction

**Hindari:** cyan-magenta cyberpunk generik, grid neon default, teks semua kapital dengan glow berlebihan.

| Elemen | Arah |
|---|---|
| Basis | Obsidian keunguan gelap (`#0E0B16`), batu dengan rim light hangat |
| Aksen Nexus | Emas pucat (`#E8C77A`), satu-satunya warna milik hub |
| Aksen dimensi | `GameInfo.themeColor`; hanya muncul di dan dekat portal masing-masing |
| Langit | Gradient void + bintang + nebula tipis, berubah per level restorasi |
| Tipografi | Satu display font berlisensi OFL untuk judul + satu sans untuk body, via TMP |
| Post-process | URP Volume: Bloom moderat, Vignette 0,25, Color Adjustments; profil terpisah untuk Portal Dive |
| Audio | Drone ambience Nexus, stem musik per portal (spasial), SFX UI bertema kristal |

Kontras warna dibuat sengaja: hub netral dan hangat, sehingga warna tiap dimensi terasa "bocor" dari portal.

---

## 7. Arsitektur Teknis

### 7.1 Dipakai ulang tanpa perubahan kontrak

`IArcadeGame`, `GameManager` (navigasi), `SceneLoader`, `AudioManager`, `SettingsManager`, `SaveManager` (+ migrasi), `GameRegistry`, `EventBus`, `GlobalPauseOverlay`.

### 7.2 Perubahan pada Core

**`GameResult`** (baru, di `MultiverseArcade.Core`):

```csharp
public struct GameResult
{
    public string gameId;
    public int score;          // dibandingkan dengan sigilThresholds
    public bool hasWinState;   // false untuk game skor-murni (mis. endless)
    public bool won;
    public bool completed;     // match selesai normal, bukan quit
    public float durationSec;
}
```

**`EventBus`**: tambah `OnGameResult(GameResult)` + `RaiseGameResult(...)`. `RaiseGameEnded(id, score)` lama tetap ada dan di-forward sebagai `GameResult { completed = true, hasWinState = false }`, sehingga kode lama tidak rusak.

**`GameInfo`** (field baru):

| Field | Tipe | Kegunaan |
|---|---|---|
| `themeColor` | Color | Warna portal, flash Dive, aksen preview |
| `previewClip` | VideoClip | Preview gameplay 10–15 s, loop |
| `musicStem` | AudioClip | Musik spasial di portal |
| `sigilThresholds` | int[3] | Skor Bronze / Silver / Gold |
| `scoreLabel` | string | Label skor di preview ("Eliminations", "Points") |
| `ownerName` | string | Ditampilkan di portal Sealed |

**`SaveData` v2** (migrasi otomatis dari v1 di `SaveManager.Load`):

```csharp
public int shards;
public List<GameSigilEntry> sigils;        // gameId -> 0..3
public List<string> unlockedCosmetics;
public List<string> equippedCosmetics;
public int restorationLevelSeen;           // untuk memicu momen level-up sekali saja
public string lastResonanceClaimDate;      // "yyyy-MM-dd"
```

### 7.3 Modul baru: `MultiverseArcade.Nexus`

Folder `Assets/_Project/Nexus/`, asmdef `MultiverseArcade.Nexus` → referensi `MultiverseArcade.Core`. Game anggota **tidak boleh** mereferensi modul ini.

| Komponen | Tanggung jawab |
|---|---|
| `RewardService` | Kelas C# murni: `GameResult` + `GameInfo` + tanggal → Shards & Sigil. Bisa diuji EditMode tanpa scene |
| `ResonanceService` | Kelas C# murni: tanggal + daftar game aktif → gameId |
| `WalletService` | Saldo, beli, equip; tulis lewat `SaveManager` |
| `NexusFlow` | State Title / Nexus / Dive / Return di dalam scene Nexus |
| `WandererController` | Gerak, game feel, interaksi |
| `NexusCamera` | Follow, framing portal, push-in Dive |
| `Portal` | State Sealed/Open/Resonating, preview, audio stem |
| `PortalDiveSequence` / `ReturnSequence` | Timeline transisi + Volume ramp |
| `NexusRestoration` | Menerapkan level restorasi ke objek dunia |
| `QuickJumpUI`, `PrizeCounterUI`, `TerminalUI`, `RewardPanelUI` | UI |
| `SO_Cosmetic`, `CosmeticCatalog` | Data kosmetik |

**Preview portal:** satu `VideoPlayer` dengan satu RenderTexture, hanya diputar untuk **portal terdekat**. Portal lain menampilkan frame statis (thumbnail). Ini menjaga budget memori dan decode.

### 7.4 Scene

| Index | Scene | Isi |
|---|---|---|
| 0 | `Bootstrap` | Manager global + GlobalCanvas (pause, overlay terowongan) |
| 1 | `Nexus` | Hub 3D (menggantikan MainMenu + GameSelection + Loading) |
| 2+ | `Game_<Nama>` | Tidak berubah |

### 7.5 Performance budget hub

| Metrik | Target |
|---|---|
| FPS | ≥ 60 di laptop target |
| Batch | < 200 |
| Partikel aktif | < 300 |
| VideoPlayer aktif | 1 |
| Load Nexus dari game | < 3 s |

---

## 8. Kewajiban Anggota Tim (minimal)

Untuk game Jaya, Prima, Brili, Risa, dan Arena Clash:

1. Tetap implementasi `IArcadeGame` (sudah ada di v2.0).
2. Di akhir match, panggil sekali:
   ```csharp
   EventBus.RaiseGameResult(new GameResult {
       gameId = "jaya", score = finalScore, hasWinState = true,
       won = playerWon, completed = true, durationSec = matchTime });
   ```
3. Isi `GameInfo` milik sendiri: `themeColor`, `sigilThresholds`, `scoreLabel`, dan bila sempat `previewClip` + `musicStem`.

Game tanpa preview tetap berfungsi: portal memakai thumbnail statis dan ambience default.

---

## 9. Milestone

| M | Pekerjaan | Output | Gate |
|---|---|---|---|
| M1 | `GameResult`, `GameInfo` v3, SaveData v2 + migrasi, `RewardService`, `ResonanceService` + EditMode test | Ekonomi teruji tanpa visual | Semua test hijau |
| M2 | Scene Nexus greybox: Wanderer, kamera, 5 portal (Sealed/Open), Quick Jump, navigasi ke game dan kembali | Hub fungsional menggantikan menu lama | Smoke test v2.0 8.2 lolos |
| M3 | Portal Dive, terowongan loading, Return Sequence, panel hadiah | Loop lengkap terasa utuh | Pindah game 20x tanpa error |
| M4 | Prize Counter, kosmetik (6–8 item awal), Restorasi Nexus level 0–4, Terminal | Meta-layer lengkap | Playtest: item pertama terbeli ≤ 3 match |
| M5 | Art pass, audio spasial, post-process, preview video, polish | Siap demo | Performance budget terpenuhi |

---

## 10. Migrasi dan Pembersihan

1. Pekerjaan hub dilakukan langsung di `main` (keputusan 2026-12-02). Kode menu lama tetap hidup berdampingan sampai M2 lolos.
2. `MainMenu`, `GameSelection`, `Loading`, `MainMenuUI`, `GameSelectionUI`, `GameCardView`, dan bagian menu di `MultiverseHubBuilder` **dihapus setelah M2 lolos smoke test**, dalam commit terpisah agar mudah di-revert.
3. Builder hub baru (`NexusBuilder`) hanya membangun greybox dan referensi; layout akhir disimpan sebagai prefab, bukan di-generate ulang tiap kali, supaya hasil art pass tidak tertimpa.

---

## 11. Test Matrix Hub

| ID | Area | Skenario | Hasil yang diharapkan |
|---|---|---|---|
| NX-01 | Reward | Match `completed`, skor di bawah Bronze, kalah | 10 Shards |
| NX-02 | Reward | Skor Gold + menang + Resonating, match pertama hari itu | min(2 × 60, 100) = 100 Shards |
| NX-03 | Reward | Quit setelah 10 s | 0 Shards |
| NX-04 | Sigil | Skor Silver setelah sebelumnya Gold | Sigil tetap Gold |
| NX-05 | Resonansi | Tanggal sama, dua kali dijalankan | gameId sama |
| NX-06 | Resonansi | Hanya 1 game aktif | Selalu game itu |
| NX-07 | Save | File v1 lama dimuat | Migrasi ke v2, volume & high score utuh |
| NX-08 | Portal | `isEnabled = false` | Sealed, E tidak bereaksi |
| NX-09 | Quick Jump | Any key → Tab → klik | Masuk game dalam 3 input |
| NX-10 | Flow | Esc saat Portal Dive | Diabaikan, tidak ada state rusak |
| NX-11 | Flow | Kembali dari game | Muncul di depan portal asal, timeScale = 1 |
| NX-12 | Shop | Beli dengan saldo kurang | Ditolak, saldo tidak berubah |
| NX-13 | Restorasi | Sigil 5 → 6 | Momen level-up diputar sekali saja |
| NX-14 | Performa | Berdiri di antara 2 portal | 1 VideoPlayer aktif, ≥ 60 FPS |

---

## 12. Keputusan Terbuka

| Keputusan | Opsi | Rekomendasi |
|---|---|---|
| Versi Unity | Tetap 2022.3.62f3 / naik ke Unity 6 | Tetap 2022.3 sampai rilis; v2.0 menulis Unity 6, tapi project sudah terkunci di 2022.3 |
| Input hub | Input Manager lama / Input System | M2 memakai Input Manager lama (DEC-001, sama dengan game lain); Input System + gamepad ditinjau ulang di M5 |
| Format preview | VideoClip / live render scene | VideoClip (murah, terisolasi dari kode game) |
| Font | Pilihan OFL | Ditentukan di M5, dicatat di `Credits.md` |
| Model Wanderer | Kenney CC0 / model custom anggota | Kenney dulu, slot terbuka untuk model custom |
