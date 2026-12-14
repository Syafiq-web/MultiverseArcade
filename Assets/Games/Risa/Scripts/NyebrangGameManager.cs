using System.Collections.Generic;
using MultiverseArcade.Core;
using UnityEngine;

namespace MultiverseArcade.Risa
{
    /// <summary>
    /// Inti permainan Nyebrang: pemain menyeberangi empat lajur jalan, menghindari mobil,
    /// mengambil koin, dan menambah skor tiap kali sampai di trotoar seberang.
    /// Skor-only (tanpa kondisi menang) supaya hasilnya cocok dengan papan Sigil Nexus.
    /// </summary>
    public class NyebrangGameManager : MonoBehaviour
    {
        public enum GameState
        {
            Ready,
            Playing,
            GameOver
        }

        public const string GameId = "risa";
        private const int ScoreCoin = 10;
        private const int ScoreCrossing = 50;

        [Header("Referensi scene")]
        [SerializeField] private Transform _player;
        [SerializeField] private NyebrangHud _hud;
        [SerializeField] private Transform _carsRoot;
        [SerializeField] private Transform _coinsRoot;
        [SerializeField] private Material[] _carBodyMaterials;
        [SerializeField] private Material _wheelMaterial;
        [SerializeField] private Material _glassMaterial;
        [SerializeField] private Material _coinMaterial;

        [Header("Aturan main")]
        [SerializeField] private float _cellSize = 2f;
        [SerializeField] private int _laneCount = 4;
        [SerializeField] private int _carsPerLane = 3;
        [SerializeField] private float _playerStartZ = -2f;
        [SerializeField] private float _goalZ = 8f;
        [SerializeField] private float _minX = -10f;
        [SerializeField] private float _maxX = 10f;
        [SerializeField] private float _carWrapX = 14f;
        [SerializeField] private float _stepDuration = 0.13f;
        [SerializeField] private int _startingLives = 3;
        [SerializeField] private int _coinCount = 4;

        public GameState State { get; private set; } = GameState.Ready;
        public int Score { get; private set; }
        public int Lives { get; private set; }
        public int Crossings { get; private set; }
        public int Level => 1 + Crossings / 3;
        public bool IsRunning => State == GameState.Playing && !_paused;

        /// <summary>Naik 12% per penyeberangan, maksimal dua kali kecepatan awal.</summary>
        public float SpeedFactor => 1f + Mathf.Min(Crossings * 0.12f, 1f);

        private readonly List<NyebrangCar> _cars = new List<NyebrangCar>();
        private readonly List<Transform> _coins = new List<Transform>();
        private readonly List<Renderer> _playerRenderers = new List<Renderer>();

        private Vector3 _gridPosition;
        private Vector3 _stepFrom;
        private Vector3 _stepTo;
        private float _stepElapsed;
        private bool _stepping;

        private bool _paused;
        private float _invulnerableUntil;
        private float _messageUntil;
        private float _runStartedAt;
        private bool _reported;

        private void Awake()
        {
            if (_player == null)
            {
                var found = GameObject.Find("Pemain");
                if (found != null) _player = found.transform;
            }

            if (_hud == null) _hud = FindObjectOfType<NyebrangHud>();
            if (_carsRoot == null) _carsRoot = transform;
            if (_coinsRoot == null) _coinsRoot = transform;

            if (_player != null) _player.GetComponentsInChildren(true, _playerRenderers);

            BuildTraffic();
            BuildCoins();

            State = GameState.Ready;
            _hud?.HideGameOver();
            _hud?.SetMessage(string.Empty);
        }

        private void Start()
        {
            // Bila scene dibuka tanpa Bootstrap, RisaGameEntry tetap memanggil StartGame.
            // Guard ini hanya jaring aman kalau entri tidak ada di scene.
            if (State == GameState.Ready && FindObjectOfType<RisaGameEntry>() == null)
            {
                StartGame();
            }
        }

        public void StartGame()
        {
            ResetRun();
            State = GameState.Playing;
            _paused = false;
            _runStartedAt = Time.unscaledTime;
            _hud?.HideGameOver();
            FlashMessage("Ayo menyeberang!", 1.5f);
        }

        public void RestartGame()
        {
            StartGame();
        }

        public void SetPaused(bool paused)
        {
            _paused = paused;
        }

        public void HandleExit()
        {
            State = GameState.Ready;
            _paused = false;
            SetPlayerVisible(true);
        }

        private void ResetRun()
        {
            Score = 0;
            Lives = _startingLives;
            Crossings = 0;
            _reported = false;
            _invulnerableUntil = 0f;
            _stepping = false;
            _gridPosition = new Vector3(0f, 0f, _playerStartZ);

            if (_player != null)
            {
                _player.position = _gridPosition;
            }

            SetPlayerVisible(true);
            RespawnAllCoins();
            ScatterCars();

            _hud?.SetScore(Score);
            _hud?.SetLives(Lives);
            _hud?.SetLevel(Level);
            _hud?.SetHint("WASD / Panah: jalan    Esc: jeda");
        }

        private void Update()
        {
            AnimateCoins();

            if (_paused) return;

            BlinkPlayerIfInvulnerable();

            if (State == GameState.Playing)
            {
                HandleInput();
                UpdateStep();
                CheckCoinPickup();
                CheckCarCollision();
                TickMessage();
            }
            else if (State == GameState.GameOver)
            {
                if (Input.GetKeyDown(KeyCode.R)) StartGame();
            }
        }

        private void HandleInput()
        {
            if (_stepping) return;

            Vector3 direction = Vector3.zero;
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) direction = Vector3.forward;
            else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) direction = Vector3.back;
            else if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) direction = Vector3.left;
            else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) direction = Vector3.right;

            if (direction == Vector3.zero) return;

            Vector3 target = _gridPosition + direction * _cellSize;
            target.x = Mathf.Clamp(target.x, _minX, _maxX);
            target.z = Mathf.Clamp(target.z, _playerStartZ, _goalZ);

            if (target == _gridPosition) return;

            _stepFrom = _player != null ? _player.position : _gridPosition;
            _stepTo = target;
            _stepElapsed = 0f;
            _stepping = true;
        }

        private void UpdateStep()
        {
            if (!_stepping || _player == null) return;

            _stepElapsed += Time.deltaTime;
            float t = _stepDuration <= 0f ? 1f : Mathf.Clamp01(_stepElapsed / _stepDuration);
            float eased = t * t * (3f - 2f * t);

            _player.position = Vector3.LerpUnclamped(_stepFrom, _stepTo, eased);

            if (t < 1f) return;

            _stepping = false;
            _player.position = _stepTo;
            _gridPosition = _stepTo;

            if (_gridPosition.z >= _goalZ - 0.01f)
            {
                CrossRoad();
            }
        }

        private void CrossRoad()
        {
            Crossings++;
            Score += ScoreCrossing;
            _hud?.SetScore(Score);
            _hud?.SetLevel(Level);
            FlashMessage("Nyebrang! +50", 1.2f);

            _stepping = false;
            _gridPosition = new Vector3(0f, 0f, _playerStartZ);
            if (_player != null) _player.position = _gridPosition;
            RespawnAllCoins();
        }

        private void CheckCarCollision()
        {
            if (_player == null || Time.time < _invulnerableUntil) return;

            Vector3 p = _player.position;
            for (int i = 0; i < _cars.Count; i++)
            {
                var car = _cars[i];
                if (car == null) continue;

                Vector3 c = car.transform.position;
                if (Mathf.Abs(c.x - p.x) < 0.95f && Mathf.Abs(c.z - p.z) < 0.55f)
                {
                    TakeHit();
                    return;
                }
            }
        }

        /// <summary>Dipakai juga oleh smoke test untuk memastikan alur nyawa berjalan.</summary>
        public void TakeHit()
        {
            if (State != GameState.Playing) return;

            Lives--;
            _hud?.SetLives(Mathf.Max(0, Lives));

            if (Lives <= 0)
            {
                EndGame();
                return;
            }

            _invulnerableUntil = Time.time + 1.4f;
            FlashMessage("TERTABRAK! -1 nyawa", 1.4f);

            _stepping = false;
            _gridPosition = new Vector3(0f, 0f, _playerStartZ);
            if (_player != null) _player.position = _gridPosition;
        }

        private void EndGame()
        {
            State = GameState.GameOver;
            SetPlayerVisible(true);
            _hud?.SetMessage(string.Empty);
            ReportResult();

            int best = Score;
            if (SaveManager.Instance != null)
            {
                best = SaveManager.Instance.GetHighScore(GameId);
            }

            _hud?.ShowGameOver(Score, best);
        }

        private void ReportResult()
        {
            if (_reported) return;
            _reported = true;

            float duration = Mathf.Max(0f, Time.unscaledTime - _runStartedAt);
            EventBus.RaiseGameResult(new GameResult
            {
                gameId = GameId,
                score = Score,
                hasWinState = false,
                won = false,
                completed = true,
                durationSec = duration
            });
        }

        private void FlashMessage(string message, float duration)
        {
            _hud?.SetMessage(message);
            _messageUntil = Time.time + duration;
        }

        private void TickMessage()
        {
            if (_messageUntil > 0f && Time.time >= _messageUntil)
            {
                _messageUntil = 0f;
                _hud?.SetMessage(string.Empty);
            }
        }

        private void CheckCoinPickup()
        {
            if (_player == null) return;

            Vector3 p = _player.position;
            for (int i = 0; i < _coins.Count; i++)
            {
                var coin = _coins[i];
                if (coin == null || !coin.gameObject.activeSelf) continue;

                Vector3 c = coin.position;
                float dx = c.x - p.x;
                float dz = c.z - p.z;
                if (dx * dx + dz * dz > 0.7f * 0.7f) continue;

                Score += ScoreCoin;
                _hud?.SetScore(Score);
                FlashMessage("+10", 0.6f);
                MoveCoinToRandomCell(coin);
            }
        }

        private void BuildTraffic()
        {
            _cars.Clear();
            if (_carsRoot == null) _carsRoot = transform;

            for (int lane = 0; lane < _laneCount; lane++)
            {
                float laneZ = lane * _cellSize;
                float direction = lane % 2 == 0 ? 1f : -1f;
                float spacing = (_carWrapX * 2f) / Mathf.Max(1, _carsPerLane);

                for (int k = 0; k < _carsPerLane; k++)
                {
                    float x = -_carWrapX + spacing * k + lane * 1.4f;
                    // Jangan pernah menaruh mobil tepat di jalur awal pemain (x = 0).
                    if (Mathf.Abs(x) < 3f) x += 4f;
                    var car = CreateCar(lane, k, new Vector3(x, 0f, laneZ));
                    float baseSpeed = 3.1f + lane * 0.35f;
                    car.Configure(this, baseSpeed * (0.85f + k * 0.1f), direction, -_carWrapX, _carWrapX);
                    _cars.Add(car);
                }
            }
        }

        private NyebrangCar CreateCar(int lane, int index, Vector3 position)
        {
            var root = new GameObject($"Mobil_L{lane + 1}_{index + 1}");
            root.transform.SetParent(_carsRoot, false);
            root.transform.position = position;

            Material body = null;
            if (_carBodyMaterials != null && _carBodyMaterials.Length > 0)
            {
                body = _carBodyMaterials[(lane + index) % _carBodyMaterials.Length];
            }

            Part(root.transform, PrimitiveType.Cube, "Bodi", new Vector3(0f, 0.62f, 0f),
                new Vector3(1.75f, 0.52f, 0.98f), body);
            Part(root.transform, PrimitiveType.Cube, "Kabin", new Vector3(-0.1f, 1.02f, 0f),
                new Vector3(0.95f, 0.38f, 0.84f), _glassMaterial);
            Part(root.transform, PrimitiveType.Cube, "Lampu", new Vector3(0.88f, 0.62f, 0f),
                new Vector3(0.06f, 0.18f, 0.7f), _coinMaterial);

            var wheelScale = new Vector3(0.44f, 0.13f, 0.44f);
            Part(root.transform, PrimitiveType.Cylinder, "Roda_1", new Vector3(-0.55f, 0.22f, 0.44f), wheelScale, _wheelMaterial);
            Part(root.transform, PrimitiveType.Cylinder, "Roda_2", new Vector3(-0.55f, 0.22f, -0.44f), wheelScale, _wheelMaterial);
            Part(root.transform, PrimitiveType.Cylinder, "Roda_3", new Vector3(0.55f, 0.22f, 0.44f), wheelScale, _wheelMaterial);
            Part(root.transform, PrimitiveType.Cylinder, "Roda_4", new Vector3(0.55f, 0.22f, -0.44f), wheelScale, _wheelMaterial);
            foreach (var wheel in root.GetComponentsInChildren<Transform>())
            {
                if (!wheel.name.StartsWith("Roda")) continue;
                wheel.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            return root.AddComponent<NyebrangCar>();
        }

        private void BuildCoins()
        {
            _coins.Clear();
            for (int i = 0; i < _coinCount; i++)
            {
                var coin = new GameObject($"Koin_{i + 1}");
                coin.transform.SetParent(_coinsRoot, false);

                var disc = Part(coin.transform, PrimitiveType.Cylinder, "Cakram",
                    Vector3.zero, new Vector3(0.34f, 0.05f, 0.34f), _coinMaterial);
                // Cylinder default menghadap sumbu Y; dimiringkan supaya tampak seperti koin berdiri.
                disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                MoveCoinToRandomCell(coin.transform);
                _coins.Add(coin.transform);
            }
        }

        private void RespawnAllCoins()
        {
            foreach (var coin in _coins)
            {
                if (coin != null) MoveCoinToRandomCell(coin);
            }
        }

        private void MoveCoinToRandomCell(Transform coin)
        {
            int xSteps = Mathf.Max(1, Mathf.RoundToInt((_maxX - _minX) / _cellSize));
            int zSteps = Mathf.Max(1, Mathf.RoundToInt((_goalZ - _playerStartZ) / _cellSize));

            Vector3 candidate;
            int guard = 0;
            do
            {
                int xi = Random.Range(0, xSteps + 1);
                int zi = Random.Range(0, zSteps + 1);
                candidate = new Vector3(_minX + xi * _cellSize, 0.5f, _playerStartZ + zi * _cellSize);
                guard++;
            }
            while (guard < 12 && Vector3.Distance(candidate, _gridPosition) < 1.5f);

            coin.position = candidate;
        }

        private void ScatterCars()
        {
            foreach (var car in _cars)
            {
                if (car == null) continue;
                var p = car.transform.position;
                p.x = Random.Range(-_carWrapX, _carWrapX);
                car.transform.position = p;
            }
        }

        private void AnimateCoins()
        {
            for (int i = 0; i < _coins.Count; i++)
            {
                var coin = _coins[i];
                if (coin == null) continue;
                coin.rotation = Quaternion.Euler(0f, Time.time * 160f + i * 47f, 0f);
            }
        }

        private void BlinkPlayerIfInvulnerable()
        {
            if (Time.time >= _invulnerableUntil)
            {
                SetPlayerVisible(true);
                return;
            }

            bool visible = Mathf.FloorToInt(Time.time * 12f) % 2 == 0;
            SetPlayerVisible(visible);
        }

        private void SetPlayerVisible(bool visible)
        {
            for (int i = 0; i < _playerRenderers.Count; i++)
            {
                if (_playerRenderers[i] != null) _playerRenderers[i].enabled = visible;
            }
        }

        private static GameObject Part(Transform parent, PrimitiveType type, string name,
            Vector3 localPosition, Vector3 localScale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;

            var collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            var renderer = go.GetComponent<Renderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;

            return go;
        }
    }
}
