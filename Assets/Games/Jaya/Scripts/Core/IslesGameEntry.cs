using MultiverseArcade.Core;
using UnityEngine;

namespace MultiverseArcade.Jaya
{
    public sealed class IslesGameEntry : MonoBehaviour, IArcadeGame
    {
        internal const string Id = "jaya";

        [SerializeField] private IslesSessionController session;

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
        }
    }
}
