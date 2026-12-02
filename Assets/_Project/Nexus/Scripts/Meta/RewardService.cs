using System;
using MultiverseArcade.Core;

namespace MultiverseArcade.Nexus.Meta
{
    /// <summary>Rincian hadiah satu match. Dipakai panel hadiah di Return Sequence.</summary>
    public readonly struct RewardBreakdown
    {
        public readonly int participation;
        public readonly int performance;
        public readonly int winBonus;
        public readonly int multiplier;
        public readonly int total;
        public readonly int sigilTier;
        public readonly bool resonanceApplied;
        public readonly bool earlyQuit;

        public RewardBreakdown(int participation, int performance, int winBonus, int multiplier,
            int total, int sigilTier, bool resonanceApplied, bool earlyQuit)
        {
            this.participation = participation;
            this.performance = performance;
            this.winBonus = winBonus;
            this.multiplier = multiplier;
            this.total = total;
            this.sigilTier = sigilTier;
            this.resonanceApplied = resonanceApplied;
            this.earlyQuit = earlyQuit;
        }
    }

    /// <summary>
    /// Rumus Shards dan Sigil (GDD v3.0 bagian 4.1-4.2). Murni, tanpa state, tanpa Unity API.
    /// </summary>
    public static class RewardService
    {
        public const int Participation = 10;
        public const int WinBonus = 15;
        public const int ResonanceMultiplier = 2;
        public const int CapPerMatch = 100;
        public const float EarlyQuitSeconds = 30f;

        /// <summary>Shards performa per tier: tanpa Sigil, Bronze, Silver, Gold.</summary>
        private static readonly int[] PerformanceByTier = { 0, 10, 20, 35 };

        /// <summary>Jumlah ambang yang terlampaui (0-3). Ambang 0 atau negatif dianggap belum diatur.</summary>
        public static int SigilTierFor(int score, int[] thresholds)
        {
            if (thresholds == null) return 0;
            int tier = 0;
            int count = Math.Min(thresholds.Length, 3);
            for (int i = 0; i < count; i++)
            {
                if (thresholds[i] <= 0 || score < thresholds[i]) break;
                tier = i + 1;
            }
            return tier;
        }

        /// <param name="resonanceEligible">Game sedang Resonating dan bonus hari ini belum diklaim.</param>
        public static RewardBreakdown Calculate(in GameResult result, int[] thresholds, bool resonanceEligible)
        {
            if (!result.completed && result.durationSec < EarlyQuitSeconds)
                return new RewardBreakdown(0, 0, 0, 1, 0, 0, false, true);

            int tier = SigilTierFor(result.score, thresholds);
            int performance = PerformanceByTier[tier];
            int win = result.hasWinState && result.won && result.completed ? WinBonus : 0;
            int multiplier = resonanceEligible ? ResonanceMultiplier : 1;
            int total = Math.Min((Participation + performance + win) * multiplier, CapPerMatch);

            return new RewardBreakdown(Participation, performance, win, multiplier, total, tier, resonanceEligible, false);
        }
    }

    /// <summary>Level Restorasi Nexus dari total Sigil (GDD v3.0 bagian 4.4).</summary>
    public static class RestorationRules
    {
        public const int MaxLevel = 4;
        // Sigil minimum untuk level 1..4.
        private static readonly int[] MinSigils = { 3, 6, 10, 15 };

        public static int LevelFor(int totalSigils)
        {
            int level = 0;
            for (int i = 0; i < MinSigils.Length; i++)
                if (totalSigils >= MinSigils[i]) level = i + 1;
            return level;
        }
    }
}
