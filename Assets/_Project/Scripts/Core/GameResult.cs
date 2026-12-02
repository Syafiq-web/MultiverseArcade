namespace MultiverseArcade.Core
{
    /// <summary>
    /// Fakta hasil satu match yang dilaporkan game ke hub (GDD v3.0 bagian 7.2).
    /// Game hanya melaporkan fakta; hadiah (Shards, Sigil) dihitung oleh hub.
    /// </summary>
    public struct GameResult
    {
        public string gameId;
        /// <summary>Skor akhir; dibandingkan dengan GameInfo.sigilThresholds.</summary>
        public int score;
        /// <summary>False untuk game skor-murni tanpa konsep menang/kalah.</summary>
        public bool hasWinState;
        public bool won;
        /// <summary>Match selesai normal (bukan keluar di tengah jalan).</summary>
        public bool completed;
        public float durationSec;
    }
}
