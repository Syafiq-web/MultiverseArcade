using UnityEngine;
using MultiverseArcade.Core;

namespace MultiverseArcade.Brili
{
    /// <summary>
    /// Titik masuk integrasi Tempest Defense dengan GameManager global.
    /// Mengimplementasikan kontrak IArcadeGame dengan GameId "brili".
    /// </summary>
    // FLOW: Jembatan antara Hub kelompok (GameManager) dan game Tempest Defense.
    // 1. Start() mendaftarkan game ini ("brili") ke GameManager, atau langsung memanggil OnGameEnter() jika tes mandiri.
    // 2. Mengatur siklus hidup game: Masuk (OnGameEnter) -> Pause/Resume -> Restart (lewat SceneLoader) -> Keluar (OnGameExit).
    // CRUD: Create/Update registrasi sesi game aktif di GameManager & reset Time.timeScale.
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

        // Dipanggil Hub saat scene siap dimuat: normalkan waktu dan mulai permainan
        public void OnGameEnter()
        {
            Time.timeScale = 1.0f;
            if (CastleDefenseManager.Instance != null)
            {
                CastleDefenseManager.Instance.StartDefense();
            }
        }

        // Dipanggil Hub saat pemain menekan Pause / Resume / Restart / Keluar
        public void OnGamePause()
        {
            Time.timeScale = 0.0f;
        }

        public void OnGameResume()
        {
            Time.timeScale = 1.0f;
        }

        // Mengulang scene lewat SceneLoader global (tidak memanggil SceneManager langsung)
        public void OnGameRestart()
        {
            Time.timeScale = 1.0f;
            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.RestartCurrentScene();
            }
        }

        // Melaporkan match batal jika keluar di tengah jalan dan mereset Time.timeScale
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
