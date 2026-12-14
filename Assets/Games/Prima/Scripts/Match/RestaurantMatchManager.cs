using UnityEngine;
using MultiverseArcade.Core;

namespace MultiverseArcade.Prima
{
    /// <summary>
    /// Mengatur jalannya sesi permainan Restaurant Rush: waktu level, target pendapatan,
    /// kombo pelanggan, jumlah meja aktif, restart level, audio menang/skor, dan pelaporan hasil ke The Nexus.
    /// </summary>
    public class RestaurantMatchManager : MonoBehaviour
    {
        public static RestaurantMatchManager Instance { get; private set; }

        [Header("Level Configuration")]
        [SerializeField] private SO_RestaurantLevel[] _levels;
        [SerializeField] private int _currentLevelIndex = 0;

        [Header("Scene References")]
        [SerializeField] private CustomerSpawner _spawner;
        [SerializeField] private WaiterController _waiter;
        [SerializeField] private WaiterInput _waiterInput;
        [SerializeField] private DiningTable[] _allTables;
        [SerializeField] private RestaurantHUD _hud;

        [Header("Audio")]
        [SerializeField] private AudioClip _levelWinClip;
        [SerializeField] private AudioClip _levelLoseClip;
        [SerializeField] private AudioClip _scoreUpClip;

        private AudioSource _localSfxSource;
        private AudioSource _bgmSource;
        private Vector3 _waiterStartPos;
        private int _currentMoney;
        private int _comboMultiplier = 1;
        private int _customersServed;
        private float _remainingTime;
        private float _elapsedTime;
        private bool _isPlaying;

        public SO_RestaurantLevel CurrentLevel =>
            (_levels != null && _levels.Length > 0)
                ? _levels[Mathf.Clamp(_currentLevelIndex, 0, _levels.Length - 1)]
                : null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Cari BGM AudioSource bawaan pada GameObject ini sebelum menambahkan _localSfxSource
            _bgmSource = GetComponent<AudioSource>();

            _localSfxSource = gameObject.AddComponent<AudioSource>();
            _localSfxSource.playOnAwake = false;
            _localSfxSource.spatialBlend = 0f;
            _localSfxSource.ignoreListenerPause = true;

            if (_waiter != null)
            {
                _waiterStartPos = _waiter.transform.position;
            }
        }

        private void OnEnable()
        {
            CustomerController.OnCustomerPaid += HandleCustomerPaid;
            CustomerController.OnCustomerLeftAngry += HandleCustomerLeftAngry;
        }

        private void OnDisable()
        {
            CustomerController.OnCustomerPaid -= HandleCustomerPaid;
            CustomerController.OnCustomerLeftAngry -= HandleCustomerLeftAngry;
        }

        private void Start()
        {
            if (_waiter != null) _waiterStartPos = _waiter.transform.position;
            StartLevel(_currentLevelIndex);
        }

        private void Update()
        {
            if (!_isPlaying) return;

            _elapsedTime += Time.deltaTime;
            _remainingTime -= Time.deltaTime;

            if (_remainingTime <= 0f)
            {
                _remainingTime = 0f;
                EndLevel();
            }

            if (_hud != null && CurrentLevel != null)
            {
                _hud.UpdateMatchHUD(_currentMoney, CurrentLevel.targetMoney, _remainingTime, _comboMultiplier, CurrentLevel.levelNumber);
            }
        }

        public void SetupManager(SO_RestaurantLevel[] levels, CustomerSpawner spawner, WaiterController waiter,
            WaiterInput waiterInput, DiningTable[] tables, RestaurantHUD hud)
        {
            _levels = levels;
            _spawner = spawner;
            _waiter = waiter;
            _waiterInput = waiterInput;
            _allTables = tables;
            _hud = hud;
        }

        public void SetAudioClips(AudioClip winClip, AudioClip loseClip, AudioClip scoreUpClip)
        {
            _levelWinClip = winClip;
            _levelLoseClip = loseClip;
            _scoreUpClip = scoreUpClip;
        }

        public void StartLevel(int levelIndex)
        {
            // Pastikan waktu berjalan normal kembali saat level dimulai
            Time.timeScale = 1.0f;
            if (_bgmSource != null && !_bgmSource.isPlaying) _bgmSource.UnPause();

            _currentLevelIndex = Mathf.Clamp(levelIndex, 0, (_levels != null && _levels.Length > 0) ? _levels.Length - 1 : 0);
            SO_RestaurantLevel level = CurrentLevel;

            _currentMoney = 0;
            _comboMultiplier = 1;
            _customersServed = 0;
            _elapsedTime = 0f;
            _remainingTime = level != null ? level.levelDuration : 120f;
            _isPlaying = true;

            if (_spawner != null)
            {
                _spawner.SetLevelData(level);
                _spawner.SetSpawningEnabled(true);
            }

            if (_waiter != null)
            {
                _waiter.SetControlEnabled(true);
            }

            if (_waiterInput != null)
            {
                _waiterInput.SetInputEnabled(true);
                _waiterInput.ResetState();
            }

            int activeCount = level != null ? level.activeTableCount : 6;
            if (_allTables != null)
            {
                for (int i = 0; i < _allTables.Length; i++)
                {
                    if (_allTables[i] != null)
                    {
                        _allTables[i].gameObject.SetActive(i < activeCount);
                        _allTables[i].SetTableState(TableState.Empty);
                    }
                }
            }

            if (_hud != null && level != null)
            {
                _hud.HideResultPanel();
                _hud.UpdateMatchHUD(_currentMoney, level.targetMoney, _remainingTime, _comboMultiplier, level.levelNumber);
            }
        }

        /// <summary>
        /// Mengulang level saat ini dari awal (bekerja baik dari Game_Prima langsung maupun dari The Nexus).
        /// </summary>
        public void RestartCurrentLevel()
        {
            Time.timeScale = 1.0f;
            ClearAllCustomers();
            ResetWaiterPosition();
            StartLevel(_currentLevelIndex);
        }

        public void LoadNextLevel()
        {
            Time.timeScale = 1.0f;
            if (_levels != null && _currentLevelIndex + 1 < _levels.Length)
            {
                ClearAllCustomers();
                ResetWaiterPosition();
                StartLevel(_currentLevelIndex + 1);
            }
        }

        private void ClearAllCustomers()
        {
            foreach (CustomerController c in FindObjectsOfType<CustomerController>())
            {
                Destroy(c.gameObject);
            }
        }

        private void ResetWaiterPosition()
        {
            if (_waiter == null) return;
            UnityEngine.AI.NavMeshAgent agent = _waiter.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.isOnNavMesh)
            {
                agent.Warp(_waiterStartPos);
                agent.ResetPath();
            }
            else
            {
                _waiter.transform.position = _waiterStartPos;
            }
        }

        private void HandleCustomerPaid(CustomerController customer, int basePlusTip)
        {
            if (!_isPlaying) return;

            int gained = basePlusTip * _comboMultiplier;
            _currentMoney += gained;
            _customersServed++;
            _comboMultiplier = Mathf.Min(3, _comboMultiplier + 1);

            PlaySFX(_scoreUpClip, 0.9f);

            if (_hud != null && CurrentLevel != null)
            {
                _hud.UpdateMatchHUD(_currentMoney, CurrentLevel.targetMoney, _remainingTime, _comboMultiplier, CurrentLevel.levelNumber);
            }

            if (CurrentLevel != null && _currentMoney >= CurrentLevel.targetMoney)
            {
                EndLevel();
            }
        }

        private void HandleCustomerLeftAngry(CustomerController customer)
        {
            if (!_isPlaying) return;
            _comboMultiplier = 1;
        }

        private void EndLevel()
        {
            _isPlaying = false;

            if (_spawner != null) _spawner.SetSpawningEnabled(false);
            if (_waiter != null) _waiter.SetControlEnabled(false);
            if (_waiterInput != null) _waiterInput.SetInputEnabled(false);

            int target = CurrentLevel != null ? CurrentLevel.targetMoney : 100;
            bool won = _currentMoney >= target;
            bool hasNextLevel = _levels != null && (_currentLevelIndex + 1 < _levels.Length);

            // Putar efek suara hanya ketika menang level
            if (won)
            {
                PlaySFX(_levelWinClip, 1.0f);
            }

            if (RestaurantGameEntry.Instance != null)
            {
                RestaurantGameEntry.Instance.ReportMatchResult(_currentMoney, won, _elapsedTime);
            }

            // Bekukan dunia 3D & jeda BGM di belakang overlay hasil sehingga scene benar-benar berhenti total
            Time.timeScale = 0f;
            if (_bgmSource != null && _bgmSource.isPlaying) _bgmSource.Pause();

            if (_hud != null)
            {
                _hud.ShowResultPanel(won, _currentMoney, target, _customersServed, won && hasNextLevel);
            }
        }

        private void PlaySFX(AudioClip clip, float volume)
        {
            if (clip == null) return;
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX(clip, volume);
            }
            else if (_localSfxSource != null)
            {
                _localSfxSource.PlayOneShot(clip, volume);
            }
        }
    }
}
