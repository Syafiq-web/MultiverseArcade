using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // Tampilan di layar: skor, pesan, bonus, dan kartu hasil
    public class SkyJumpHUD : MonoBehaviour
    {
        // Pesan tampil selama 1,1 detik
        private const float MessageTime = 1.1f;
        // Tulisan bonus tampil selama 1,3 detik
        private const float BonusTime = 1.3f;
        // Jarak pesan dan bonus dari angka skor
        private const float Gap = 36f;

        // Kelompok tampilan saat bermain
        [SerializeField] private CanvasGroup _playGroup;
        // Angka skor
        [SerializeField] private TextMeshProUGUI _score;
        // Tulisan ketinggian dan jumlah kristal
        [SerializeField] private TextMeshProUGUI _details;
        // Tulisan pesan di kiri skor
        [SerializeField] private TextMeshProUGUI _status;
        // Tulisan bonus di kanan skor
        [SerializeField] private TextMeshProUGUI _bonus;

        // Kelompok tampilan kartu hasil
        [SerializeField] private CanvasGroup _resultGroup;
        // Kartu hasil
        [SerializeField] private RectTransform _resultCard;
        // Judul kartu hasil
        [SerializeField] private TextMeshProUGUI _resultTitle;
        // Skor di kartu hasil
        [SerializeField] private TextMeshProUGUI _resultScore;
        // Rincian di kartu hasil
        [SerializeField] private TextMeshProUGUI _resultDetails;
        // Tombol Main lagi
        [SerializeField] private Button _replay;
        // Tombol Kembali ke Nexus
        [SerializeField] private Button _exit;

        // Skor sebenarnya
        private int _targetScore;
        // Skor yang sedang tampil, mengejar skor sebenarnya
        private float _shownScore;
        // Ketinggian terakhir yang ditampilkan
        private int _shownMeters = -1;
        // Efek skor membesar saat dapat bonus
        private float _punch;

        // Sudah berapa lama pesan tampil
        private float _messageAge = MessageTime;
        // Ukuran pesan
        private float _messageSize = 1f;
        // Sudah berapa lama bonus tampil
        private float _bonusAge = BonusTime;
        // Jumlah bonus beruntun
        private int _bonusTotal;
        // Apakah kartu hasil sedang ditampilkan
        private bool _showResult;

        // Pengumuman saat tombol Main lagi diklik
        public event Action ReplayClicked;
        // Pengumuman saat tombol Kembali diklik
        public event Action ExitClicked;

        // Menyambungkan tulisan dan tombol (dipanggil SkyJumpBuilder)
        public void Configure(CanvasGroup playGroup, TextMeshProUGUI score, TextMeshProUGUI details, TextMeshProUGUI status, TextMeshProUGUI bonus,
            CanvasGroup resultGroup, RectTransform resultCard, TextMeshProUGUI resultTitle, TextMeshProUGUI resultScore,
            TextMeshProUGUI resultDetails, Button replay, Button exit)
        {
            // Simpan kelompok tampilan bermain
            _playGroup = playGroup;
            // Simpan angka skor
            _score = score;
            // Simpan tulisan rincian
            _details = details;
            // Simpan tulisan pesan
            _status = status;
            // Simpan tulisan bonus
            _bonus = bonus;
            // Simpan kelompok kartu hasil
            _resultGroup = resultGroup;
            // Simpan kartu hasil
            _resultCard = resultCard;
            // Simpan judul hasil
            _resultTitle = resultTitle;
            // Simpan skor hasil
            _resultScore = resultScore;
            // Simpan rincian hasil
            _resultDetails = resultDetails;
            // Simpan tombol Main lagi
            _replay = replay;
            // Simpan tombol Kembali
            _exit = exit;
        }

        // Logika tombol: teruskan klik ke SkyJumpGame
        private void Awake()
        {
            // Saat tombol Main lagi diklik, umumkan
            _replay.onClick.AddListener(() => ReplayClicked?.Invoke());
            // Saat tombol Kembali diklik, umumkan
            _exit.onClick.AddListener(() => ExitClicked?.Invoke());
        }

        // Logika mengosongkan tampilan setiap ronde baru
        public void ResetRun()
        {
            // Sembunyikan kartu hasil
            _showResult = false;
            // Matikan tombol di kartu hasil
            _resultGroup.interactable = _resultGroup.blocksRaycasts = false;
            // Mulai angka skor dari nol
            _shownScore = 0f;
            // Anggap pesan sudah selesai tampil
            _messageAge = MessageTime;
            // Anggap bonus sudah selesai tampil
            _bonusAge = BonusTime;
            // Paksa tulisan ketinggian diperbarui
            _shownMeters = -1;
            // Tampilkan semuanya nol
            SetProgress(0, 0, 0);
        }

        // Logika memperbarui skor, ketinggian, dan jumlah kristal
        public void SetProgress(int score, int meters, int crystals)
        {
            // Simpan skor sebenarnya
            _targetScore = score;
            // Berhenti kalau ketinggiannya belum berubah
            if (meters == _shownMeters) return;
            // Ingat ketinggian yang ditampilkan
            _shownMeters = meters;
            // Tulis ketinggian dan jumlah kristal
            _details.text = $"{meters} m     {crystals} kristal";
        }

        // Logika menampilkan petunjuk kontrol di bawah skor
        public void ShowHint(string text)
        {
            // Tulis petunjuknya
            _details.text = text;
            // Supaya tergantikan saat Nimbo mulai naik
            _shownMeters = -1;
        }

        // Logika menampilkan pesan, misalnya hitung mundur dan nama area
        public void ShowMessage(string text, float size = 1f)
        {
            // Simpan ukuran pesan
            _messageSize = size;
            // Tulis pesannya
            _status.text = text;
            // Mulai hitung waktu tampil
            _messageAge = 0f;
        }

        // Logika bonus beruntun: kristal yang diambil berdekatan dijumlahkan (+25, +50, ...)
        public void ShowBonus(int points)
        {
            // Jumlahkan kalau bonus sebelumnya masih tampil, kalau tidak mulai baru
            _bonusTotal = _bonusAge < BonusTime * 0.8f ? _bonusTotal + points : points;
            // Tampilkan jumlah bonusnya
            ShowBonusText($"+{_bonusTotal}");
        }

        // Logika menampilkan tulisan bonus di samping skor
        public void ShowBonusText(string text)
        {
            // Kalau bukan bonus angka, kosongkan jumlah bonus
            if (!text.StartsWith("+")) _bonusTotal = 0;
            // Tulis bonusnya
            _bonus.text = text;
            // Mulai hitung waktu tampil
            _bonusAge = 0f;
            // Buat angka skor membesar sesaat
            _punch = 1f;
        }

        // Logika mengisi kartu hasil
        public void ShowResult(int score, int meters, int crystals, int previousBest)
        {
            // Judul "Rekor baru!" kalau rekor lama terlampaui
            _resultTitle.text = score > previousBest ? "Rekor baru!" : "Nimbo jatuh";

            // Tulis skor akhir
            _resultScore.text = score.ToString();
            // Tulis ketinggian, kristal, dan skor terbaik
            _resultDetails.text = $"Ketinggian {meters} m\nKristal {crystals} x {SkyJumpRules.CrystalPoints}\n" +
                                  $"Skor terbaik {Mathf.Max(score, previousBest)}";

            // Mulai tampilkan kartu hasil
            _showResult = true;
            // Aktifkan tombolnya
            _resultGroup.interactable = _resultGroup.blocksRaycasts = true;
        }

        // Logika animasi tampilan setiap frame
        private void Update()
        {
            // Lama frame, tetap berjalan saat game dijeda
            float dt = Time.unscaledDeltaTime;
            // Hitung kehalusan gerak
            float blend = 1f - Mathf.Exp(-12f * dt);

            // Angka di layar mengejar skor sebenarnya
            _shownScore = Mathf.Abs(_targetScore - _shownScore) < 0.6f ? _targetScore : Mathf.Lerp(_shownScore, _targetScore, blend);
            // Tulis angkanya
            _score.SetText("{0}", Mathf.FloorToInt(_shownScore));
            // Kurangi efek membesar pelan-pelan
            _punch = Mathf.MoveTowards(_punch, 0f, dt * 4f);
            // Terapkan ukuran angka skor
            _score.rectTransform.localScale = Vector3.one * (1f + 0.25f * _punch * _punch);

            // Tambah waktu tampil pesan
            _messageAge += dt;
            // Ubah jadi kemajuan 0 (baru muncul) sampai 1 (selesai)
            float m = Mathf.Clamp01(_messageAge / MessageTime);
            // Pudarkan pesan
            _status.alpha = 1f - m * m * m;
            // Pesan muncul besar lalu mengecil
            _status.rectTransform.localScale = Vector3.one * _messageSize * Mathf.Lerp(1.35f, 1f, OutCubic(Mathf.Clamp01(m * 3f)));

            // Tambah waktu tampil bonus
            _bonusAge += dt;
            // Ubah jadi kemajuan 0 (baru muncul) sampai 1 (selesai)
            float b = Mathf.Clamp01(_bonusAge / BonusTime);
            // Pudarkan bonus
            _bonus.alpha = 1f - b * b * b;
            // Bonus muncul besar lalu mengecil
            _bonus.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, OutCubic(Mathf.Clamp01(b * 4f)));

            // Setengah lebar angka skor ditambah jarak
            float half = _score.preferredWidth * _score.rectTransform.localScale.x * 0.5f + Gap;
            // Posisi angka skor
            Vector2 sp = _score.rectTransform.anchoredPosition;
            // Taruh pesan di kiri skor
            _status.rectTransform.anchoredPosition = new Vector2(-half, sp.y);
            // Taruh bonus di kanan skor, sedikit naik
            _bonus.rectTransform.anchoredPosition = new Vector2(half, sp.y + 10f * OutCubic(b));

            // Munculkan kartu hasil pelan-pelan
            _resultGroup.alpha = Mathf.Lerp(_resultGroup.alpha, _showResult ? 1f : 0f, blend);
            // Sembunyikan tampilan bermain saat kartu muncul
            _playGroup.alpha = 1f - _resultGroup.alpha;
            // Kartu membesar sedikit saat muncul
            _resultCard.localScale = Vector3.one * Mathf.Lerp(0.88f, 1f, _resultGroup.alpha);
        }

        // Rumus gerak halus: cepat di awal, melambat di akhir
        private static float OutCubic(float t)
        {
            // Sisa kemajuan
            float u = 1f - t;
            // Hasilnya cepat di awal, melambat di akhir
            return 1f - u * u * u;
        }
    }
}
