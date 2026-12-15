using MultiverseArcade.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MultiverseArcade.Jaya
{
    public sealed class IslesResultPanel : MonoBehaviour
    {
        [SerializeField] private TMP_Text durationText;
        [SerializeField] private Button replayButton;
        [SerializeField] private Button nexusButton;
        [SerializeField] private IslesOrbitCamera orbitCamera;
        [SerializeField] private Behaviour gameOverlay;
        [SerializeField] private GameObject pauseButton;

        // Tombol dihubungkan ke metode navigasi, sehingga tidak perlu memuat scene dari kode UI lain.
        private void Awake()
        {
            replayButton.onClick.AddListener(Replay);
            nexusButton.onClick.AddListener(ReturnToNexus);
        }

        // Terima durasi akhir dari sesi; hentikan orbit dan serahkan fokus serta kursor ke panel.
        internal void Show(float elapsedSeconds)
        {
            int seconds = Mathf.FloorToInt(elapsedSeconds);
            durationText.text = $"Durasi: {seconds / 60:00}:{seconds % 60:00}";
            orbitCamera.enabled = false;
            gameOverlay.enabled = false;
            pauseButton.SetActive(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            gameObject.SetActive(true);
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(replayButton.gameObject);
            }
        }

        // Memuat ulang scene agar timer, pickup, rintangan, dan status ronde kembali ke keadaan awal.
        private void Replay()
        {
            GetSceneLoader().RestartCurrentScene();
        }

        private void ReturnToNexus()
        {
            if (GameManager.Instance != null && SceneLoader.Instance != null)
            {
                GameManager.Instance.GoToNexus();
            }
            else
            {
                GetSceneLoader().GoToNexus();
            }
        }

        private static SceneLoader GetSceneLoader()
        {
            // Game_Jaya juga bisa dibuka langsung dari Editor, tanpa Bootstrap.
            return SceneLoader.Instance != null
                ? SceneLoader.Instance
                : new GameObject(nameof(SceneLoader)).AddComponent<SceneLoader>();
        }
    }
}
