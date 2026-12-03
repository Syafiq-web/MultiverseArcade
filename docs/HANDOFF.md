# HANDOFF: Status Proyek Multiverse Arcade

**Diperbarui:** 2026-12-03 · **Penulis:** Mandor (sesi Claude Code) · **Untuk:** sesi Mandor berikutnya, Antigravity, atau Pemilik

Dokumen ini adalah titik masuk untuk melanjutkan pekerjaan dari sesi lain tanpa konteks percakapan. Baca berurutan: dokumen ini, lalu `AGENTS.md`, lalu `docs/GDD_v3_Nexus.md`.

---

## 1. Ringkasan dalam Satu Paragraf

Multiverse Arcade adalah hub Unity 2022.3 (URP) untuk lima game tim. Hub lama berupa menu datar sudah diganti **The Nexus**: platform 3D yang bisa dijelajahi, dengan 5 portal (satu per game), meta-layer Shards, Sigil, Resonansi Harian, Prize Counter, Terminal, dan Restorasi Nexus level 0 sampai 4. Milestone M1 sampai M4 selesai, teruji, dan sudah di `main`. M5 (art pass) sedang dikerjakan Antigravity lewat SPK-001 dan **belum** di-merge.

## 2. Status Milestone (GDD v3.0 bagian 9)

| M | Isi | Status |
|---|---|---|
| M1 | GameResult, SaveData v2 + migrasi, RewardService, ResonanceService, MetaLedger | Selesai, di `main` |
| M2 | Scene Nexus greybox, Wanderer, kamera, 5 portal, Quick Jump, navigasi | Selesai, di `main` |
| M3 | Portal Dive, terowongan dimensi, Return Sequence, panel hadiah, stress test 20x | Selesai, di `main` |
| M4 | Prize Counter, 8 kosmetik + Nexus Warden, Restorasi level 0-4, Terminal | Selesai, di `main` |
| M5 | Art pass visual (SPK-001), audio (belum ada SPK), preview video portal | **Berjalan** |

Arena Clash (game Syafiq) sudah melapor `GameResult` ke hub. Game Jaya, Prima, Brili, Risa: belum dimulai, portalnya tampil Sealed.

## 3. Pekerjaan yang Sedang Berjalan

### SPK-001 Art Pass Nexus (branch `agy/SPK-001`, status REVISI)

- File: `docs/work-orders/SPK-001-art-pass-nexus.md`. Bagian "Catatan Review Mandor" berisi revisi yang harus dikerjakan.
- Sudah diterima Mandor: lantai ubin + normal map, batu pilar, starfield + nebula, portal swirl + partikel, font Cinzel.
- Revisi terbuka:
  1. Wanderer diganti **model chibi** dari `D:\Downloads\presidential-chibis.zip` (keputusan Pemilik). Mesh 1 = Wanderer, mesh 2 = NPC Prize Counter, mesh 3 = NPC Terminal. Import via package `com.unity.cloud.gltfast` (izin khusus SPK ini). Aset Kenney untuk Wanderer dihapus.
  2. Aurora Restorasi diberi tekstur tirai bergradasi (sudah ada commit `9710e24` dari Antigravity, belum direview).
  3. Output builder wajib ikut di-commit.
- **Langkah Mandor berikutnya:** saat Antigravity lapor REVIEW, jalankan review (lihat bagian 5), lalu merge `agy/SPK-001` ke `main` dengan `--no-ff`, atau tulis Review 2.

### Catatan untuk Pemilik

- Model chibi menggambarkan tokoh nyata. Risiko kemiripan tokoh politik dan lisensi akun Tripo sudah disampaikan; keputusan memakai model ini diambil Pemilik pada 2026-12-03.

## 4. Backlog Berprioritas

1. **[Mandor] Builder tidak deterministik untuk VolumeProfile.** `NexusBuilder.Profile()` menghapus dan membuat ulang komponen profile setiap build, sehingga `NexusBase.asset` dan `NexusDive.asset` selalu berubah. Perbaikan: ambil komponen yang sudah ada (`TryGet`) lalu `Override` nilainya, hanya `Add` bila belum ada.
2. **[Mandor] Pembersihan menu lama (GDD v3.0 bagian 10.2).** Scene `MainMenu`, `GameSelection`, `Loading`, script `MainMenuUI`, `GameSelectionUI`, `GameCardView`, dan bagian menu di `MultiverseHubBuilder` sudah tidak dipakai alur. Hapus dalam satu commit terpisah, lalu jalankan semua test.
3. **[Mandor menulis SPK, Antigravity mengerjakan] SPK-002 Audio Nexus:** drone ambience, music stem spasial per portal (GDD 2.3), SFX UI bertema kristal, SFX Dive dan Return.
4. **[Pemilik memutuskan] Konsolidasi game Syafiq.** Ada dua sistem paralel di `Assets/Games/Syafiq/`: Arena Clash (`Scripts/`, sesuai GDD v2.0, terhubung ke hub) dan BrawlBase (`BrawlBase/`, tidak terhubung ke hub, memakai nama karakter Brawl Stars). Rekomendasi Mandor: Arena Clash sebagai fondasi, porting fitur terbaik BrawlBase, ganti nama karakter ke hero GDD.
5. **[Antigravity] Template game anggota:** scene contoh + `GameEntry` yang mengimplementasikan `IArcadeGame` + contoh `RaiseGameResult`, supaya Jaya, Prima, Brili, Risa bisa mulai.
6. **Preview video portal** (`GameInfo.previewClip`), satu VideoPlayer aktif untuk portal terdekat (GDD 7.3).

## 5. Cara Melanjutkan sebagai Mandor

**Review hasil Antigravity** (jangan pindah branch di folder kerja selama Antigravity aktif):

```powershell
git fetch; git log --oneline main..agy/SPK-001
```

```powershell
git diff --stat main...agy/SPK-001
```

Lalu, saat Antigravity tidak sedang bekerja: buat branch `review/SPK-xxx` dari `main`, merge `agy/SPK-xxx` dengan `--no-ff`, jalankan builder + EditMode + PlayMode + `NexusVisualCapture` (perintah di `AGENTS.md` bagian 5), periksa sendiri semua frame di `Logs/NexusShots/runtime/`, kembalikan `runInBackground` ke 0. Diterima: merge ke `main`. Ditolak: tulis "Review N" di file SPK dan commit di branch Tukang.

**Test saat ini:** EditMode 40, PlayMode 2 (smoke test + stress 20x), 1 test `[Explicit]` (alat capture visual).

## 6. Aturan Pemilik yang Wajib Dipatuhi Sesi Mana Pun

- Pekerjaan hub, Core, dan meta-layer oleh Mandor langsung di `main`. Hasil Antigravity masuk `main` hanya lewat merge oleh Mandor.
- **Commit tanpa atribusi AI apa pun** (tanpa `Co-Authored-By`, tanpa nama agen). Riwayat `main` sudah dibersihkan dan di-force-push pada 2026-12-03.
- Push ke GitHub hanya dengan persetujuan Pemilik.
- Dokumen proyek baru juga diunggah ke folder Google Drive tim (ID folder `1jnmgL6qe3W9fVyhzC1q_FBHiA7hgzeXE`).
- Bahasa: Indonesia untuk komunikasi, dokumen, dan komentar kode; Inggris untuk pesan commit. Tanpa emoji, tanpa frasa klise.

## 7. Fakta Teknis yang Mudah Terlupa

- Unity Editor harus tertutup saat menjalankan batchmode.
- Test PlayMode memakai save terisolasi (`SaveManager.FileNameOverride`). Save pemain asli ada di `%USERPROFILE%\AppData\LocalLow\syafiq moh PM\Multiverse Arcade\`.
- `ProjectSettings.asset` field `runInBackground` diubah test runner setiap PlayMode; kembalikan ke 0 sebelum commit.
- Tag lokal `backup/main-before-clean` dan `backup/origin-main-before-clean` menyimpan riwayat sebelum pembersihan atribusi. Tidak di-push.
- Dokumen di Drive: GDD v3.0, AGENTS.md, SPK-001 (judul diawali "Multiverse Arcade").
