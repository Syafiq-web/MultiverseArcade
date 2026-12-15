using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // SkyJumpHUD: tampilan skor dan hasil.
    // Semua teks di layar: skor besar di tengah atas, status di kirinya (Siap 3, Lompat!, nama zona),
    // bonus di kanannya (+25, Roket!), detail tinggi/kristal di bawahnya, dan kartu hasil saat kalah.
    // HUD tidak menghitung skor. Ia hanya menampilkan angka yang dikirim SkyJumpGame.
    /// <summary>
    /// Skor selama main dan layar hasil. Pesan hanya muncul di baris skor (status di kiri, bonus di kanan)
    /// supaya tidak pernah menutupi Nimbo atau pijakan.
    /// </summary>
    public class SkyJumpHUD : MonoBehaviour
    {
        private const float MessageTime = 1.1f;
        private const float BonusTime = 1.3f;
        private const float Gap = 36f;

        [SerializeField] private CanvasGroup _playGroup;
        [SerializeField] private TextMeshProUGUI _score;
        [SerializeField] private TextMeshProUGUI _details;
        [SerializeField] private TextMeshProUGUI _status;
        [SerializeField] private TextMeshProUGUI _bonus;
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
        private float _punch;
        private float _messageAge = MessageTime;
        private float _messageSize = 1f;
        private float _bonusAge = BonusTime;
        private int _bonusTotal;
        private bool _showResult;

        public event Action ReplayClicked;
        public event Action ExitClicked;

        public void Configure(CanvasGroup playGroup, TextMeshProUGUI score, TextMeshProUGUI details, TextMeshProUGUI status, TextMeshProUGUI bonus,
            CanvasGroup resultGroup, RectTransform resultCard, TextMeshProUGUI resultTitle, TextMeshProUGUI resultScore,
            TextMeshProUGUI resultDetails, Button replay, Button exit)
        {
            _playGroup = playGroup;
            _score = score;
            _details = details;
            _status = status;
            _bonus = bonus;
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
            _bonusAge = BonusTime;
            _shownMeters = -1;
            SetProgress(0, 0, 0);
        }

        public void SetProgress(int score, int meters, int crystals)
        {
            _targetScore = score;
            if (meters == _shownMeters) return;
            _shownMeters = meters;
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
            _status.text = text;
            _messageAge = 0f;
        }

        // Bonus beruntun di HUD.
        // Kalau kristal diambil sebelum tulisan bonus sebelumnya hilang, angkanya dijumlahkan
        // (+25, +50, +75...). Kalau sudah lewat, mulai lagi dari +25.
        /// <summary>Bonus beruntun dijumlahkan di samping skor, lalu angka skor ikut mengejar.</summary>
        public void ShowBonus(int points)
        {
            _bonusTotal = _bonusAge < BonusTime * 0.8f ? _bonusTotal + points : points;
            ShowBonusText($"+{_bonusTotal}");
        }

        public void ShowBonusText(string text)
        {
            if (!text.StartsWith("+")) _bonusTotal = 0;
            _bonus.text = text;
            _bonusAge = 0f;
            _punch = 1f;
        }

        // Kartu hasil di HUD saat kalah.
        // Judul "Rekor baru!" hanya kalau skor melebihi rekor lama, selain itu "Nimbo jatuh".
        // Kartu tidak langsung muncul: di Update, transparansinya naik pelan (fade in) dan ukurannya membesar.
        public void ShowResult(int score, int meters, int crystals, int previousBest)
        {
            _resultTitle.text = score > previousBest ? "Rekor baru!" : "Nimbo jatuh";
            _resultScore.text = score.ToString();
            _resultDetails.text = $"Ketinggian {meters} m\nKristal {crystals} x {SkyJumpRules.CrystalPoints}\n" +
                                  $"Skor terbaik {Mathf.Max(score, previousBest)}";
            _showResult = true;
            _resultGroup.interactable = _resultGroup.blocksRaycasts = true;
        }

        // Animasi HUD setiap frame.
        // Memakai unscaledDeltaTime (waktu asli) supaya animasi tetap jalan walau game dijeda.
        //   - Skor yang tampil MENGEJAR skor asli dengan Lerp, jadi angkanya mengalir naik, tidak meloncat.
        //   - Saat bonus, skor membesar sesaat (_punch) lalu kembali.
        //   - Status dan bonus memudar (alpha turun) lalu hilang.
        //   - Posisi status dan bonus mengikuti lebar angka skor, karena skor bisa jadi 3 atau 4 digit.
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
            _status.alpha = 1f - m * m * m;
            _status.rectTransform.localScale = Vector3.one * _messageSize * Mathf.Lerp(1.35f, 1f, OutCubic(Mathf.Clamp01(m * 3f)));

            _bonusAge += dt;
            float b = Mathf.Clamp01(_bonusAge / BonusTime);
            _bonus.alpha = 1f - b * b * b;
            _bonus.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, OutCubic(Mathf.Clamp01(b * 4f)));

            // Keduanya menempel di tepi angka skor, yang lebarnya berubah saat skor bertambah digit.
            float half = _score.preferredWidth * _score.rectTransform.localScale.x * 0.5f + Gap;
            Vector2 sp = _score.rectTransform.anchoredPosition;
            _status.rectTransform.anchoredPosition = new Vector2(-half, sp.y);
            _bonus.rectTransform.anchoredPosition = new Vector2(half, sp.y + 10f * OutCubic(b));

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
