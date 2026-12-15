using MultiverseArcade.Core;
using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{

    // Alur permainan (state machine): hitung mundur, bermain, jatuh, selesai
    public enum SkyJumpState { Countdown, Playing, Falling, GameOver }

    // Pengatur utama game: alur ronde, skor, suara, dan laporan hasil ke Nexus
    public class SkyJumpGame : MonoBehaviour, IArcadeGame
    {
        // ID game ini untuk Nexus
        private const string Id = "syafiq";

        // Hitung mundur pertama kali masuk: 3 detik
        private const float FirstCountdown = 3f;
        // Hitung mundur saat main lagi: 1 detik
        private const float ReplayCountdown = 1f;
        // Jeda setelah jatuh sebelum kartu hasil muncul: 0,6 detik
        private const float FallTime = 0.6f;

        // Batas lama satu frame, supaya Nimbo tidak loncat jauh saat laptop tersendat
        private const float MaxStep = 1f / 30f;

        // Pengatur gerak Nimbo
        [SerializeField] private JumperController _jumper;
        // Pemasang awan dan item
        [SerializeField] private PlatformSpawner _spawner;
        // Pengatur kamera
        [SerializeField] private SkyCamera _camera;
        // Tampilan skor
        [SerializeField] private SkyJumpHUD _hud;
        // Pengatur partikel
        [SerializeField] private SkyEffects _effects;
        // Hiasan latar
        [SerializeField] private SkyBackdrop _backdrop;

        // Daftar efek suara dan musik
        [Header("Suara")]
        // Suara pantulan, dipilih acak
        [SerializeField] private AudioClip[] _bounceClips;
        // Suara awan pegas dan roket
        [SerializeField] private AudioClip _springClip;
        // Suara awan pink menghilang
        [SerializeField] private AudioClip _vanishClip;
        // Suara awan pink hancur
        [SerializeField] private AudioClip _crumbleClip;
        // Suara ambil kristal, dipilih acak
        [SerializeField] private AudioClip[] _crystalClips;
        // Suara hitung mundur
        [SerializeField] private AudioClip _countClip;
        // Suara mulai bermain
        [SerializeField] private AudioClip _startClip;
        // Suara kalah
        [SerializeField] private AudioClip _gameOverClip;
        // Musik latar, dipakai kalau scene di-Play langsung
        [Tooltip("Hanya dipakai saat scene dijalankan langsung tanpa Bootstrap; lewat Nexus musik diputar GameManager dari GameInfo.")]
        [SerializeField] private AudioClip _musicClip;

        // Speaker cadangan kalau AudioManager tidak ada
        private AudioSource _fallbackSfx;

        // Sisa waktu hitung mundur atau jeda jatuh
        private float _timer;
        // Angka hitung mundur yang sedang tampil
        private int _countShown;
        // Ketinggian tertinggi di ronde ini
        private float _bestAltitude;
        // Lama bermain di ronde ini (detik)
        private float _duration;
        // Nama area saat ini
        private string _zone;
        // Apakah hasil ronde ini sudah dikirim ke Nexus
        private bool _reported;

        // Supaya script lain bisa menemukan game ini
        public static SkyJumpGame Instance { get; private set; }

        // ID game ini
        public string GameId => Id;
        // Boleh dijeda selama kartu hasil belum muncul
        public bool CanPause => State != SkyJumpState.GameOver;
        // Keadaan permainan saat ini
        public SkyJumpState State { get; private set; }
        // Jumlah kristal yang sudah diambil
        public int Crystals { get; private set; }
        // Ketinggian tertinggi dalam meter
        public int Meters => Mathf.FloorToInt(_bestAltitude);
        // Skor saat ini
        public int Score => SkyJumpRules.Score(_bestAltitude, Crystals);
        // Nimbo yang sedang dimainkan
        public JumperController Jumper => _jumper;
        // Pemasang awan yang dipakai
        public PlatformSpawner Spawner => _spawner;
        // Hiasan latar yang dipakai
        public SkyBackdrop Backdrop => _backdrop;

        // Menyambungkan script, efek, dan suara (dipanggil SkyJumpBuilder)
        public void Configure(JumperController jumper, PlatformSpawner spawner, SkyCamera cam, SkyJumpHUD hud)
        {
            // Simpan Nimbo
            _jumper = jumper;
            // Simpan pemasang awan
            _spawner = spawner;
            // Simpan kamera
            _camera = cam;
            // Simpan tampilan skor
            _hud = hud;
        }

        // Menyambungkan partikel dan latar
        public void ConfigureEffects(SkyEffects effects, SkyBackdrop backdrop)
        {
            // Simpan pengatur partikel
            _effects = effects;
            // Simpan hiasan latar
            _backdrop = backdrop;
        }

        // Menyambungkan semua efek suara
        public void ConfigureAudio(AudioClip[] bounce, AudioClip spring, AudioClip vanish, AudioClip crumble, AudioClip[] crystal,
            AudioClip count, AudioClip start, AudioClip gameOver)
        {
            // Simpan suara hancur
            _crumbleClip = crumble;
            // Simpan suara pantulan
            _bounceClips = bounce;
            // Simpan suara pegas
            _springClip = spring;
            // Simpan suara menghilang
            _vanishClip = vanish;
            // Simpan suara kristal
            _crystalClips = crystal;
            // Simpan suara hitung mundur
            _countClip = count;
            // Simpan suara mulai
            _startClip = start;
            // Simpan suara kalah
            _gameOverClip = gameOver;
        }

        // Menyambungkan musik latar
        public void ConfigureMusic(AudioClip music) => _musicClip = music;

        // Logika persiapan: dengarkan pantulan Nimbo dan klik tombol hasil
        private void Awake()
        {
            // Daftarkan diri supaya bisa ditemukan script lain
            Instance = this;
            // Saat Nimbo memantul, jalankan HandleBounced
            _jumper.Bounced += HandleBounced;
            // Saat tombol Main lagi diklik, jalankan Replay
            _hud.ReplayClicked += Replay;
            // Saat tombol Kembali diklik, jalankan ExitToNexus
            _hud.ExitClicked += ExitToNexus;
        }

        // Logika awal game: mulai ronde pertama dan daftarkan game ke Nexus
        private void Start()
        {
            // Mulai ronde pertama dengan susunan awan acak
            BeginRun(System.Environment.TickCount, FirstCountdown);
            // Daftarkan game ini ke GameManager kalau ada
            if (GameManager.Instance != null) GameManager.Instance.RegisterArcadeGame(this);
            // Kalau AudioManager tidak ada, pakai suara cadangan
            if (AudioManager.Instance == null) StartFallbackAudio();
        }

        // Volume musik cadangan, sama dengan volume bawaan Nexus
        private const float FallbackMusicVolume = 0.8f * 0.7f;
        // Volume efek suara cadangan, sama dengan volume bawaan Nexus
        private const float FallbackSfxVolume = 0.8f * 0.9f;

        // Logika suara cadangan, dipakai saat scene di-Play langsung tanpa Bootstrap
        private void StartFallbackAudio()
        {
            // Pasang speaker untuk efek suara
            _fallbackSfx = gameObject.AddComponent<AudioSource>();
            // Jangan langsung berbunyi
            _fallbackSfx.playOnAwake = false;

            // Berhenti kalau tidak ada musik
            if (_musicClip == null) return;
            // Pasang speaker untuk musik
            var music = gameObject.AddComponent<AudioSource>();
            // Pilih lagunya
            music.clip = _musicClip;
            // Putar berulang
            music.loop = true;
            // Atur volumenya
            music.volume = FallbackMusicVolume;
            // Mulai putar musik
            music.Play();
        }

        // Logika saat game ditutup: lepaskan pendaftaran dari Nexus
        private void OnDestroy()
        {
            // Lepas pendaftaran dari GameManager
            if (GameManager.Instance != null) GameManager.Instance.UnregisterArcadeGame(this);
            // Hapus catatan bahwa game ini aktif
            if (Instance == this) Instance = null;
        }

        // Logika memulai ronde baru
        public void BeginRun(int seed, float countdown)
        {
            // Mulai dari hitung mundur
            State = SkyJumpState.Countdown;
            // Pasang lama hitung mundur
            _timer = countdown;
            // Belum ada angka yang tampil
            _countShown = 0;
            // Nolkan ketinggian tertinggi
            _bestAltitude = 0f;
            // Nolkan lama bermain
            _duration = 0f;
            // Nolkan jumlah kristal
            Crystals = 0;
            // Hasil ronde ini belum dikirim
            _reported = false;
            // Mulai dari area pertama
            _zone = SkyJumpRules.ZoneName(0f);

            // Kembalikan kamera ke bawah
            _camera.ResetView();
            // Susun ulang awan
            _spawner.ResetRun(seed, _camera.Top);
            // Kembalikan Nimbo ke posisi awal
            _jumper.ResetTo(Vector3.zero);
            // Kosongkan tampilan skor
            _hud.ResetRun();
            // Bersihkan partikel
            _effects.Clear();
            // Bersihkan burung dan pesawat
            _backdrop.ResetRun();

            // Tampilkan petunjuk kontrol
            _hud.ShowHint("Geser mouse atau tekan A / D");
            // Kunci kursor
            CaptureMouse(true);
        }

        // Game loop: dijalankan setiap frame
        private void Update()
        {
            // Ambil lama frame ini, dengan batas
            float dt = Mathf.Min(Time.deltaTime, MaxStep);
            // Berhenti kalau game sedang dijeda
            if (dt <= 0f) return;

            // Perbarui awan dan item
            _spawner.Tick(dt, _camera.Bottom, _camera.Top);

            // Pilih logika sesuai keadaan permainan
            switch (State)
            {
                // Sedang hitung mundur
                case SkyJumpState.Countdown:
                    // Jalankan logika hitung mundur
                    TickCountdown(dt);
                    break;
                // Sedang bermain
                case SkyJumpState.Playing:
                    // Jalankan logika bermain
                    TickPlaying(dt);
                    break;
                // Sedang jatuh
                case SkyJumpState.Falling:
                    // Nimbo terus jatuh tanpa bisa mendarat
                    _jumper.Tick(dt, null);
                    // Kurangi waktu tunggu
                    _timer -= dt;
                    // Kalau waktunya habis, tampilkan kartu hasil
                    if (_timer <= 0f) ShowResult();
                    break;
                // Kartu hasil sedang tampil
                case SkyJumpState.GameOver:
                    // Tekan Spasi atau Enter untuk main lagi
                    if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) Replay();
                    break;
            }
        }

        // Logika hitung mundur 3, 2, 1
        private void TickCountdown(float dt)
        {
            // Nimbo bergerak diam di tempat
            _jumper.TickIdle(dt);

            // Bulatkan sisa waktu ke atas: 3, 2, 1
            int count = Mathf.CeilToInt(_timer);
            // Kalau angkanya berubah
            if (count != _countShown && count > 0)
            {
                // Ingat angka yang tampil
                _countShown = count;
                // Tampilkan angkanya di layar
                _hud.ShowMessage($"Siap {count}", 1.1f);
                // Bunyikan suara hitung mundur
                Play(_countClip, 0.7f);
            }

            // Kurangi sisa waktu
            _timer -= dt;
            // Tunggu kalau waktunya belum habis
            if (_timer > 0f) return;

            // Ganti keadaan jadi bermain
            State = SkyJumpState.Playing;
            // Tampilkan tulisan Lompat!
            _hud.ShowMessage("Lompat!");
            // Bunyikan suara mulai
            Play(_startClip, 0.7f);
            // Nimbo melompat pertama kali
            _jumper.Launch();
        }

        // Logika utama saat bermain
        private void TickPlaying(float dt)
        {
            // Tambah lama bermain
            _duration += dt;
            // Gerakkan Nimbo
            _jumper.Tick(dt, _spawner);
            // Nyalakan asap kalau naik roket
            _effects.SetTrail(_jumper.InRocket);

            // Catat ketinggian tertinggi
            _bestAltitude = Mathf.Max(_bestAltitude, _jumper.Altitude);

            // Titik tengah badan Nimbo
            Vector3 body = _jumper.transform.position + Vector3.up * 0.5f;
            // Ambil semua item yang tersentuh badan
            while (_spawner.TryCollect(body, !_jumper.InRocket, out PickupKind kind)) Collect(kind);

            // Kamera mengikuti Nimbo
            _camera.Follow(_jumper.Altitude, dt);
            // Perbarui skor di layar
            _hud.SetProgress(Score, Meters, Crystals);

            // Cek nama area di ketinggian ini
            string zone = SkyJumpRules.ZoneName(_bestAltitude);
            // Kalau masuk area baru
            if (zone != _zone)
            {
                // Ingat area barunya
                _zone = zone;
                // Tampilkan nama areanya
                _hud.ShowMessage(zone);
            }

            // Kalau Nimbo di bawah layar, jalankan logika kalah
            if (_jumper.Altitude < _camera.Bottom - 1f) Fall();
        }

        // Logika saat item diambil
        private void Collect(PickupKind kind)
        {
            // Kalau yang diambil kristal
            if (kind == PickupKind.Crystal)
            {
                // Tambah jumlah kristal
                Crystals++;
                // Tampilkan tulisan bonus
                _hud.ShowBonus(SkyJumpRules.CrystalPoints);
                // Munculkan kilau
                _effects.Crystal(_jumper.transform.position + Vector3.up * 0.5f);
                // Bunyikan suara kristal
                Play(Pick(_crystalClips), 0.8f);
                // Selesai, sisanya khusus untuk roket
                return;
            }

            // Nyalakan roket
            _jumper.StartRocket();
            // Siapkan awan penyelamat di titik akhir roket
            _spawner.PlanRescue(_jumper.Altitude + SkyJumpRules.RocketHeight);
            // Tampilkan tulisan Roket!
            _hud.ShowBonusText("Roket!");
            // Bunyikan suara roket
            Play(_springClip, 1f);
        }

        // Logika saat Nimbo memantul dari awan
        private void HandleBounced(Platform platform)
        {
            // Munculkan debu di kaki Nimbo
            _effects.Land(_jumper.transform.position, platform.Kind);

            // Awan kuning: bunyikan suara pegas
            if (platform.Kind == PlatformKind.Spring) Play(_springClip, 0.9f);
            // Awan lain: bunyikan suara pantulan
            else Play(Pick(_bounceClips), 0.6f);

            // Kalau awan pink
            if (platform.Kind == PlatformKind.Vanishing)
            {
                // Bunyikan suara hancur
                Play(_crumbleClip, 0.55f);
                // Bunyikan suara menghilang
                Play(_vanishClip, 0.35f);
            }
        }

        // Logika jatuh: bunyi kalah, tunggu 0,6 detik sebelum hasil muncul
        private void Fall()
        {
            // Ganti keadaan jadi jatuh
            State = SkyJumpState.Falling;
            // Matikan asap roket
            _effects.SetTrail(false);
            // Pasang waktu tunggu sebelum kartu hasil
            _timer = FallTime;
            // Bunyikan suara kalah
            Play(_gameOverClip, 0.8f);
        }

        // Logika menampilkan kartu hasil
        private void ShowResult()
        {
            // Ganti keadaan jadi selesai
            State = SkyJumpState.GameOver;
            // Lepas kursor supaya tombol bisa diklik
            CaptureMouse(false);

            // Ambil rekor lama sebelum tertimpa skor baru
            int previousBest = SaveManager.Instance != null ? SaveManager.Instance.GetHighScore(Id) : 0;
            // Kirim hasil ke Nexus
            Report(completed: true);
            // Tampilkan kartu hasil
            _hud.ShowResult(Score, Meters, Crystals, previousBest);
        }

        // Logika mengakhiri ronde sekarang juga
        public void FinishRun()
        {
            // Tampilkan hasil kalau sedang bermain atau jatuh
            if (State == SkyJumpState.Playing || State == SkyJumpState.Falling) ShowResult();
        }

        // Logika tombol Main lagi
        public void Replay()
        {
            // Mulai ronde baru kalau kartu hasil sedang tampil
            if (State == SkyJumpState.GameOver) BeginRun(System.Environment.TickCount, ReplayCountdown);
        }

        // Logika tombol Kembali ke Nexus
        private static void ExitToNexus()
        {
            // Pindah ke Nexus lewat GameManager
            if (GameManager.Instance != null) GameManager.Instance.GoToNexus();
        }

        // Logika mengirim hasil ke Nexus
        private void Report(bool completed)
        {
            // Berhenti kalau hasil sudah pernah dikirim
            if (_reported) return;
            // Tandai hasil sudah dikirim
            _reported = true;

            // Kirim hasil ronde ke Nexus
            EventBus.RaiseGameResult(new GameResult
            {
                // ID game
                gameId = Id,
                // Skor akhir
                score = Score,
                // Game ini tidak punya kondisi menang
                hasWinState = false,
                // Jadi menang selalu tidak
                won = false,
                // Apakah ronde selesai sampai kalah
                completed = completed,
                // Lama bermain
                durationSec = _duration
            });
        }

        // Dipanggil saat masuk game, tidak perlu isi tambahan
        public void OnGameEnter() { }
        // Dipanggil saat dijeda, tidak perlu isi tambahan
        public void OnGamePause() { }

        // Logika lanjut setelah jeda: kunci kursor lagi
        public void OnGameResume()
        {
            // Kunci kursor lagi
            CaptureMouse(true);
            // Abaikan mouse sesaat supaya Nimbo tidak melonjak
            _jumper.MuteDrag();
        }

        // Logika ulang: scene dimuat ulang oleh GameManager
        public void OnGameRestart() { }

        // Logika keluar di tengah permainan: hasilnya tetap dilaporkan
        public void OnGameExit()
        {
            // Lepas kursor
            CaptureMouse(false);
            // Kalau keluar di tengah ronde
            if (State == SkyJumpState.Playing || State == SkyJumpState.Falling)
                // Kirim hasil yang sudah didapat
                Report(completed: State == SkyJumpState.Falling);
        }

        // Logika mengunci atau melepas kursor
        private static void CaptureMouse(bool captured)
        {
            // Kunci kursor di tengah, atau lepaskan
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            // Sembunyikan kursor saat dikunci
            Cursor.visible = !captured;
        }

        // Logika memilih satu suara secara acak supaya tidak monoton
        private static AudioClip Pick(AudioClip[] clips) =>
            clips == null || clips.Length == 0 ? null : clips[Random.Range(0, clips.Length)];

        // Logika memutar suara: lewat AudioManager, atau speaker cadangan kalau tidak ada
        private void Play(AudioClip clip, float volume)
        {
            // Kalau AudioManager ada, putar lewat situ
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(clip, volume);
            // Kalau tidak ada, putar lewat speaker cadangan
            else if (_fallbackSfx != null && clip != null) _fallbackSfx.PlayOneShot(clip, volume * FallbackSfxVolume);
        }
    }
}
