using MultiverseArcade.Core;
using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    public enum SkyJumpState { Countdown, Playing, Falling, GameOver }

    /// <summary>
    /// Pengatur Lompat Awan: alur ronde, skor, dan laporan hasil ke hub.
    /// Semua komponen dijalankan dari sini dengan urutan tetap: pijakan, Nimbo, kamera.
    /// </summary>
    public class SkyJumpGame : MonoBehaviour, IArcadeGame
    {
        private const string Id = "syafiq";
        private const float FirstCountdown = 3f;
        private const float ReplayCountdown = 1f;
        private const float FallTime = 0.6f;
        // Frame yang tersendat tidak boleh membuat Nimbo melompat jauh dalam satu langkah.
        private const float MaxStep = 1f / 30f;

        [SerializeField] private JumperController _jumper;
        [SerializeField] private PlatformSpawner _spawner;
        [SerializeField] private SkyCamera _camera;
        [SerializeField] private SkyJumpHUD _hud;
        [SerializeField] private SkyEffects _effects;
        [SerializeField] private SkyBackdrop _backdrop;

        [Header("Suara")]
        [SerializeField] private AudioClip[] _bounceClips;
        [SerializeField] private AudioClip _springClip;
        [SerializeField] private AudioClip _vanishClip;
        [SerializeField] private AudioClip _crumbleClip;
        [SerializeField] private AudioClip[] _crystalClips;
        [SerializeField] private AudioClip _countClip;
        [SerializeField] private AudioClip _startClip;
        [SerializeField] private AudioClip _gameOverClip;

        private float _timer;
        private int _countShown;
        private float _bestAltitude;
        private float _duration;
        private string _zone;
        private bool _reported;

        public static SkyJumpGame Instance { get; private set; }

        public string GameId => Id;
        public bool CanPause => State != SkyJumpState.GameOver;
        public SkyJumpState State { get; private set; }
        public int Crystals { get; private set; }
        public int Meters => Mathf.FloorToInt(_bestAltitude);
        public int Score => SkyJumpRules.Score(_bestAltitude, Crystals);
        public JumperController Jumper => _jumper;
        public PlatformSpawner Spawner => _spawner;
        public SkyBackdrop Backdrop => _backdrop;

        public void Configure(JumperController jumper, PlatformSpawner spawner, SkyCamera cam, SkyJumpHUD hud)
        {
            _jumper = jumper;
            _spawner = spawner;
            _camera = cam;
            _hud = hud;
        }

        public void ConfigureEffects(SkyEffects effects, SkyBackdrop backdrop)
        {
            _effects = effects;
            _backdrop = backdrop;
        }

        public void ConfigureAudio(AudioClip[] bounce, AudioClip spring, AudioClip vanish, AudioClip crumble, AudioClip[] crystal,
            AudioClip count, AudioClip start, AudioClip gameOver)
        {
            _crumbleClip = crumble;
            _bounceClips = bounce;
            _springClip = spring;
            _vanishClip = vanish;
            _crystalClips = crystal;
            _countClip = count;
            _startClip = start;
            _gameOverClip = gameOver;
        }

        private void Awake()
        {
            Instance = this;
            _jumper.Bounced += HandleBounced;
            _hud.ReplayClicked += Replay;
            _hud.ExitClicked += ExitToNexus;
        }

        private void Start()
        {
            BeginRun(System.Environment.TickCount, FirstCountdown);
            if (GameManager.Instance != null) GameManager.Instance.RegisterArcadeGame(this);
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.UnregisterArcadeGame(this);
            if (Instance == this) Instance = null;
        }

        public void BeginRun(int seed, float countdown)
        {
            State = SkyJumpState.Countdown;
            _timer = countdown;
            _countShown = 0;
            _bestAltitude = 0f;
            _duration = 0f;
            Crystals = 0;
            _reported = false;
            _zone = SkyJumpRules.ZoneName(0f);

            _camera.ResetView();
            _spawner.ResetRun(seed, _camera.Top);
            _jumper.ResetTo(Vector3.zero);
            _hud.ResetRun();
            _effects.Clear();
            _backdrop.ResetRun();
            _hud.ShowHint("Geser mouse atau tekan A / D");
            CaptureMouse(true);
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, MaxStep);
            if (dt <= 0f) return;

            _spawner.Tick(dt, _camera.Bottom, _camera.Top);
            switch (State)
            {
                case SkyJumpState.Countdown:
                    TickCountdown(dt);
                    break;
                case SkyJumpState.Playing:
                    TickPlaying(dt);
                    break;
                case SkyJumpState.Falling:
                    _jumper.Tick(dt, null);
                    _timer -= dt;
                    if (_timer <= 0f) ShowResult();
                    break;
                case SkyJumpState.GameOver:
                    if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) Replay();
                    break;
            }
        }

        private void TickCountdown(float dt)
        {
            _jumper.TickIdle(dt);
            int count = Mathf.CeilToInt(_timer);
            if (count != _countShown && count > 0)
            {
                _countShown = count;
                _hud.ShowMessage($"Siap {count}", 1.1f);
                Play(_countClip, 0.7f);
            }
            _timer -= dt;
            if (_timer > 0f) return;

            State = SkyJumpState.Playing;
            _hud.ShowMessage("Lompat!");
            Play(_startClip, 0.7f);
            _jumper.Launch();
        }

        private void TickPlaying(float dt)
        {
            _duration += dt;
            _jumper.Tick(dt, _spawner);
            _effects.SetTrail(_jumper.InRocket);
            _bestAltitude = Mathf.Max(_bestAltitude, _jumper.Altitude);

            // Titik ambil di tengah badan, bukan di telapak kaki.
            Vector3 body = _jumper.transform.position + Vector3.up * 0.5f;
            while (_spawner.TryCollect(body, !_jumper.InRocket, out PickupKind kind)) Collect(kind);

            _camera.Follow(_jumper.Altitude, dt);
            _hud.SetProgress(Score, Meters, Crystals);

            string zone = SkyJumpRules.ZoneName(_bestAltitude);
            if (zone != _zone)
            {
                _zone = zone;
                _hud.ShowMessage(zone);
            }
            if (_jumper.Altitude < _camera.Bottom - 1f) Fall();
        }

        private void Collect(PickupKind kind)
        {
            if (kind == PickupKind.Crystal)
            {
                Crystals++;
                _hud.ShowBonus(SkyJumpRules.CrystalPoints);
                _effects.Crystal(_jumper.transform.position + Vector3.up * 0.5f);
                Play(Pick(_crystalClips), 0.8f);
                return;
            }
            _jumper.StartRocket();
            _spawner.PlanRescue(_jumper.Altitude + SkyJumpRules.RocketHeight);
            _hud.ShowBonusText("Roket!");
            Play(_springClip, 1f);
        }

        private void HandleBounced(Platform platform)
        {
            _effects.Land(_jumper.transform.position, platform.Kind);
            if (platform.Kind == PlatformKind.Spring) Play(_springClip, 0.9f);
            else Play(Pick(_bounceClips), 0.6f);
            // Pijakan rapuh: suara remuk ditambah desis hilangnya, senada dengan serpihan yang jatuh.
            if (platform.Kind == PlatformKind.Vanishing)
            {
                Play(_crumbleClip, 0.55f);
                Play(_vanishClip, 0.35f);
            }
        }

        private void Fall()
        {
            State = SkyJumpState.Falling;
            _effects.SetTrail(false);
            _timer = FallTime;
            Play(_gameOverClip, 0.8f);
        }

        private void ShowResult()
        {
            State = SkyJumpState.GameOver;
            CaptureMouse(false);
            // Dibaca sebelum melapor: hub langsung menimpa skor terbaik saat menerima hasil.
            int previousBest = SaveManager.Instance != null ? SaveManager.Instance.GetHighScore(Id) : 0;
            Report(completed: true);
            _hud.ShowResult(Score, Meters, Crystals, previousBest);
        }

        /// <summary>Akhiri ronde sekarang juga. Aman dipanggil berulang.</summary>
        public void FinishRun()
        {
            if (State == SkyJumpState.Playing || State == SkyJumpState.Falling) ShowResult();
        }

        public void Replay()
        {
            if (State == SkyJumpState.GameOver) BeginRun(System.Environment.TickCount, ReplayCountdown);
        }

        private static void ExitToNexus()
        {
            if (GameManager.Instance != null) GameManager.Instance.GoToNexus();
        }

        private void Report(bool completed)
        {
            if (_reported) return;
            _reported = true;
            EventBus.RaiseGameResult(new GameResult
            {
                gameId = Id,
                score = Score,
                hasWinState = false,
                won = false,
                completed = completed,
                durationSec = _duration
            });
        }

        public void OnGameEnter() { }
        public void OnGamePause() { }
        // GameManager menampilkan kursor saat jeda dan saat lanjut; di sini dikunci lagi untuk kontrol geser.
        public void OnGameResume()
        {
            CaptureMouse(true);
            _jumper.MuteDrag();
        }

        // GameManager memuat ulang scene setelah ini; OnGameExit yang melaporkan ronde yang ditinggalkan.
        public void OnGameRestart() { }

        public void OnGameExit()
        {
            CaptureMouse(false);
            // Sudah jatuh berarti ronde selesai, walau pemain keluar sebelum layar hasil muncul.
            if (State == SkyJumpState.Playing || State == SkyJumpState.Falling)
                Report(completed: State == SkyJumpState.Falling);
        }

        private static void CaptureMouse(bool captured)
        {
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }

        private static AudioClip Pick(AudioClip[] clips) =>
            clips == null || clips.Length == 0 ? null : clips[Random.Range(0, clips.Length)];

        private static void Play(AudioClip clip, float volume)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(clip, volume);
        }
    }
}
