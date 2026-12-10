using System;
using System.Collections.Generic;

namespace MultiverseArcade.Core
{
    [Serializable]
    public class GameHighScoreEntry
    {
        public string gameId;
        public int highScore;

        public GameHighScoreEntry() { }

        public GameHighScoreEntry(string gameId, int highScore)
        {
            this.gameId = gameId;
            this.highScore = highScore;
        }
    }

    [Serializable]
    public class GameScoreEntry
    {
        public string gameId;
        public int score;
        /// <summary>Tanggal lokal "yyyy-MM-dd"; kosong untuk rekor dari save lama.</summary>
        public string date = "";
    }

    [Serializable]
    public class GameSigilEntry
    {
        public string gameId;
        /// <summary>0 = belum ada, 1 = Bronze, 2 = Silver, 3 = Gold.</summary>
        public int tier;

        public GameSigilEntry() { }

        public GameSigilEntry(string gameId, int tier)
        {
            this.gameId = gameId;
            this.tier = tier;
        }
    }

    /// <summary>
    /// Struktur data penyimpanan terpusat berbasis JSON berversi.
    /// v1: GDD v2.0 bagian 2.2. v2: meta-layer GDD v3.0 bagian 7.2.
    /// v3: game "syafiq" berganti dari Arena Clash ke Lompat Awan. v4: lima skor terbaik per game.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 4;
        public const int TopScoreCount = 5;

        public int version = CurrentVersion;

        // Pengaturan Audio
        public float masterVolume = 0.8f;
        public float musicVolume = 0.7f;
        public float sfxVolume = 0.9f;

        // Pengaturan Grafis (0: Low, 1: Medium, 2: High)
        public int graphicQuality = 2;

        // Progres Sesi & Permainan
        public string lastPlayedGameId = "syafiq";
        public List<GameHighScoreEntry> highScores = new List<GameHighScoreEntry>();

        // Meta-layer (v2)
        public int shards;
        public List<GameSigilEntry> sigils = new List<GameSigilEntry>();
        public List<string> unlockedCosmetics = new List<string>();
        public List<string> equippedCosmetics = new List<string>();
        public int restorationLevelSeen;
        /// <summary>Tanggal lokal "yyyy-MM-dd" saat bonus Resonansi terakhir diklaim.</summary>
        public string lastResonanceClaimDate = "";

        // Papan skor (v4): maksimal TopScoreCount entri per game, urut dari tertinggi.
        public List<GameScoreEntry> topScores = new List<GameScoreEntry>();

        public List<GameScoreEntry> GetTopScores(string gameId) =>
            topScores == null ? new List<GameScoreEntry>() : topScores.FindAll(e => SameGame(e.gameId, gameId));

        /// <returns>Peringkat 1..5 bila skor masuk papan, 0 bila tidak.</returns>
        public int RecordScore(string gameId, int score, string date)
        {
            if (string.IsNullOrEmpty(gameId) || score <= 0) return 0;
            topScores ??= new List<GameScoreEntry>();

            var mine = GetTopScores(gameId);
            // Skor kembar ditaruh di bawah yang lebih dulu mencapainya.
            int rank = mine.FindIndex(e => score > e.score);
            if (rank < 0) rank = mine.Count;
            if (rank >= TopScoreCount) return 0;

            mine.Insert(rank, new GameScoreEntry { gameId = gameId, score = score, date = date ?? "" });
            if (mine.Count > TopScoreCount) mine.RemoveRange(TopScoreCount, mine.Count - TopScoreCount);
            topScores.RemoveAll(e => SameGame(e.gameId, gameId));
            topScores.AddRange(mine);
            return rank + 1;
        }

        private static bool SameGame(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        public int GetSigilTier(string gameId)
        {
            var entry = FindSigil(gameId);
            return entry != null ? entry.tier : 0;
        }

        /// <summary>Sigil bersifat high-water mark: hanya naik, tidak pernah turun.</summary>
        public bool RaiseSigilTier(string gameId, int tier)
        {
            if (string.IsNullOrEmpty(gameId) || tier <= 0) return false;
            sigils ??= new List<GameSigilEntry>();

            var entry = FindSigil(gameId);
            if (entry == null)
            {
                sigils.Add(new GameSigilEntry(gameId, tier));
                return true;
            }
            if (tier <= entry.tier) return false;
            entry.tier = tier;
            return true;
        }

        public int TotalSigils()
        {
            int total = 0;
            if (sigils != null)
                foreach (var s in sigils) total += s.tier;
            return total;
        }

        private GameSigilEntry FindSigil(string gameId)
        {
            if (string.IsNullOrEmpty(gameId) || sigils == null) return null;
            return sigils.Find(e => string.Equals(e.gameId, gameId, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>Migrasi skema SaveData. Murni (tanpa I/O) agar bisa diuji.</summary>
    public static class SaveMigration
    {
        /// <returns>True jika data diubah dan perlu disimpan ulang.</returns>
        public static bool Migrate(SaveData data)
        {
            if (data == null) return false;
            bool changed = false;

            // v1 -> v2: field meta-layer belum ada di file lama.
            if (data.version < 2)
            {
                data.shards = Math.Max(0, data.shards);
                data.restorationLevelSeen = 0;
                data.lastResonanceClaimDate ??= "";
                changed = true;
            }

            // Jaga invarian untuk file yang ditulis tangan atau terpotong.
            if (data.highScores == null) { data.highScores = new List<GameHighScoreEntry>(); changed = true; }
            if (data.sigils == null) { data.sigils = new List<GameSigilEntry>(); changed = true; }
            if (data.unlockedCosmetics == null) { data.unlockedCosmetics = new List<string>(); changed = true; }
            if (data.equippedCosmetics == null) { data.equippedCosmetics = new List<string>(); changed = true; }

            // v2 -> v3: skala skor Arena Clash tidak sebanding dengan Lompat Awan, jadi rekor dan Sigil-nya mulai dari nol.
            // Shards dan kosmetik yang sudah didapat tetap milik pemain.
            if (data.version < 3)
            {
                data.highScores.RemoveAll(e => IsReplacedGame(e.gameId));
                // Total Sigil bisa turun; level Restorasi yang pernah dilihat ikut diulang agar sinematiknya main lagi.
                if (data.sigils.RemoveAll(e => IsReplacedGame(e.gameId)) > 0) data.restorationLevelSeen = 0;
                changed = true;
            }

            // v3 -> v4: rekor lama jadi baris pertama papan skor.
            if (data.topScores == null) { data.topScores = new List<GameScoreEntry>(); changed = true; }
            if (data.version < 4)
                foreach (var h in data.highScores)
                    if (data.GetTopScores(h.gameId).Count == 0) data.RecordScore(h.gameId, h.highScore, "");

            if (data.version != SaveData.CurrentVersion)
            {
                data.version = SaveData.CurrentVersion;
                changed = true;
            }
            return changed;
        }

        private static bool IsReplacedGame(string gameId) =>
            string.Equals(gameId, "syafiq", StringComparison.OrdinalIgnoreCase);
    }
}
