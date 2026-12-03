# SPK-002: Audio Nexus

**Status:** DONE
**Dibuat oleh:** Mandor (Claude Code) · **Dikerjakan oleh:** Tukang (Antigravity)
**Branch:** `agy/SPK-002` · **Tanggal:** 2026-12-03

Baca `AGENTS.md` sebelum mulai. Rujukan desain: `docs/GDD_v3_Nexus.md` bagian 2.3 (audio spasial) dan 6 (Art & Audio Direction).

---

## 1. Tujuan

Nexus saat ini hanya memutar BGM arcade yang sama dengan Arena Clash, dan semua momen penting (Portal Dive, mendarat, hadiah, belanja) masih senyap. Setelah SPK ini, Nexus punya identitas bunyi sendiri: dengung tenang di tengah platform, musik tiap dimensi terdengar makin keras saat pemain mendekati portalnya, dan setiap aksi penting punya suara pendek bertema kristal dan batu.

## 2. Yang Sudah Disiapkan Mandor (jangan diubah)

- `Assets/_Project/Nexus/Scripts/Hub/NexusSfx.cs`: enum `NexusCue` (11 momen) dan `NexusSfx.Play(cue)`. Semua titik pemicu sudah terpasang di sinematik dan panel. Komponen `NexusSfx` sudah ada di objek `_NexusFlow` dengan daftar klip kosong (senyap).
- `GameManager`: saat masuk game, musik diambil dari `GameInfo.musicStem`. Arena Clash sudah diisi `bgm_arcade_action.wav`.
- Saat kembali ke Nexus, `GameManager` memutar `AudioManager` default music. Itulah slot untuk drone Nexus (lihat bagian 4.B).

## 3. Lingkup

**Dikerjakan (commit per bagian):**
- **A. Klip audio:** 11 SFX + 1 drone ambience + 1 dengung portal Sealed.
- **B. Drone Nexus:** dipasang sebagai default music `AudioManager` di Bootstrap.
- **C. Audio spasial portal:** AudioSource 3D per portal, volumenya mengikuti Settings.
- **D. Wiring SFX:** isi `NexusSfx` dari builder.
- **E. Test wiring:** satu file test EditMode baru.

**Tidak dikerjakan:**
- Mengubah file mana pun di Bagian 2 atau Zona MERAH lain di `AGENTS.md`.
- Audio Mixer / AudioMixerGroup baru (volume tetap lewat `AudioManager` dan `SettingsManager`).
- Musik untuk game anggota lain (portal mereka Sealed, cukup dengung Sealed).

## 4. File yang Boleh Diubah

| Path | Zona | Catatan |
|---|---|---|
| `Assets/_Project/Nexus/Audio/**` (baru) | HIJAU | Semua klip baru |
| `Assets/_Project/Nexus/Scripts/Hub/SettingsScaledAudio.cs` (baru) | KUNING | Lihat 5.C |
| `Assets/_Project/Nexus/Scripts/Hub/Portal.cs` | KUNING | Hanya: ambil `AudioSource` anak di `Awake`, lalu di `Refresh` atur `clip` + `Play`/`Stop`. Penentuan state tidak disentuh, `Configure(...)` tidak berubah. |
| `Assets/Editor/NexusBuilder.cs` | KUNING | Hanya: `BuildPortals` (tambah anak AudioSource), fungsi baru `BuildSfx()` yang mengisi `NexusSfx.Configure(...)`, dan di `WireBootstrap` pemanggilan `AudioManager.SetAudioClips(...)` untuk drone. |
| `Assets/_Project/Tests/EditMode/NexusAudioWiringTests.cs` (baru) | HIJAU | Lihat 5.E |
| `Credits.md` | HIJAU | Setiap klip: sumber, lisensi |
| `docs/work-orders/SPK-002-audio-nexus.md` | HIJAU | Hanya bagian Laporan Tukang |

File di luar tabel tidak boleh diubah. Butuh file lain: BLOCKED (`AGENTS.md` bagian 8).

## 5. Spesifikasi

### A. Klip audio

- **Sumber yang diizinkan:** paket audio Kenney (kenney.nl, CC0), freesound.org **hanya** yang berlisensi CC0, atau dibuat sendiri secara prosedural dengan Python standard library (`wave`, `math`, `struct`; contoh pola ada di `Assets/Games/Syafiq/Audio/generate_audio.py`). Skrip generator boleh disimpan di `Assets/_Project/Nexus/Audio/Source~/` (folder bertanda `~` tidak diimpor Unity).
- **Format:** WAV 44,1 kHz. SFX mono, maksimal 1,5 detik, tanpa jeda hening di awal. Drone stereo. Puncak di sekitar -3 dBFS, semua SFX terdengar setara (tidak ada yang mengagetkan).
- **Import settings:** SFX `Decompress On Load`. Drone dan dengung Sealed `Compressed In Memory`, Vorbis quality 70, `Load In Background`.
- **Karakter bunyi:** kristal, batu, udara, gema halus. **Dilarang:** laser, beep sci-fi, chiptune, suara "cyberpunk" generik.

| Cue | File | Arah bunyi |
|---|---|---|
| `PortalDive` | `sfx_nexus_dive.wav` | Hembusan menurun 0,8 detik, sinkron dengan kamera menukik |
| `Blink` | `sfx_nexus_blink.wav` | Kilau pendek 0,15 detik |
| `ReturnLand` | `sfx_nexus_land.wav` | Hentakan lembut di batu + denting kristal tipis |
| `RewardOpen` | `sfx_nexus_reward.wav` | Gong kristal rendah, hangat |
| `ShardArrive` | `sfx_nexus_shard.wav` | Denting sangat pendek (dibunyikan hingga 14 kali beruntun, harus tetap enak) |
| `Purchase` | `sfx_nexus_purchase.wav` | Dua nada naik, cerah |
| `PurchaseDenied` | `sfx_nexus_denied.wav` | Ketukan tumpul, tidak kasar |
| `Equip` | `sfx_nexus_equip.wav` | Klik logam/kain kecil |
| `PanelOpen` | `sfx_nexus_panel_open.wav` | Geser kaca naik, sangat halus |
| `PanelClose` | `sfx_nexus_panel_close.wav` | Geser kaca turun |
| `QuickJumpOpen` | `sfx_nexus_quickjump.wav` | Hembusan melingkar singkat |
| Drone | `amb_nexus_drone.wav` | Dengung gelap dan tenang 20 sampai 40 detik, loop mulus tanpa klik di sambungan |
| Dengung Sealed | `amb_portal_sealed.wav` | Dengung dingin rendah 4 sampai 8 detik, loop mulus |

Total ukuran file audio baru maksimal 15 MB.

### B. Drone Nexus

Di `WireBootstrap`: ambil komponen `AudioManager` di `_GLOBAL_MANAGERS`, panggil `SetAudioClips(click, hover, drone)`. Klip click dan hover tetap `Assets/_Project/Audio/sfx_ui_click.wav` dan `sfx_ui_hover.wav`; `drone` = `amb_nexus_drone.wav`. Tandai scene dirty dan simpan seperti kode yang sudah ada.

### C. Audio spasial portal

- `BuildPortals`: tiap portal mendapat anak `PortalAudio` di titik tengah permukaan dengan `AudioSource`: `loop = true`, `playOnAwake = false`, `spatialBlend = 1`, `rolloffMode = Logarithmic`, `minDistance = 2`, `maxDistance = 10`, `dopplerLevel = 0`, `clip` awal = dengung Sealed. Tambahkan `SettingsScaledAudio`.
- `Portal.Refresh`: Open/Resonating dan `Info.musicStem` tidak null: `clip = musicStem`, `Play()`, base volume 0,8. Sealed: `clip` = dengung Sealed (klip awal), `maxDistance = 5`, `Play()`, base volume 0,25. Volume diatur lewat `SettingsScaledAudio`, bukan langsung.
- `SettingsScaledAudio` (komponen baru): field `AudioSource source`, `float baseVolume`, `enum Channel { Music, Sfx }`. Volume akhir = `baseVolume x SettingsManager.Instance.MasterVolume x (Music ? MusicVolume : SFXVolume)`. Hitung ulang di `OnEnable` dan setiap `EventBus.OnSettingsChanged` (lepas langganan di `OnDisable`). Tanpa `SettingsManager` (scene dibuka langsung), pakai `baseVolume`. Sediakan setter publik `SetBaseVolume(float)` untuk dipanggil `Portal`.

### D. Wiring SFX

Fungsi baru `BuildSfx()` di builder: muat 11 klip dari `Assets/_Project/Nexus/Audio/`, lalu panggil `Configure(...)` pada `NexusSfx` di objek `_NexusFlow` dengan satu `Entry` per cue. Volume awal: 0,9 untuk `PortalDive`, `RewardOpen`, `Purchase`; 0,5 untuk `ShardArrive`; 0,7 untuk sisanya. Klip yang tidak ditemukan harus menghasilkan `Debug.LogError` di build (jangan diam-diam kosong).

### E. Test wiring (EditMode)

File `NexusAudioWiringTests.cs`, membuka scene lewat `EditorSceneManager.OpenScene`:
1. Scene `Nexus`: `NexusSfx` ada, dan setiap nilai `NexusCue` punya entri dengan klip tidak null (baca field lewat `SerializedObject`).
2. Scene `Nexus`: setiap `Portal` punya `AudioSource` anak dengan `spatialBlend == 1`, `maxDistance` di antara 5 dan 10, dan komponen `SettingsScaledAudio`.
3. Scene `Bootstrap`: `AudioManager` default music = `amb_nexus_drone.wav`.

## 6. Definition of Done

- [ ] Build batchmode tanpa `error CS` dan tanpa `LogError` dari `BuildSfx`.
- [ ] EditMode semua Passed (40 lama + test baru), PlayMode Passed, `runInBackground` dikembalikan ke 0.
- [ ] `NexusVisualCapture` tetap lulus (audio tidak boleh merusak alur).
- [ ] Semua klip tercatat di `Credits.md` (nama file, sumber/URL atau "prosedural, skrip di Source~", lisensi).
- [ ] Laporan menyebut durasi dan ukuran tiap klip.
- [ ] Commit per bagian A sampai E di `agy/SPK-002`, tanpa atribusi AI, tanpa push/merge.

**Cek telinga oleh Pemilik (di Unity Editor, setelah Tukang lapor):** jalan dari tengah ke portal Arena Clash, musik harus naik perlahan; geser slider Musik di Terminal, drone dan musik portal ikut berubah; beli kosmetik, Dive, kembali, panel hadiah: semua momen bersuara dan tidak ada yang terlalu keras.

---

## Laporan Tukang

**Status akhir:** REVIEW

**Yang dikerjakan:**
- `93d1688` `audio(nexus): generate procedural crystal and stone audio clips` — Membuat skrip deterministik `Assets/_Project/Nexus/Audio/Source~/generate_nexus_audio.py` (`random.seed(42)`, fade-in/out, penghapusan DC offset, puncak -3 dBFS, loop mulus), menghasilkan 13 klip WAV (11 SFX mono + `amb_nexus_drone.wav` stereo + `amb_portal_sealed.wav` mono, total 4,86 MB), mengatur `AudioImporter` di `NexusBuilder.cs` (hanya `SaveAndReimport` bila berubah), dan mencatat seluruh klip di `Credits.md`.
- `a337f7e` `feat(nexus): wire nexus ambient drone as bootstrap default music` — Memasang `amb_nexus_drone.wav` sebagai default music `AudioManager` di `WireBootstrap()` (`Bootstrap.unity`).
- `734453d` `feat(nexus): add spatial portal audio scaled by settings` — Membuat `SettingsScaledAudio.cs`, menambahkan anak `PortalAudio` 3D pada `BuildPortals()`, dan mengatur pemutaran/volume/jarak di `Portal.Refresh()` (hanya `Play()` bila klip berubah atau belum playing).
- `036a081` `feat(nexus): wire 11 NexusSfx cues in NexusBuilder` — Menambahkan `BuildSfx(NexusSfx)` di `NexusBuilder.cs` untuk mengisi 11 entri `NexusCue` beserta volume masing-masing.
- `deb33e3` `test(nexus): add EditMode audio wiring tests` — Menambahkan `NexusAudioWiringTests.cs` (3 test EditMode: `NexusSfx`, `PortalAudio` + `SettingsScaledAudio`, dan `AudioManager._defaultMenuMusic` di `Bootstrap.unity`, memakai `OpenSceneMode.Additive` dan `SerializedObject`).
- Verifikasi build dua kali berturut-turut: setelah build 1 dan build 2, `git diff --name-only` hanya berisi `Assets/_Project/Scenes/Nexus.unity` (tidak ada `.wav.meta` atau aset lain yang berubah ulang).

**Daftar klip:** (44,1 kHz 16-bit PCM, prosedural via `Assets/_Project/Nexus/Audio/Source~/generate_nexus_audio.py`, total 4,86 MB)
- `sfx_nexus_dive.wav` — 0,800 s, 68,9 KB (mono)
- `sfx_nexus_blink.wav` — 0,150 s, 13,0 KB (mono)
- `sfx_nexus_land.wav` — 0,280 s, 24,2 KB (mono)
- `sfx_nexus_reward.wav` — 1,150 s, 99,1 KB (mono)
- `sfx_nexus_shard.wav` — 0,110 s, 9,5 KB (mono)
- `sfx_nexus_purchase.wav` — 0,320 s, 27,6 KB (mono)
- `sfx_nexus_denied.wav` — 0,180 s, 15,5 KB (mono)
- `sfx_nexus_equip.wav` — 0,100 s, 8,7 KB (mono)
- `sfx_nexus_panel_open.wav` — 0,220 s, 19,0 KB (mono)
- `sfx_nexus_panel_close.wav` — 0,220 s, 19,0 KB (mono)
- `sfx_nexus_quickjump.wav` — 0,240 s, 20,7 KB (mono)
- `amb_nexus_drone.wav` — 24,000 s, 4134,4 KB (stereo, loop mulus)
- `amb_portal_sealed.wav` — 6,000 s, 516,8 KB (mono, loop mulus)

**Hasil test:** EditMode `43/43 Passed`, PlayMode `2/2 Passed` (1 `[Explicit]` skipped), Capture (`NexusVisualCapture`) `1/1 Passed`. Build batchmode tanpa `error CS` dan tanpa `LogError` dari `BuildSfx`. `runInBackground` sudah dikembalikan ke `0` tanpa BOM (`ProjectSettings` bersih).

**Kendala / pertanyaan untuk Mandor:**
- Tidak ada. Siap direview.

---

## Catatan Review Mandor

**Review 1 (2026-12-03): DITERIMA, di-merge ke `main`**

Diverifikasi Mandor di branch review:
- Build dua kali berturut-turut: hanya `Nexus.unity` yang berubah (deterministik), tanpa `error CS` dan tanpa `LogError` dari `BuildSfx`.
- EditMode 43/43 (termasuk 3 test wiring audio baru), PlayMode 2/2, `NexusVisualCapture` lulus.
- Analisis numerik 13 klip: puncak tepat -3 dBFS, jeda awal maksimal 4 ms, DC offset 0, sambungan loop drone dan dengung Sealed kontinu (lompatan di sambungan setara langkah sampel biasa).
- Zona file, catatan review rencana (generator ber-seed, reimport hanya bila berubah, scene test Additive, Play tanpa restart), dan pesan commit dipatuhi.

Sisa: cek telinga oleh Pemilik di Unity Editor (lihat bagian 6). Bila ada klip yang terasa tidak pas, dibuat SPK revisi kecil terpisah.
