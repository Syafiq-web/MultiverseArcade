using System;
using System.Collections.Generic;
using System.Globalization;

namespace MultiverseArcade.Nexus.Meta
{
    /// <summary>
    /// Memilih portal Resonansi Harian secara deterministik dari tanggal lokal (GDD v3.0 bagian 4.3).
    /// Tanpa server: semua pemain di tanggal yang sama mendapat game yang sama.
    /// </summary>
    public static class ResonanceService
    {
        public static string DateKey(DateTime date) =>
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <param name="enabledGameIds">ID game yang Open, dalam urutan registry.</param>
        /// <returns>gameId yang Resonating, atau null jika tidak ada game aktif.</returns>
        public static string Pick(DateTime date, IReadOnlyList<string> enabledGameIds)
        {
            if (enabledGameIds == null || enabledGameIds.Count == 0) return null;

            uint seed = (uint)(date.Year * 10000 + date.Month * 100 + date.Day);
            return enabledGameIds[(int)(Mix(seed) % (uint)enabledGameIds.Count)];
        }

        // Integer hash (lowbias32). Stabil lintas platform, tidak seperti string.GetHashCode.
        private static uint Mix(uint x)
        {
            x ^= x >> 16;
            x *= 0x7feb352d;
            x ^= x >> 15;
            x *= 0x846ca68b;
            x ^= x >> 16;
            return x;
        }
    }
}
