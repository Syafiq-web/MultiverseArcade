using MultiverseArcade.Core;
using UnityEngine;

namespace MultiverseArcade.Jaya
{
    public sealed class IslesGameEntry : MonoBehaviour, IArcadeGame
    {
        internal const string Id = "jaya";

        [SerializeField] private IslesSessionController session;
        [SerializeField] private AudioSource localMusic;

        private AudioManager musicManager;

        public string GameId => Id;
        public bool CanPause => session != null && !session.IsCompleted;

        private void Start()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterArcadeGame(this);
                return;
            }

            // Play langsung dari Game_Jaya tidak menjalankan Bootstrap.
            if (SceneLoader.Instance == null)
            {
                new GameObject(nameof(SceneLoader)).AddComponent<SceneLoader>();
            }
            OnGameEnter();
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
            StopAllCoroutines();
            Time.timeScale = 1f;
            OnGameResume();

            if (localMusic == null || localMusic.clip == null)
            {
                return;
            }

            musicManager = AudioManager.Instance;
            if (musicManager != null)
            {
                musicManager.PlayMusic(localMusic.clip, fadeDuration: 0f);
            }
            else
            {
                localMusic.Play();
            }
        }

        public void OnGamePause() => session.SetPaused(true);

        public void OnGameResume() => session.SetPaused(false);

        public void OnGameRestart()
        {
            session.StopRun();
            // GameManager memuat ulang scene sendiri jika restart dimulai lewat hub.
            if (GameManager.Instance == null && SceneLoader.Instance != null)
            {
                SceneLoader.Instance.RestartCurrentScene();
            }
        }

        public void OnGameExit()
        {
            StopAllCoroutines();
            Time.timeScale = 1f;
            session.StopRun();
            if (musicManager != null)
            {
                musicManager.StopMusic();
            }

            if (localMusic != null)
            {
                localMusic.Stop();
            }
        }
    }
}
