namespace MultiverseArcade.Core
{
    /// <summary>
    /// State global aplikasi Multiverse Arcade sesuai GDD Bagian 2.3.
    /// Boot -> Title -> Nexus -> Loading -> InGame <-> Paused -> Loading -> Nexus ... -> Quit (GDD v3.0 bagian 3.1).
    /// </summary>
    public enum AppState
    {
        Boot,
        Loading,
        InGame,
        Paused,
        Quit,
        Title,
        Nexus
    }
}
