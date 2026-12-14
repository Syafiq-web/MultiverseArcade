using UnityEngine;
using MultiverseArcade.Core;

namespace MultiverseArcade.Prima
{
    /// <summary>
    /// Titik masuk integrasi Restaurant Rush dengan GameManager global Multiverse Arcade.
    /// Mengimplementasikan kontrak IArcadeGame.
    /// </summary>
    public class RestaurantGameEntry : MonoBehaviour, IArcadeGame
    {
        public static RestaurantGameEntry Instance { get; private set; }

        public string GameId => "prima";

        private bool _resultReported;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterArcadeGame(this);
            }
            else
            {
                OnGameEnter();
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.UnregisterArcadeGame(this);
            }
            OnGameExit();
        }

        public void OnGameEnter()
        {
            Debug.Log("[RestaurantRush] Memasuki sesi Restaurant Rush...");
            _resultReported = false;
            Time.timeScale = 1.0f;
        }

        public void OnGamePause()
        {
            Debug.Log("[RestaurantRush] Restaurant Rush dipause.");
            Time.timeScale = 0.0f;
        }

        public void OnGameResume()
        {
            Debug.Log("[RestaurantRush] Restaurant Rush di-resume.");
            Time.timeScale = 1.0f;
        }

        public void OnGameRestart()
        {
            Debug.Log("[RestaurantRush] Merestart Restaurant Rush...");
            Time.timeScale = 1.0f;
            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.RestartCurrentScene();
            }
        }

        public void OnGameExit()
        {
            Debug.Log("[RestaurantRush] Keluar dari Restaurant Rush...");
            Time.timeScale = 1.0f;
            StopAllCoroutines();
        }

        /// <summary>
        /// Melaporkan hasil akhir level ke hub The Nexus (GDD v3.0 bagian 8).
        /// Dipanggil tepat satu kali per sesi/level selesai.
        /// </summary>
        public void ReportMatchResult(int finalScore, bool playerWon, float matchDurationSec)
        {
            if (_resultReported) return;
            _resultReported = true;

            EventBus.RaiseGameResult(new GameResult
            {
                gameId = GameId,
                score = finalScore,
                hasWinState = true,
                won = playerWon,
                completed = true,
                durationSec = matchDurationSec
            });
        }
    }
}
