using UnityEngine;
using UnityEngine.UI;
using TMPro;
using MultiverseArcade.Core;

namespace MultiverseArcade.Prima
{
    /// <summary>
    /// Menampilkan HUD gameplay (Level, Koin, Waktu, Kombo, Petunjuk Aksi)
    /// serta Panel Hasil Level (Menang/Kalah, Ulangi, Level Berikutnya, Kembali ke Nexus).
    /// </summary>
    public class RestaurantHUD : MonoBehaviour
    {
        [Header("Top HUD Texts")]
        [SerializeField] private TextMeshProUGUI _levelText;
        [SerializeField] private TextMeshProUGUI _moneyText;
        [SerializeField] private TextMeshProUGUI _timerText;
        [SerializeField] private TextMeshProUGUI _comboText;
        [SerializeField] private TextMeshProUGUI _hintText;

        [Header("Result Panel")]
        [SerializeField] private GameObject _resultPanel;
        [SerializeField] private TextMeshProUGUI _resultTitleText;
        [SerializeField] private TextMeshProUGUI _resultStatsText;
        [SerializeField] private Button _retryButton;
        [SerializeField] private Button _nextLevelButton;
        [SerializeField] private Button _returnHubButton;

        private void OnEnable()
        {
            WaiterInput.OnStatusHintChanged += HandleHintChanged;
        }

        private void OnDisable()
        {
            WaiterInput.OnStatusHintChanged -= HandleHintChanged;
        }

        private void Start()
        {
            if (_retryButton != null)
            {
                _retryButton.onClick.AddListener(OnRetryClicked);
            }
            if (_nextLevelButton != null)
            {
                _nextLevelButton.onClick.AddListener(OnNextLevelClicked);
            }
            if (_returnHubButton != null)
            {
                _returnHubButton.onClick.AddListener(OnReturnHubClicked);
            }

            HideResultPanel();
        }

        public void SetupHUD(TextMeshProUGUI levelText, TextMeshProUGUI moneyText, TextMeshProUGUI timerText,
            TextMeshProUGUI comboText, TextMeshProUGUI hintText, GameObject resultPanel,
            TextMeshProUGUI resultTitle, TextMeshProUGUI resultStats,
            Button retryBtn, Button nextBtn, Button returnBtn)
        {
            _levelText = levelText;
            _moneyText = moneyText;
            _timerText = timerText;
            _comboText = comboText;
            _hintText = hintText;
            _resultPanel = resultPanel;
            _resultTitleText = resultTitle;
            _resultStatsText = resultStats;
            _retryButton = retryBtn;
            _nextLevelButton = nextBtn;
            _returnHubButton = returnBtn;
        }

        public void UpdateMatchHUD(int money, int targetMoney, float remainingSeconds, int combo, int levelNum)
        {
            if (_levelText != null) _levelText.text = $"Level {levelNum}";
            if (_moneyText != null) _moneyText.text = $"Koin: {money} / {targetMoney}";
            if (_comboText != null) _comboText.text = $"Kombo: x{combo}";

            if (_timerText != null)
            {
                int totalSec = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds));
                int mins = totalSec / 60;
                int secs = totalSec % 60;
                _timerText.text = $"Waktu: {mins:00}:{secs:00}";
                _timerText.color = remainingSeconds <= 15f ? new Color(1f, 0.3f, 0.3f) : Color.white;
            }
        }

        public void ShowResultPanel(bool won, int totalMoney, int targetMoney, int customersServed, bool showNextLevel)
        {
            if (_resultPanel != null) _resultPanel.SetActive(true);

            if (_resultTitleText != null)
            {
                _resultTitleText.text = won ? "LEVEL SELESAI - MENANG!" : "WAKTU HABIS - COBA LAGI";
                _resultTitleText.color = won ? new Color(0.35f, 0.95f, 0.45f) : new Color(1f, 0.45f, 0.35f);
            }

            if (_resultStatsText != null)
            {
                _resultStatsText.text = $"Total Pendapatan: {totalMoney} / {targetMoney} Koin\nPelanggan Terlayani: {customersServed}";
            }

            if (_nextLevelButton != null)
            {
                _nextLevelButton.gameObject.SetActive(showNextLevel);
            }
        }

        public void HideResultPanel()
        {
            if (_resultPanel != null) _resultPanel.SetActive(false);
        }

        private void HandleHintChanged(string hint)
        {
            if (_hintText != null) _hintText.text = hint;
        }

        private void OnRetryClicked()
        {
            Time.timeScale = 1.0f;
            if (RestaurantMatchManager.Instance != null)
            {
                RestaurantMatchManager.Instance.RestartCurrentLevel();
            }
            else if (RestaurantGameEntry.Instance != null)
            {
                RestaurantGameEntry.Instance.OnGameRestart();
            }
        }

        private void OnNextLevelClicked()
        {
            Time.timeScale = 1.0f;
            if (RestaurantMatchManager.Instance != null)
            {
                RestaurantMatchManager.Instance.LoadNextLevel();
            }
        }

        private void OnReturnHubClicked()
        {
            Time.timeScale = 1.0f;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.GoToNexus();
            }
        }
    }
}
