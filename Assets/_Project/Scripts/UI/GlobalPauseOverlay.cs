using MultiverseArcade.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MultiverseArcade.UI
{
    /// <summary>
    /// Menu jeda (Esc) yang sama untuk semua game: lanjut, ulang dari awal, atau kembali ke Nexus.
    /// Pemain selalu bisa pindah game tanpa harus menyelesaikan ronde.
    /// </summary>
    public class GlobalPauseOverlay : MonoBehaviour
    {
        private const float FadeTime = 0.16f;

        [SerializeField] private CanvasGroup _group;
        [SerializeField] private RectTransform _card;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _nexusButton;

        private float _age;

        public void Configure(CanvasGroup group, RectTransform card, Button resume, Button restart, Button nexus)
        {
            _group = group;
            _card = card;
            _resumeButton = resume;
            _restartButton = restart;
            _nexusButton = nexus;
        }

        private void Awake()
        {
            _resumeButton.onClick.AddListener(() => Run(g => g.ResumeGame()));
            _restartButton.onClick.AddListener(() => Run(g => g.RestartCurrentGame()));
            _nexusButton.onClick.AddListener(() => Run(g => g.GoToNexus()));
        }

        private void OnEnable()
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            _age = 0f;
            Animate();
            // Tombol pertama terpilih, jadi menu bisa dipakai dengan panah dan Enter saja.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_resumeButton.gameObject);
        }

        private void OnDisable()
        {
            // Tanpa ini, Spasi/Enter di dalam game masih menekan tombol menu yang sudah tersembunyi.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private void Update()
        {
            // timeScale = 0 selama jeda, jadi animasinya memakai waktu nyata.
            _age += Time.unscaledDeltaTime;
            Animate();
        }

        private void Animate()
        {
            float u = 1f - Mathf.Clamp01(_age / FadeTime);
            float eased = 1f - u * u * u;
            _group.alpha = eased;
            _card.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, eased);
        }

        private static void Run(System.Action<GameManager> action)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            if (GameManager.Instance != null) action(GameManager.Instance);
        }
    }
}
