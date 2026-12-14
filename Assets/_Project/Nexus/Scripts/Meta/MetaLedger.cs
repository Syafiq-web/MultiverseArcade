using System;
using MultiverseArcade.Core;

namespace MultiverseArcade.Nexus.Meta
{
    /// <summary>Hasil penerapan satu GameResult ke SaveData. Dibaca oleh Return Sequence.</summary>
    public readonly struct RewardReceipt
    {
        public readonly string gameId;
        public readonly RewardBreakdown breakdown;
        public readonly int shardsBefore;
        public readonly int shardsAfter;
        public readonly int sigilBefore;
        public readonly int sigilAfter;
        public readonly int restorationBefore;
        public readonly int restorationAfter;

        public RewardReceipt(string gameId, RewardBreakdown breakdown, int shardsBefore, int shardsAfter,
            int sigilBefore, int sigilAfter, int restorationBefore, int restorationAfter)
        {
            this.gameId = gameId;
            this.breakdown = breakdown;
            this.shardsBefore = shardsBefore;
            this.shardsAfter = shardsAfter;
            this.sigilBefore = sigilBefore;
            this.sigilAfter = sigilAfter;
            this.restorationBefore = restorationBefore;
            this.restorationAfter = restorationAfter;
        }

        public bool SigilUpgraded => sigilAfter > sigilBefore;
        public bool RestorationLeveledUp => restorationAfter > restorationBefore;
    }

    /// <summary>
    /// Menerapkan hadiah ke SaveData: Shards, Sigil, klaim Resonansi.
    /// Murni (tanpa I/O, tanpa jam sistem) agar seluruh aturan ekonomi bisa diuji EditMode.
    /// </summary>
    public static class MetaLedger
    {
        /// <param name="resonatingGameId">Hasil ResonanceService.Pick untuk hari ini.</param>
        /// <param name="today">Tanggal lokal saat ini; disuntikkan agar bisa diuji.</param>
        public static RewardReceipt Apply(SaveData data, in GameResult result, int[] sigilThresholds,
            string resonatingGameId, DateTime today)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));

            string todayKey = ResonanceService.DateKey(today);
            bool eligible = !string.IsNullOrEmpty(resonatingGameId)
                            && string.Equals(resonatingGameId, result.gameId, StringComparison.OrdinalIgnoreCase)
                            && data.lastResonanceClaimDate != todayKey;

            RewardBreakdown breakdown = RewardService.Calculate(result, sigilThresholds, eligible);

            int shardsBefore = data.shards;
            int sigilBefore = data.GetSigilTier(result.gameId);
            int restorationBefore = RestorationRules.LevelFor(data.TotalSigils());

            data.shards += breakdown.total;
            if (breakdown.resonanceApplied) data.lastResonanceClaimDate = todayKey;
            data.RaiseSigilTier(result.gameId, breakdown.sigilTier);

            return new RewardReceipt(result.gameId, breakdown, shardsBefore, data.shards,
                sigilBefore, data.GetSigilTier(result.gameId),
                restorationBefore, RestorationRules.LevelFor(data.TotalSigils()));
        }
    }
}
