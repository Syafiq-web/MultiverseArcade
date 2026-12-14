using MultiverseArcade.Core;
using UnityEngine;

namespace MultiverseArcade.Risa
{
    /// <summary>
    /// Titik masuk Nyebrang ke GameManager global.
    /// Navigasi scene tetap dipegang GameManager/SceneLoader, bukan game.
    /// </summary>
    public class RisaGameEntry : MonoBehaviour, IArcadeGame
    {
        [SerializeField] private NyebrangGameManager _game;

        public string GameId => "risa";
        // Game over tetap boleh dijeda supaya menu global (Restart / Main Menu) bisa dibuka.
        public bool CanPause => _game != null && _game.State != NyebrangGameManager.GameState.Ready;

        private void Awake()
        {
            if (_game == null) _game = GetComponent<NyebrangGameManager>();
        }

        private void Start()
        {
            if (_game == null) _game = FindObjectOfType<NyebrangGameManager>();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterArcadeGame(this);
            }
            else
            {
                // Scene dibuka langsung dari editor: tetap bisa dimainkan tanpa Bootstrap.
                OnGameEnter();
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.UnregisterArcadeGame(this);
        }

        public void OnGameEnter() => _game?.StartGame();
        public void OnGamePause() => _game?.SetPaused(true);
        public void OnGameResume() => _game?.SetPaused(false);
        public void OnGameRestart() => _game?.RestartGame();
        public void OnGameExit() => _game?.HandleExit();
    }
}
