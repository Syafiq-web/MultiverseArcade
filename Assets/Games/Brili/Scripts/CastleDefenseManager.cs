using System.Collections;
using TMPro;
using UnityEngine;
using MultiverseArcade.Core;

namespace MultiverseArcade.Brili
{
    /// <summary>
    /// Pengelola utama Tempest Defense (Tahap 1: Wave awal, koin, Castle HP, skor, dan HUD).
    /// </summary>
    // FLOW UTAMA GAME: Mengatur alur permainan Tempest Defense dari Wave 1 sampai Menang/Kalah.
    // - CREATE: Memunculkan musuh tiap wave lewat Coroutine (SpawnWave -> Instantiate) dan melapor hasil (EventBus.RaiseGameResult).
    // - READ  : Membaca pilihan menara aktif (Standar/Cepat), cek koin cukup (TrySpendCoins), dan cek sisa musuh di akhir Wave 5.
    // - UPDATE: Memperbarui Koin, Castle HP, Skor, Wave, teks HUD, dan panel EndGamePanel (Menang/Kalah).
    // - DELETE: Saat ResetMatchInPlace() (Coba Lagi mandiri), menghapus seluruh musuh, menara, dan peluru lama di scene.
    public class CastleDefenseManager : MonoBehaviour
    {
        public static CastleDefenseManager Instance { get; private set; }

        [Header("Aturan Dasar")]
        [SerializeField] private int startingCoins = 100;
        [SerializeField] private int maxCastleHp = 10;
        [SerializeField] private int totalWaves = 5;

        [Header("Referensi Jalur & Prefab")]
        [SerializeField] private Transform[] waypoints;
        [SerializeField] private GameObject enemyNormalPrefab;
        [SerializeField] private GameObject enemyFastPrefab;
        [SerializeField] private GameObject enemyTankPrefab;
        [SerializeField] private int waveOneEnemyCount = 5;
        [SerializeField] private float spawnInterval = 1.6f;

        [Header("HUD")]
        [SerializeField] private TMP_Text coinsText;
        [SerializeField] private TMP_Text hpText;
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text waveText;
        [SerializeField] private TMP_Text statusText;

        [Header("Panel Selesai (Menang / Kalah)")]
        [SerializeField] private GameObject endGamePanel;
        [SerializeField] private TMP_Text endGameTitleText;
        [SerializeField] private TMP_Text endGameScoreText;

        [Header("Menara (Standar & Cepat)")]
        [SerializeField] private GameObject standardTowerPrefab;
        [SerializeField] private GameObject fastTowerPrefab;
        [SerializeField] private int standardTowerCost = 50;
        [SerializeField] private int fastTowerCost = 80;
        [SerializeField] private TMP_Text selectedTowerText;

        private bool _useFastTower;

        public int Coins { get; private set; }
        public int CastleHp { get; private set; }
        public int Score { get; private set; }
        public int CurrentWave { get; private set; }
        public bool IsGameOver { get; private set; }

        private float _matchStartTime;
        private bool _hasStarted;
        private bool _resultReported;
        private Coroutine _waveCoroutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        // Memulai sesi permainan baru: reset koin, HP kastil, skor, HUD, lalu jalankan Coroutine Wave
        public void StartDefense()
        {
            if (_hasStarted) return;
            _hasStarted = true;

            Coins = startingCoins;
            CastleHp = maxCastleHp;
            Score = 0;
            CurrentWave = 0;
            IsGameOver = false;
            _resultReported = false;
            _matchStartTime = Time.time;

            if (statusText != null) statusText.text = string.Empty;
            if (endGamePanel != null) endGamePanel.SetActive(false);
            UpdateHUD();
            UpdateSelectedTowerUI();

            _waveCoroutine = StartCoroutine(RunAllWavesRoutine());
        }

        // Memotong koin saat pemain membangun menara; mengembalikan false jika koin kurang
        public bool TrySpendCoins(int amount)
        {
            if (IsGameOver || Coins < amount) return false;
            Coins -= amount;
            UpdateHUD();
            return true;
        }

        public void SelectStandardTower()
        {
            _useFastTower = false;
            UpdateSelectedTowerUI();
        }

        public void SelectFastTower()
        {
            _useFastTower = true;
            UpdateSelectedTowerUI();
        }

        public GameObject GetSelectedTowerPrefab(out int cost)
        {
            cost = _useFastTower ? fastTowerCost : standardTowerCost;
            return _useFastTower ? fastTowerPrefab : standardTowerPrefab;
        }

        private void UpdateSelectedTowerUI()
        {
            if (selectedTowerText == null) return;
            selectedTowerText.text = _useFastTower
                ? $"Menara: Cepat ({fastTowerCost} Koin)"
                : $"Menara: Standar ({standardTowerCost} Koin)";
        }

        // Memberikan hadiah koin & skor setiap kali musuh berhasil dihancurkan
        public void OnEnemyEliminated(int coinReward, int scoreReward)
        {
            if (IsGameOver) return;
            Coins += coinReward;
            Score += scoreReward;
            UpdateHUD();
        }

        // Mengurangi HP kastil saat musuh lolos; jika HP habis (<= 0), permainan berakhir kalah
        public void DamageCastle(int damage)
        {
            if (IsGameOver) return;

            CastleHp = Mathf.Max(0, CastleHp - damage);
            UpdateHUD();

            if (CastleHp <= 0)
            {
                EndMatch(false);
            }
        }

        public void ReportAbandonedMatch()
        {
            if (!_hasStarted || _resultReported) return;
            ReportResult(false, false);
        }

        // Mengatur urutan 5 Wave bertahap (Normal -> Fast -> Tank) lalu cek kondisi Menang
        private IEnumerator RunAllWavesRoutine()
        {
            // Wave 1: 5 Normal
            yield return StartCoroutine(SpawnWave(1, 5, 0, 0));
            // Wave 2: 5 Normal, 3 Fast
            yield return StartCoroutine(SpawnWave(2, 5, 3, 0));
            // Wave 3: 4 Normal, 4 Fast, 2 Tank
            yield return StartCoroutine(SpawnWave(3, 4, 4, 2));
            // Wave 4: 4 Normal, 6 Fast, 3 Tank
            yield return StartCoroutine(SpawnWave(4, 4, 6, 3));
            // Wave 5: 5 Normal, 6 Fast, 5 Tank
            yield return StartCoroutine(SpawnWave(5, 5, 6, 5));

            // Tunggu sampai semua musuh Wave 5 habis
            yield return new WaitUntil(() => FindObjectsOfType<EnemyWaypoint>().Length == 0);

            if (!IsGameOver && CastleHp > 0)
            {
                EndMatch(true);
            }
        }

        // Menampilkan pengumuman wave di tengah layar lalu memunculkan musuh satu per satu sesuai jeda
        private IEnumerator SpawnWave(int waveNumber, int normalCount, int fastCount, int tankCount)
        {
            if (IsGameOver) yield break;
            CurrentWave = waveNumber;
            UpdateHUD();

            if (statusText != null)
            {
                statusText.text = waveNumber == totalWaves
                    ? $"WAVE {waveNumber} - TERAKHIR!"
                    : $"WAVE {waveNumber} DIMULAI!";
            }

            yield return new WaitForSeconds(2.0f);

            if (statusText != null && !IsGameOver)
            {
                statusText.text = string.Empty;
            }

            for (int i = 0; i < normalCount; i++)
            {
                if (IsGameOver) yield break;
                SpawnEnemy(enemyNormalPrefab);
                yield return new WaitForSeconds(spawnInterval);
            }
            for (int i = 0; i < fastCount; i++)
            {
                if (IsGameOver) yield break;
                SpawnEnemy(enemyFastPrefab);
                yield return new WaitForSeconds(spawnInterval * 0.8f);
            }
            for (int i = 0; i < tankCount; i++)
            {
                if (IsGameOver) yield break;
                SpawnEnemy(enemyTankPrefab);
                yield return new WaitForSeconds(spawnInterval * 1.2f);
            }
        }

        private void SpawnEnemy(GameObject prefab)
        {
            if (prefab == null || waypoints == null || waypoints.Length == 0) return;

            GameObject enemyObj = Instantiate(prefab, waypoints[0].position, Quaternion.identity);
            EnemyWaypoint enemy = enemyObj.GetComponent<EnemyWaypoint>();
            if (enemy != null)
            {
                enemy.Setup(waypoints);
            }
        }

        // Mengakhiri match (Menang/Kalah), membekukan waktu, memunculkan EndGamePanel, dan melapor ke Hub
        private void EndMatch(bool won)
        {
            if (IsGameOver) return;
            IsGameOver = true;

            if (_waveCoroutine != null)
            {
                StopCoroutine(_waveCoroutine);
            }

            Time.timeScale = 0.0f;
            SetPauseOverlayActive(false);

            string title = won ? "MENANG!" : "KALAH - Castle Hancur";
            if (endGamePanel != null)
            {
                if (statusText != null) statusText.text = string.Empty;
                if (endGameTitleText != null) endGameTitleText.text = title;
                if (endGameScoreText != null) endGameScoreText.text = $"Skor Akhir: {Score}";
                endGamePanel.SetActive(true);
            }
            else if (statusText != null)
            {
                statusText.text = title;
            }

            ReportResult(won, true);
        }

        // Mengulang permainan: lewat SceneLoader jika dari Hub, atau reset objek langsung jika tes mandiri
        public void RestartGame()
        {
            Time.timeScale = 1.0f;
            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.RestartCurrentScene();
                return;
            }

            // Fallback saat diuji langsung dari Game_Brili.unity tanpa Bootstrap
            ResetMatchInPlace();
        }

        // Kembali ke Nexus (Main Menu kelompok) lewat GameManager/SceneLoader/GameOverlayUI
        public void GoToMainMenu()
        {
            Time.timeScale = 1.0f;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.GoToNexus();
                return;
            }

            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.LoadScene(SceneNames.Nexus);
                return;
            }

            var overlay = FindObjectOfType<MultiverseArcade.UI.GameOverlayUI>();
            if (overlay != null)
            {
                overlay.OnMainMenuClicked();
            }
        }

        private void ResetMatchInPlace()
        {
            foreach (EnemyWaypoint enemy in FindObjectsOfType<EnemyWaypoint>())
            {
                Destroy(enemy.gameObject);
            }
            foreach (TowerTurret tower in FindObjectsOfType<TowerTurret>())
            {
                Destroy(tower.gameObject);
            }
            foreach (ProjectileBullet bullet in FindObjectsOfType<ProjectileBullet>())
            {
                Destroy(bullet.gameObject);
            }
            foreach (BuildSpot spot in FindObjectsOfType<BuildSpot>())
            {
                spot.ResetSpot();
            }

            SetPauseOverlayActive(true);
            _hasStarted = false;
            StartDefense();
        }

        private void SetPauseOverlayActive(bool active)
        {
            GameObject overlay = GameObject.Find("GameOverlayCanvas");
            if (overlay == null) return;

            Transform pauseBtn = overlay.transform.Find("Btn_Pause");
            if (pauseBtn != null) pauseBtn.gameObject.SetActive(active);

            Transform pausePanel = overlay.transform.Find("PausePanel");
            if (pausePanel != null && !active) pausePanel.gameObject.SetActive(false);
        }

        // Mengirim hasil match tepat satu kali ke EventBus global untuk dihitung hadiahnya oleh Hub
        private void ReportResult(bool won, bool completed)
        {
            if (_resultReported) return;
            _resultReported = true;

            EventBus.RaiseGameResult(new GameResult
            {
                gameId = "brili",
                score = Score,
                hasWinState = true,
                won = won,
                completed = completed,
                durationSec = Mathf.Max(0f, Time.time - _matchStartTime)
            });
        }

        private void UpdateHUD()
        {
            if (coinsText != null) coinsText.text = $"Koin: {Coins}";
            if (hpText != null) hpText.text = $"Castle HP: {CastleHp}";
            if (scoreText != null) scoreText.text = $"Skor: {Score}";
            if (waveText != null) waveText.text = $"Wave: {CurrentWave}/{totalWaves}";
        }
    }
}
