using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiverseArcade.Syafiq.SkyJump
{
    /// <summary>Skor selama main, hitung mundur, pesan singkat, dan layar hasil.</summary>
    public class SkyJumpHUD : MonoBehaviour
    {
        private const float MessageTime = 1.1f;

        [SerializeField] private CanvasGroup _playGroup;
        [SerializeField] private TextMeshProUGUI _score;
        [SerializeField] private TextMeshProUGUI _details;
        [SerializeField] private TextMeshProUGUI _message;
        [SerializeField] private CanvasGroup _resultGroup;
        [SerializeField] private RectTransform _resultCard;
        [SerializeField] private TextMeshProUGUI _resultTitle;
        [SerializeField] private TextMeshProUGUI _resultScore;
        [SerializeField] private TextMeshProUGUI _resultDetails;
        [SerializeField] private Button _replay;
        [SerializeField] private Button _exit;

        private int _targetScore;
        private float _shownScore;
        private int _shownMeters = -1;
        private int _shownCrystals = -1;
        private float _punch;
        private float _messageAge = MessageTime;
        private float _messageSize = 1f;
        private bool _showResult;

        public event Action ReplayClicked;
        public event Action ExitClicked;

        public void Configure(CanvasGroup playGroup, TextMeshProUGUI score, TextMeshProUGUI details, TextMeshProUGUI message,
            CanvasGroup resultGroup, RectTransform resultCard, TextMeshProUGUI resultTitle, TextMeshProUGUI resultScore,
            TextMeshProUGUI resultDetails, Button replay, Button exit)
        {
            _playGroup = playGroup;
            _score = score;
            _details = details;
            _message = message;
            _resultGroup = resultGroup;
            _resultCard = resultCard;
            _resultTitle = resultTitle;
            _resultScore = resultScore;
            _resultDetails = resultDetails;
            _replay = replay;
            _exit = exit;
        }

        private void Awake()
        {
            _replay.onClick.AddListener(() => ReplayClicked?.Invoke());
            _exit.onClick.AddListener(() => ExitClicked?.Invoke());
        }

        public void ResetRun()
        {
            _showResult = false;
            _resultGroup.interactable = _resultGroup.blocksRaycasts = false;
            _shownScore = 0f;
            _messageAge = MessageTime;
            SetProgress(0, 0, 0);
        }

        public void SetProgress(int score, int meters, int crystals)
        {
            _targetScore = score;
            if (meters == _shownMeters && crystals == _shownCrystals) return;
            if (crystals > _shownCrystals && _shownCrystals >= 0) _punch = 1f;
            _shownMeters = meters;
            _shownCrystals = crystals;
            _details.text = $"{meters} m     {crystals} kristal";
        }

        /// <summary>Petunjuk di bawah skor; otomatis tergantikan begitu Nimbo mulai naik.</summary>
        public void ShowHint(string text)
        {
            _details.text = text;
            _shownMeters = -1;
        }

        public void ShowMessage(string text, float size = 1f)
        {
            _messageSize = size;
            _message.text = text;
            _messageAge = 0f;
        }

        public void ShowResult(int score, int meters, int crystals, int previousBest)
        {
            _resultTitle.text = score > previousBest ? "Rekor baru!" : "Nimbo jatuh";
            _resultScore.text = score.ToString();
            _resultDetails.text = $"Ketinggian {meters} m\nKristal {crystals} x {SkyJumpRules.CrystalPoints}\n" +
                                  $"Skor terbaik {Mathf.Max(score, previousBest)}";
            _showResult = true;
            _resultGroup.interactable = _resultGroup.blocksRaycasts = true;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float blend = 1f - Mathf.Exp(-12f * dt);

            // Angka mengejar skor asli, jadi bonus terasa mengalir dan tidak meloncat.
            _shownScore = Mathf.Abs(_targetScore - _shownScore) < 0.6f ? _targetScore : Mathf.Lerp(_shownScore, _targetScore, blend);
            _score.SetText("{0}", Mathf.FloorToInt(_shownScore));
            _punch = Mathf.MoveTowards(_punch, 0f, dt * 4f);
            _score.rectTransform.localScale = Vector3.one * (1f + 0.25f * _punch * _punch);

            _messageAge += dt;
            float m = Mathf.Clamp01(_messageAge / MessageTime);
            _message.alpha = 1f - m * m * m;
            _message.rectTransform.localScale = Vector3.one * _messageSize * Mathf.Lerp(1.35f, 1f, OutCubic(Mathf.Clamp01(m * 3f)));

            _resultGroup.alpha = Mathf.Lerp(_resultGroup.alpha, _showResult ? 1f : 0f, blend);
            _playGroup.alpha = 1f - _resultGroup.alpha;
            _resultCard.localScale = Vector3.one * Mathf.Lerp(0.88f, 1f, _resultGroup.alpha);
        }

        private static float OutCubic(float t)
        {
            float u = 1f - t;
            return 1f - u * u * u;
        }
    }
}
