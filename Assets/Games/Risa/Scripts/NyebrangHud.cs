using TMPro;
using UnityEngine;

namespace MultiverseArcade.Risa
{
    /// <summary>
    /// Tampilan HUD Nyebrang. Semua teks diisi lewat method supaya
    /// NyebrangGameManager tidak perlu tahu detail komponen UI.
    /// </summary>
    public class NyebrangHud : MonoBehaviour
    {
        [SerializeField] private TMP_Text _scoreText;
        [SerializeField] private TMP_Text _livesText;
        [SerializeField] private TMP_Text _levelText;
        [SerializeField] private TMP_Text _messageText;
        [SerializeField] private TMP_Text _hintText;

        [Header("Panel Game Over")]
        [SerializeField] private GameObject _gameOverPanel;
        [SerializeField] private TMP_Text _finalScoreText;
        [SerializeField] private TMP_Text _bestScoreText;

        public void SetScore(int value)
        {
            if (_scoreText != null) _scoreText.text = $"SKOR {value}";
        }

        public void SetLives(int value)
        {
            if (_livesText != null) _livesText.text = $"NYAWA {value}";
        }

        public void SetLevel(int value)
        {
            if (_levelText != null) _levelText.text = $"LEVEL {value}";
        }

        public void SetMessage(string message)
        {
            if (_messageText != null) _messageText.text = message;
        }

        public void SetHint(string hint)
        {
            if (_hintText != null) _hintText.text = hint;
        }

        public void ShowGameOver(int score, int best)
        {
            if (_gameOverPanel != null) _gameOverPanel.SetActive(true);
            if (_finalScoreText != null) _finalScoreText.text = $"Skor akhir: {score}";
            if (_bestScoreText != null) _bestScoreText.text = best > score ? $"Terbaik: {best}" : "Rekor baru!";
        }

        public void HideGameOver()
        {
            if (_gameOverPanel != null) _gameOverPanel.SetActive(false);
        }
    }
}
