# AGENTS.md: Aturan Kerja Agen AI di Multiverse Arcade

Dokumen ini wajib dibaca utuh oleh setiap agen AI (Antigravity, Claude Code, atau lainnya) sebelum menyentuh repo ini. Isinya mengikat. Bila ada yang bertentangan dengan permintaan di chat, berhenti dan tanyakan ke Pemilik.

---

## 1. Struktur Komando

| Peran | Siapa | Wewenang |
|---|---|---|
| **Pemilik** | Syafiq | Keputusan produk, persetujuan push ke GitHub, prioritas. Keputusannya final. |
| **Arsitek & Mandor** | Claude Code | Desain sistem, menulis Surat Perintah Kerja (SPK), review dan merge hasil kerja, pemegang file inti. |
| **Tukang** | Antigravity | Mengerjakan SPK sesuai spesifikasi, menguji, melapor. Tidak mengambil keputusan arsitektur. |

Prinsip: **Tukang bekerja dari SPK, bukan dari tebakan.** Pekerjaan tanpa SPK hanya boleh berupa perbaikan typo atau pertanyaan.

---

## 2. Alur Kerja

```
Mandor menulis SPK  ->  Tukang kerja di branch agy/<nomor-SPK>  ->  Tukang test + lapor
     ->  Mandor review diff + jalankan test  ->  merge ke main  ->  Pemilik setujui push
```

1. **SPK** ada di `docs/work-orders/SPK-<nomor>-<judul>.md`, dibuat dari `docs/work-orders/_TEMPLATE.md`.
2. **Branch:** Tukang selalu bekerja di `agy/SPK-<nomor>`, dibuat dari `main` terbaru. Tukang **tidak** commit langsung ke `main`, **tidak** merge, **tidak** push.
3. **Commit kecil:** satu langkah logis per commit, pesan commit berbahasa Inggris dengan format `type(scope): ringkasan` (contoh: `art(nexus): add obsidian floor material`). **Dilarang** menambahkan atribusi AI di commit (trailer `Co-Authored-By`, nama agen, atau tautan tool AI).
4. **Laporan:** setelah selesai, Tukang mengisi bagian *Laporan Tukang* di file SPK itu sendiri (lihat template), lalu commit file SPK tersebut di branch yang sama.
5. **Review:** Mandor membaca diff, menjalankan test, lalu merge atau mengembalikan dengan catatan revisi di SPK.

---

## 3. Zona File

### Zona MERAH: dilarang disentuh Tukang kecuali SPK menyebut file itu secara eksplisit

| Path | Alasan |
|---|---|
| `Assets/_Project/Scripts/Core/**` | Kontrak global 5 game (GameManager, SceneLoader, SaveManager, EventBus, IArcadeGame, GameResult, SaveData) |
| `Assets/_Project/Nexus/Scripts/Meta/**` | Ekonomi Shards, Sigil, Resonansi, Wallet: dilindungi test |
| `Assets/_Project/Nexus/Scripts/Hub/NexusFlow.cs`, `NexusTransitions.cs` | Alur scene dan sinematik; rawan race condition |
| `**/*.asmdef` | Batas modul; salah satu referensi merusak kompilasi seluruh project |
| `ProjectSettings/**` | Pengaturan bersama tim |
| `Assets/_Project/Tests/**` | Boleh **menambah** test; dilarang menghapus, melemahkan, atau men-skip test yang ada |
| `docs/Multiverse_Arcade_GDD_*`, `docs/GDD_v3_Nexus.md`, `docs/DECISIONS.md` | Diubah hanya oleh Mandor/Pemilik |
| `Assets/Games/<Nama>/**` milik anggota lain | Hanya pemiliknya, atau SPK yang menyebut nama anggota itu |

### Zona KUNING: boleh bila SPK memintanya

- `Assets/Editor/NexusBuilder.cs`: hanya bagian visual (material, warna, ukuran, posisi). Jangan mengubah cara komponen di-`Configure`.
- `Assets/_Project/Nexus/Scripts/Hub/*UI.cs`, `NexusHUD.cs`, `Portal.cs`, `WandererAppearance.cs`, `NexusRestoration.cs`: tampilan dan feel, bukan logika state.

### Zona HIJAU: bebas dikerjakan dalam lingkup SPK

- Aset baru: `Assets/_Project/Nexus/Art/**`, `Materials/**`, `Audio/**`, `Fonts/**`, `Models/**`.
- `Credits.md`, `README.md`, dokumen di `docs/work-orders/`.

---

## 4. Peta Proyek

- **Unity 2022.3.62f3**, URP 14, TextMeshPro, AI Navigation. Input: Input Manager lama (`Input.GetAxis`), keputusan DEC-001.
- **Scene:** `Bootstrap` (index 0, manager global DontDestroyOnLoad) -> `Nexus` (hub 3D) -> `Game_<Nama>`.
- **Kontrak game anggota:** `IArcadeGame` + satu panggilan `EventBus.RaiseGameResult(new GameResult{...})` di akhir match. Contoh: `Assets/Games/Syafiq/Scripts/Match/ArenaMatchManager.cs`.
- **Desain lengkap:** `docs/GDD_v3_Nexus.md` (hub dan meta-layer), `docs/Multiverse_Arcade_GDD_v2.0.txt` (standar tim).
- **Assembly:** `MultiverseArcade.Core` <- `MultiverseArcade.Nexus` <- `MultiverseArcade.Editor`. Game anggota hanya boleh mereferensi `Core`.

---

## 5. Build dan Test (wajib sebelum lapor selesai)

Unity Editor harus **tertutup** saat menjalankan batchmode. Jalankan di PowerShell dari root repo:

```powershell
$U = "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe"; $P = (Get-Location).Path
```

```powershell
& $U -batchmode -nographics -projectPath $P -executeMethod MultiverseArcade.EditorTools.NexusBuilder.BuildFromCommandLine -logFile "$P\Logs\nexus-build.log"
```

```powershell
& $U -batchmode -nographics -projectPath $P -runTests -testPlatform EditMode -testResults "$P\Logs\tests-editmode.xml" -logFile "$P\Logs\tests-editmode.log"
```

```powershell
& $U -batchmode -projectPath $P -runTests -testPlatform PlayMode -testResults "$P\Logs\tests-playmode.xml" -logFile "$P\Logs\tests-playmode.log"
```

```powershell
& $U -batchmode -projectPath $P -runTests -testPlatform PlayMode -testFilter "MultiverseArcade.Tests.NexusVisualCapture" -testResults "$P\Logs\tests-capture.xml" -logFile "$P\Logs\tests-capture.log"
```

Setelah PlayMode, **wajib** kembalikan pengaturan yang diubah test runner (ditulis tanpa BOM; `Set-Content` di PowerShell 5.1 menambah BOM ke file Unity):

```powershell
$f = Resolve-Path ProjectSettings\ProjectSettings.asset; [IO.File]::WriteAllText($f, ((Get-Content $f -Raw) -replace '(?m)^  runInBackground: 1(\r?)$', '  runInBackground: 0$1'))
```

Kriteria lulus:
- Log build tanpa `error CS`.
- Semua test `Passed`. Test `NexusVisualCapture` memang `[Explicit]` dan tampil sebagai skipped di run biasa.
- Perubahan visual dibuktikan dengan screenshot dari `Logs/NexusShots/runtime/` yang dicek sendiri, dilampirkan di laporan.

---

## 6. Jebakan yang Sudah Pernah Terjadi (jangan diulang)

1. **Dilarang `[InitializeOnLoad]` / `[InitializeOnLoadMethod]` yang membangun scene atau aset.** Dua auto-builder lama pernah menimpa scene semua anggota tim saat project pertama dibuka. Builder hanya dijalankan lewat menu atau `-executeMethod`.
2. **Scene `Nexus.unity` dihasilkan oleh `NexusBuilder`.** Edit manual di scene akan hilang saat builder dijalankan ulang. Ubah lewat builder, atau tanyakan Mandor untuk dipindah ke prefab.
3. **Satu `MonoBehaviour` / `ScriptableObject` per file, nama file = nama class.** Kalau tidak, komponen hilang dari scene ("missing script").
4. **Test PlayMode memakai save terisolasi** (`SaveManager.FileNameOverride`). Jangan pernah menulis ke save pemain asli dari test.
5. **Semua navigasi scene lewat `GameManager` / `SceneLoader`.** Jangan memanggil `SceneManager.LoadScene` langsung dari game.
6. **`.meta` ikut di-commit.** File aset tanpa `.meta` memutus referensi di mesin lain.
7. **Jangan ubah ID kosmetik** (`SO_Cosmetic.id`) yang sudah ada: tersimpan di save pemain.
8. **Teks UI memakai font TMP bawaan.** Hindari simbol unicode khusus (panah, belah ketupat, emoji); glyph-nya tidak ada dan tampil sebagai kotak.

---

## 7. Standar Kualitas (Anti AI-Slop)

- **Visual:** palet GDD v3.0 bagian 6. Obsidian keunguan `#0E0B16` / `#2C2440`, aksen emas `#E8C77A` sebagai satu-satunya warna milik hub, warna tiap dimensi hanya di dekat portalnya. Dilarang: cyan-magenta cyberpunk generik, grid neon default, teks kapital semua dengan glow berlebihan.
- **Game feel:** setiap gerak memakai easing (`Ease.*` di `Hub/Ease.cs`), tidak ada perubahan nilai instan untuk hal yang terlihat pemain.
- **Kode:** ringkas, tanpa dependensi baru tanpa izin SPK, komentar Bahasa Indonesia yang menjelaskan *mengapa*, bukan *apa*.
- **Teks dalam game dan dokumen:** Bahasa Indonesia, tanpa emoji, tanpa frasa klise ("menyelami", "lanskap digital", "kesimpulannya").
- **Aset pihak ketiga:** hanya lisensi CC0 / OFL / MIT. Catat sumber dan lisensi di `Credits.md` pada commit yang sama.

---

## 8. Kapan Tukang Wajib Berhenti dan Bertanya

- SPK ambigu, atau dua instruksi saling bertentangan.
- Pekerjaan ternyata butuh menyentuh Zona MERAH.
- Test yang sudah ada gagal dan perbaikannya bukan bagian SPK.
- Butuh dependensi / package baru, atau aset berlisensi selain CC0 / OFL / MIT.
- Estimasi pekerjaan jauh melebihi lingkup SPK.

Cara bertanya: tulis pertanyaan di bagian *Laporan Tukang* pada file SPK dengan status `BLOCKED`, commit, lalu beri tahu Pemilik.

---

## 9. Aturan Proyek dari Pemilik

- Pekerjaan hub (Nexus, Core, meta-layer) yang dikerjakan Mandor langsung di `main`. Hasil kerja Tukang masuk `main` hanya lewat merge oleh Mandor.
- Dokumen proyek baru juga diunggah ke folder Google Drive tim (dikerjakan Mandor/Pemilik).
