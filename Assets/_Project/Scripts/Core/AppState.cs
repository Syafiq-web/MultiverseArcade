namespace MultiverseArcade.Core
{
    /// <summary>
    /// State global aplikasi Multiverse Arcade sesuai GDD Bagian 2.3.
    /// Boot -> MainMenu -> GameSelection -> Loading -> InGame <-> Paused -> Quit.
    /// </summary>
    public enum AppState
    {
        Boot,
        MainMenu,
        GameSelection,
        Loading,
        InGame,
        Paused,
        Quit,
        // v3.0 (GDD Nexus). Ditambah di akhir agar nilai enum lama yang tersimpan tidak bergeser.
        Title,
        Nexus
    }
}
