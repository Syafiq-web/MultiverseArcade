using MultiverseArcade.Core;
using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // Istilah dasar Unity dan C# yang dipakai di game ini.
    // MonoBehaviour  : kelas dasar skrip Unity. Skrip yang mewarisinya bisa ditempel ke objek di scene.
    // Awake / Start  : dipanggil Unity sekali saat objek mulai hidup (Awake dulu, lalu Start).
    // Update         : dipanggil Unity SETIAP FRAME, sekitar 60 kali per detik. Di sinilah game "berjalan".
    // dt (deltaTime) : lama satu frame dalam detik (sekitar 0,016). Semua gerak dikali dt supaya
    //                  kecepatannya sama di laptop cepat maupun lambat.
    // [SerializeField]: variabel private yang tetap disimpan di scene. Diisi oleh builder (SkyJumpBuilder).
    // const          : angka tetap yang tidak berubah selama game berjalan.
    // enum           : daftar pilihan bernama, misalnya jenis pijakan Normal / Moving / Spring / Vanishing.
    // event / Action : "pengumuman". Satu skrip mengumumkan sesuatu terjadi (misal Nimbo memantul),
    //                  skrip lain yang berlangganan (+=) ikut menjalankan fungsinya.
    // Mathf.Lerp(a, b, t)     : nilai di antara a dan b. t = 0 hasilnya a, t = 1 hasilnya b, t = 0,5 di tengah.
    // Mathf.InverseLerp(a,b,v): kebalikannya. Seberapa jauh v berada di antara a dan b, hasilnya 0..1.

    // Alur permainan (state machine): empat keadaan.
    // Game ini selalu berada di SATU dari empat keadaan, dan Update hanya menjalankan logika keadaan itu:
    //   Countdown -> Nimbo diam di pijakan awal, tulisan "Siap 3, 2, 1".
    //   Playing   -> permainan berjalan: Nimbo bergerak, pijakan dibuat, kamera naik.
    //   Falling   -> Nimbo sudah jatuh keluar layar, ditunggu 0,6 detik supaya jatuhnya terlihat.
    //   GameOver  -> kartu hasil tampil, menunggu pemain menekan Main lagi.
    // Kenapa pakai state machine: tiap keadaan punya aturan sendiri, jadi tidak ada if-else bertumpuk
    // dan tidak mungkin, misalnya, skor bertambah saat layar hasil sedang tampil.
    public enum SkyJumpState { Countdown, Playing, Falling, GameOver }

    // Peran SkyJumpGame (otak permainan).
    // Skrip ini adalah "otak" Lompat Awan. Ia tidak menggerakkan apa pun sendiri, tapi menyuruh
    // skrip lain bekerja dengan urutan tetap di setiap frame:
    //   1. PlatformSpawner : siapkan pijakan di atas layar     
    //   2. JumperController: gerakkan Nimbo dan cek mendarat     (lihat JumperController.cs)
    //   3. SkyCamera       : naikkan kamera                      (lihat SkyCamera.cs)
    //   4. SkyJumpHUD      : perbarui skor di layar              (lihat SkyJumpHUD.cs)
    // Ia juga mengatur skor, suara, dan melapor hasil ke hub Nexus.
    // IArcadeGame = "kontrak" dari tim: semua game wajib punya fungsi yang sama (GameId, OnGamePause,
    // OnGameExit, dst.) supaya hub bisa menjeda dan menutup game mana pun dengan cara yang sama.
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
        [Tooltip("Hanya dipakai saat scene dijalankan langsung tanpa Bootstrap; lewat Nexus musik diputar GameManager dari GameInfo.")]
        [SerializeField] private AudioClip _musicClip;

        // Speaker cadangan saat AudioManager tidak ada (Play ditekan langsung dari scene ini).
        private AudioSource _fallbackSfx;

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

        // Configure: siapa yang mengisi referensi.
        // Fungsi Configure tidak dipanggil saat bermain. Yang memanggilnya adalah SkyJumpBuilder
        // (Scripts/Editor/SkyJumpBuilder.cs) ketika membangun scene, untuk menyambungkan skrip ini dengan
        // Nimbo, spawner, kamera, HUD, efek, dan klip suara. Hasilnya tersimpan di scene lewat [SerializeField].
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

        public void ConfigureMusic(AudioClip music) => _musicClip = music;

        // Berlangganan event.
        // "+=" artinya berlangganan pengumuman. Contoh: setiap kali Nimbo memantul, JumperController
        // mengumumkan event Bounced, lalu fungsi HandleBounced di sini ikut jalan (memutar suara + partikel).
        // Cara ini membuat JumperController tidak perlu tahu soal suara atau partikel sama sekali.
        private void Awake()
        {
            Instance = this;
            _jumper.Bounced += HandleBounced;
            _hud.ReplayClicked += Replay;
            _hud.ExitClicked += ExitToNexus;
        }

        // Mulai game dan mendaftar ke hub.
        // System.Environment.TickCount dipakai sebagai "seed" (bibit angka acak). Seed berbeda menghasilkan
        // susunan pijakan berbeda, jadi setiap main levelnya baru. Test otomatis memakai seed tetap (11, 22, 33)
        // supaya hasilnya bisa diulang persis.
        // RegisterArcadeGame memberi tahu GameManager (hub) bahwa game ini sedang aktif, supaya tombol Esc
        // bisa membuka menu jeda.
        private void Start()
        {
            BeginRun(System.Environment.TickCount, FirstCountdown);
            if (GameManager.Instance != null) GameManager.Instance.RegisterArcadeGame(this);
            if (AudioManager.Instance == null) StartFallbackAudio();
        }

        // Suara cadangan.
        // Semua suara biasanya lewat AudioManager milik Bootstrap. Kalau scene ini dibuka dari folder Assets
        // lalu Play ditekan langsung, Bootstrap tidak pernah dimuat sehingga AudioManager tidak ada dan game
        // jadi sunyi. Di situ game memasang speaker sendiri dengan volume bawaan yang sama (master 0,8,
        // musik 0,7, efek 0,9), supaya terdengar sama seperti saat masuk lewat portal Nexus.
        private const float FallbackMusicVolume = 0.8f * 0.7f;
        private const float FallbackSfxVolume = 0.8f * 0.9f;

        private void StartFallbackAudio()
        {
            _fallbackSfx = gameObject.AddComponent<AudioSource>();
            _fallbackSfx.playOnAwake = false;
            if (_musicClip == null) return;
            var music = gameObject.AddComponent<AudioSource>();
            music.clip = _musicClip;
            music.loop = true;
            music.volume = FallbackMusicVolume;
            music.Play();
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.UnregisterArcadeGame(this);
            if (Instance == this) Instance = null;
        }

        // Mulai satu ronde.
        // Mengembalikan semua ke kondisi awal: skor 0, kamera di bawah, Nimbo di pijakan awal (0,0,0),
        // pijakan lama dibersihkan lalu disusun ulang dengan seed baru, partikel dan latar dibersihkan.
        // Dipakai saat game pertama dibuka (hitung mundur 3 detik) dan saat Main lagi (1 detik).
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

        // Game loop: yang terjadi di setiap frame.
        // Update dipanggil Unity sekitar 60 kali per detik. Setiap kali:
        //   1. Hitung dt (lama frame), dibatasi maksimal 1/30 detik. Kalau laptop sempat macet,
        //      Nimbo tidak "teleport" jauh dalam satu frame dan tidak menembus pijakan.
        //   2. Spawner selalu jalan: menambah pijakan di atas layar, membuang yang sudah lewat di bawah.
        //   3. Sisanya tergantung state (lihat alur permainan di atas):
        //      Countdown -> TickCountdown, Playing -> TickPlaying, Falling -> tunggu, GameOver -> tunggu tombol.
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

        // Hitung mundur sebelum mulai.
        // _timer berkurang dt setiap frame. CeilToInt membulatkan ke atas (2,4 detik -> "Siap 3").
        // Tulisan dan suara hanya diganti saat angkanya berubah, bukan setiap frame.
        // Saat _timer habis: state pindah ke Playing dan Nimbo diberi lompatan pertama (Launch).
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

        // Logika utama saat bermain.
        // Urutannya setiap frame:
        //   1. Gerakkan Nimbo (gravitasi, kontrol, cek mendarat).
        //   2. Catat ketinggian tertinggi. Skor memakai rekor tinggi, jadi jatuh sedikit tidak mengurangi skor.
        //   3. Cek apakah badan Nimbo menyentuh kristal atau roket (TryCollect).
        //   4. Kamera mengikuti Nimbo naik, lalu angka skor di layar diperbarui.
        //   5. Kalau masuk zona baru (Petang, Malam, dst.), tampilkan namanya.
        //   6. Kalau Nimbo lebih dari 1 m di bawah tepi bawah layar -> Fall() (kalah).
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

        // Mengambil kristal atau roket.
        // Kristal : jumlah kristal +1 (skor +25), tampilkan "+25" di samping skor, partikel kilau, suara.
        // Roket   : Nimbo terbang naik 100 m. Spawner disuruh menyiapkan pijakan selebar layar di titik
        //           akhir roket (PlanRescue), supaya setelah roket habis Nimbo pasti mendarat dengan aman.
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

        // Reaksi saat Nimbo mendarat dan memantul.
        // Fungsi ini dipanggil lewat event Bounced dari JumperController. Isinya hanya "rasa":
        // partikel debu sewarna pijakan dan suara sesuai jenis pijakan (pegas, biasa, atau rapuh).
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

        // Kalah.
        // Nimbo jatuh keluar layar. State pindah ke Falling dan ditunggu 0,6 detik (FallTime) sebelum
        // kartu hasil muncul, supaya pemain sempat melihat Nimbo jatuh, bukan langsung dipotong.
        private void Fall()
        {
            State = SkyJumpState.Falling;
            _effects.SetTrail(false);
            _timer = FallTime;
            Play(_gameOverClip, 0.8f);
        }

        // Menampilkan hasil.
        // Kursor mouse dilepas lagi supaya pemain bisa mengklik tombol.
        // Skor terbaik lama dibaca DULU, baru hasil dilaporkan, karena hub langsung menimpa rekor saat
        // menerima hasil. Dengan begitu tulisan "Rekor baru!" hanya muncul kalau rekor lama benar-benar kalah.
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

        // Melapor hasil ke hub Nexus.
        // Satu-satunya jalur game ke hub: EventBus.RaiseGameResult. Hub (Nexus) yang menerima lalu
        // mengurus sisanya: menyimpan skor terbaik, papan 5 besar, Shards, dan Sigil.
        // _reported menjaga agar satu ronde hanya dilaporkan sekali, walau fungsi ini terpanggil dua kali.
        // hasWinState = false karena Lompat Awan tidak punya menang/kalah, hanya skor.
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

        // Fungsi kontrak IArcadeGame (jeda, lanjut, keluar).
        // Fungsi-fungsi On... dipanggil oleh GameManager (hub), bukan oleh game ini:
        //   OnGamePause   -> saat Esc ditekan. Waktu game dihentikan oleh GameManager, jadi di sini kosong.
        //   OnGameResume  -> saat lanjut. Kursor dikunci lagi dan gerakan mouse palsu diabaikan sesaat.
        //   OnGameRestart -> saat Ulang. Scene dimuat ulang oleh GameManager.
        //   OnGameExit    -> saat kembali ke Nexus. Kalau ronde masih jalan, hasilnya tetap dilaporkan.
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

        // Kursor dikunci saat bermain.
        // Saat bermain kursor dikunci di tengah dan disembunyikan, supaya geseran mouse bisa dibaca terus
        // tanpa kursor keluar jendela. Saat kartu hasil atau menu jeda, kursor dilepas lagi.
        private static void CaptureMouse(bool captured)
        {
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }

        private static AudioClip Pick(AudioClip[] clips) =>
            clips == null || clips.Length == 0 ? null : clips[Random.Range(0, clips.Length)];

        private void Play(AudioClip clip, float volume)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(clip, volume);
            else if (_fallbackSfx != null && clip != null) _fallbackSfx.PlayOneShot(clip, volume * FallbackSfxVolume);
        }
    }
}
