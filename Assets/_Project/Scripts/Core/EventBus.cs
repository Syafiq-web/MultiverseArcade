using System;

namespace MultiverseArcade.Core
{
    /// <summary>
    /// Event Bus global untuk komunikasi longgar (decoupled) antar-sistem tanpa referensi langsung.
    /// Sesuai GDD v2.0 bagian 2.4 dan v3.0 bagian 7.2.
    /// </summary>
    public static class EventBus
    {
        public static event Action<string> OnGameStarted;
        public static event Action OnGamePaused;
        public static event Action OnGameResumed;
        public static event Action<string, int> OnGameEnded;
        public static event Action<GameResult> OnGameResult;
        public static event Action<string> OnSceneLoadRequested;
        public static event Action OnSettingsChanged;
        public static event Action OnSaveLoaded;

        public static void RaiseGameStarted(string gameId) => OnGameStarted?.Invoke(gameId);
        public static void RaiseGamePaused() => OnGamePaused?.Invoke();
        public static void RaiseGameResumed() => OnGameResumed?.Invoke();

        /// <summary>
        /// Laporkan hasil match. Panggil tepat satu kali per match.
        /// Listener lama OnGameEnded tetap menerima (gameId, score).
        /// </summary>
        public static void RaiseGameResult(GameResult result)
        {
            OnGameResult?.Invoke(result);
            OnGameEnded?.Invoke(result.gameId, result.score);
        }

        /// <summary>
        /// API v2.0, dipertahankan untuk kompatibilitas. Diteruskan sebagai GameResult
        /// tanpa konsep menang. Game baru sebaiknya memakai RaiseGameResult.
        /// </summary>
        public static void RaiseGameEnded(string gameId, int score) =>
            RaiseGameResult(new GameResult { gameId = gameId, score = score, completed = true });

        public static void RaiseSceneLoadRequested(string sceneName) => OnSceneLoadRequested?.Invoke(sceneName);
        public static void RaiseSettingsChanged() => OnSettingsChanged?.Invoke();
        public static void RaiseSaveLoaded() => OnSaveLoaded?.Invoke();
    }
}
