using UnityEngine;
using MultiverseArcade.Core;

namespace MultiverseArcade.Brili
{
    /// <summary>
    /// Titik masuk integrasi Tempest Defense dengan GameManager global.
    /// Mengimplementasikan kontrak IArcadeGame dengan GameId "brili".
    /// </summary>
    public class BriliGameEntry : MonoBehaviour, IArcadeGame
    {
        public string GameId => "brili";

        public bool CanPause => CastleDefenseManager.Instance == null || !CastleDefenseManager.Instance.IsGameOver;

        private void Start()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterArcadeGame(this);
            }
            else
            {
                // Fallback jika scene Game_Brili dijalankan langsung tanpa Bootstrap
                OnGameEnter();
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.UnregisterArcadeGame(this);
            }
        }

        public void OnGameEnter()
        {
            Time.timeScale = 1.0f;
            if (CastleDefenseManager.Instance != null)
            {
                CastleDefenseManager.Instance.StartDefense();
            }
        }

        public void OnGamePause()
        {
            Time.timeScale = 0.0f;
        }

        public void OnGameResume()
        {
            Time.timeScale = 1.0f;
        }

        public void OnGameRestart()
        {
            Time.timeScale = 1.0f;
            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.RestartCurrentScene();
            }
        }

        public void OnGameExit()
        {
            if (CastleDefenseManager.Instance != null)
            {
                CastleDefenseManager.Instance.ReportAbandonedMatch();
            }

            Time.timeScale = 1.0f;
            StopAllCoroutines();
        }
    }
}
