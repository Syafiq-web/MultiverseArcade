using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Meta;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Alur scene Nexus (GDD v3.0 bagian 3): Title -> jelajah -> portal / kiosk, dan kembali dari game
    /// di depan portal asal. Esc membuka Terminal (Settings, Credits, Keluar).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class NexusFlow : MonoBehaviour
    {
        public static NexusFlow Instance { get; private set; }

        [SerializeField] private WandererController _wanderer;
        [SerializeField] private NexusCamera _camera;
        [SerializeField] private Transform _spawnPad;
        [SerializeField] private Portal[] _portals;
        [SerializeField] private NexusKiosk[] _kiosks;
        [SerializeField] private NexusHUD _hud;
        [SerializeField] private QuickJumpMenu _quickJump;
        [SerializeField] private CanvasGroup _titleGroup;
        [SerializeField] private TerminalUI _terminal;
        [SerializeField] private PrizeCounterUI _prizeCounter;
        [SerializeField] private NexusTransitions _transitions;
        [SerializeField] private NexusRestoration _restoration;
        [SerializeField] private WandererAppearance _appearance;
        [SerializeField] private CosmeticCatalog _catalog;
        [SerializeField] private ScoreBoard[] _scoreBoards;
        [SerializeField] private float _interactRadius = 3f;

        private Portal _nearestPortal;
        private NexusKiosk _nearestKiosk;
        private bool _cursorCaptured;

        public bool InTitle { get; private set; }
        public bool IsEntering { get; private set; }
        /// <summary>Sinematik (Dive/Return/panel hadiah) sedang berjalan; input jelajah nonaktif.</summary>
        public bool IsBusy => IsEntering || (_transitions != null && _transitions.IsPlaying);
        /// <summary>Ada panel yang menutupi jelajah (Quick Jump, Terminal, Prize Counter).</summary>
        public bool PanelOpen => _quickJump.IsOpen || _terminal.IsOpen || _prizeCounter.IsOpen;

        public WandererController Wanderer => _wanderer;
        public Portal[] Portals => _portals;
        public PrizeCounterUI PrizeCounter => _prizeCounter;
        public TerminalUI Terminal => _terminal;
        public WandererAppearance Appearance => _appearance;
        public NexusRestoration Restoration => _restoration;
        public NexusCamera Camera => _camera;
        public ScoreBoard[] ScoreBoards => _scoreBoards;

        public void Configure(WandererController wanderer, NexusCamera cam, Transform spawnPad, Portal[] portals, NexusKiosk[] kiosks,
            NexusHUD hud, QuickJumpMenu quickJump, CanvasGroup titleGroup, TerminalUI terminal, PrizeCounterUI prizeCounter,
            NexusTransitions transitions, NexusRestoration restoration, WandererAppearance appearance, CosmeticCatalog catalog, ScoreBoard[] scoreBoards)
        {
            _wanderer = wanderer;
            _camera = cam;
            _spawnPad = spawnPad;
            _portals = portals;
            _kiosks = kiosks;
            _hud = hud;
            _quickJump = quickJump;
            _titleGroup = titleGroup;
            _terminal = terminal;
            _prizeCounter = prizeCounter;
            _transitions = transitions;
            _restoration = restoration;
            _appearance = appearance;
            _catalog = catalog;
            _scoreBoards = scoreBoards;
        }

        public void DismissRewardPanel()
        {
            if (_transitions != null && _transitions.RewardPanel != null) _transitions.RewardPanel.Dismiss();
        }

        private void Awake()
        {
            // Play ditekan langsung dari scene Nexus: save, musik, dan perpindahan game ada di Bootstrap,
            // jadi masuk lewat sana. SceneLoader belum ada di titik ini, maka SceneManager dipanggil langsung.
            if (GameManager.Instance == null)
            {
                gameObject.SetActive(false);
                SceneManager.LoadScene(SceneNames.Bootstrap);
                return;
            }

            Instance = this;
            InTitle = !GameManager.Instance.HasShownTitle;

            _camera.TitleMode = InTitle;
            _wanderer.InputLocked = InTitle;
            _titleGroup.alpha = InTitle ? 1f : 0f;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            SetCursorCaptured(false);
        }

        private void Start()
        {
            if (InTitle && GameManager.Instance != null) GameManager.Instance.SetState(AppState.Title);

            SaveData save = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            string resonating = ResolveResonance();
            foreach (var p in _portals) p.Refresh(resonating, save);
            foreach (var b in _scoreBoards) b.Refresh(save);

            _quickJump.Bind(_portals, p => EnterPortal(p));
            _prizeCounter.Bind(_catalog, OnCosmeticsChanged);

            RewardReceipt? receipt = MetaProgression.Instance != null ? MetaProgression.Instance.ConsumePendingReceipt() : null;
            Portal origin = InTitle ? null : FindPortal(GameManager.Instance != null ? GameManager.Instance.LastExitedGameId : null);

            InitRestoration(save, returning: origin != null);
            if (save != null && WalletService.GrantEarnedExclusives(save, _catalog))
            {
                SaveManager.Instance.Save();
                _hud.ShowToast("Nexus Warden terbuka di Prize Counter", 4f);
            }
            _appearance.Apply(save, _catalog);

            if (origin != null && _transitions != null)
            {
                // Kembali dari game: Return Sequence menangani posisi, flash, Restorasi, dan panel hadiah.
                StartCoroutine(_transitions.Return(origin, receipt, save, null));
                return;
            }

            _wanderer.Teleport(_spawnPad.position, _spawnPad.rotation);
            if (InTitle) _camera.SnapToTarget();
            else _camera.SnapToTarget(_spawnPad.forward);
            _hud.SetShards(save != null ? save.shards : 0);
        }

        // Kenaikan level yang belum "dilihat" diputar sebagai momen di Return Sequence;
        // selain itu (mis. setelah restart aplikasi) level langsung diterapkan tanpa animasi.
        private void InitRestoration(SaveData save, bool returning)
        {
            if (_restoration == null) return;
            int actual = save != null ? RestorationRules.LevelFor(save.TotalSigils()) : 0;
            int seen = save != null ? save.restorationLevelSeen : 0;
            if (returning)
            {
                _restoration.SetLevel(seen, true);
                return;
            }
            _restoration.SetLevel(actual, true);
            if (save != null && actual > seen)
            {
                save.restorationLevelSeen = actual;
                SaveManager.Instance.Save();
            }
        }

        private void Update()
        {
            if (IsBusy)
            {
                _hud.SetPrompt(null);
                return;
            }

            if (InTitle)
            {
                if (Input.anyKeyDown) DismissTitle();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (PanelOpen) CloseAllPanels();
                else OpenTerminal();
            }
            else if (Input.GetKeyDown(KeyCode.Tab) && !_terminal.IsOpen && !_prizeCounter.IsOpen)
            {
                _quickJump.SetOpen(!_quickJump.IsOpen);
            }

            _wanderer.InputLocked = PanelOpen;
            UpdateNearest();

            if (!PanelOpen && Input.GetKeyDown(KeyCode.E))
            {
                if (_nearestPortal != null) EnterPortal(_nearestPortal);
                else if (_nearestKiosk != null) UseKiosk(_nearestKiosk);
            }
        }

        private void LateUpdate()
        {
            bool exploring = !InTitle && !PanelOpen && !IsBusy;
            _camera.LookEnabled = exploring;
            if (exploring != _cursorCaptured) SetCursorCaptured(exploring);
            // Editor dan Alt+Tab melepas kursor diam-diam; satu klik di layar menangkapnya lagi.
            else if (exploring && Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0)) SetCursorCaptured(true);

            if (_titleGroup != null)
                _titleGroup.alpha = Mathf.MoveTowards(_titleGroup.alpha, InTitle ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);
        }

        private void SetCursorCaptured(bool captured)
        {
            _cursorCaptured = captured;
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }

        public void DismissTitle()
        {
            if (!InTitle) return;
            InTitle = false;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.HasShownTitle = true;
                GameManager.Instance.SetState(AppState.Nexus);
            }
            _camera.TitleMode = false;
            _wanderer.InputLocked = false;
        }

        public void OpenTerminal(TerminalUI.Tab tab = TerminalUI.Tab.Settings)
        {
            CloseAllPanels();
            _terminal.SetOpen(true, tab);
        }

        public void OpenPrizeCounter()
        {
            CloseAllPanels();
            _prizeCounter.SetOpen(true);
        }

        public void CloseAllPanels()
        {
            if (_quickJump.IsOpen) _quickJump.SetOpen(false);
            if (_terminal.IsOpen) _terminal.SetOpen(false);
            if (_prizeCounter.IsOpen) _prizeCounter.SetOpen(false);
        }

        private void UseKiosk(NexusKiosk kiosk)
        {
            if (kiosk.Type == KioskType.PrizeCounter) OpenPrizeCounter();
            else OpenTerminal();
        }

        private void OnCosmeticsChanged()
        {
            SaveData save = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (SaveManager.Instance != null) SaveManager.Instance.Save();
            _appearance.Apply(save, _catalog);
            _hud.SetShards(save != null ? save.shards : 0);
        }

        public bool EnterPortal(string gameId)
        {
            Portal p = FindPortal(gameId);
            return p != null && EnterPortal(p);
        }

        public bool EnterPortal(Portal portal)
        {
            if (IsEntering || portal == null) return false;
            if (!portal.CanEnter)
            {
                _hud.ShowToast($"{portal.Info.displayName} masih tersegel.");
                return false;
            }

            IsEntering = true;
            _wanderer.InputLocked = true;
            CloseAllPanels();
            _hud.SetPrompt(null);

            if (_transitions != null) StartCoroutine(_transitions.Dive(portal, () => LoadGame(portal)));
            else LoadGame(portal);
            return true;
        }

        private static void LoadGame(Portal portal)
        {
            if (GameManager.Instance != null) GameManager.Instance.LoadGame(portal.GameId);
            else SceneManager.LoadScene(portal.Info.sceneName);
        }

        private void UpdateNearest()
        {
            Vector3 pos = Flat(_wanderer.transform.position);

            Portal portal = null;
            float best = float.MaxValue;
            float nearestMusic = float.MaxValue;
            foreach (var p in _portals)
            {
                float d = Vector3.Distance(pos, Flat(p.transform.position));
                p.SetPlayerDistance(d);
                if (p.HasMusic) nearestMusic = Mathf.Min(nearestMusic, d);
                if (d < _interactRadius && d < best) { best = d; portal = p; }
            }

            // Dua lagu bersamaan terdengar sumbang: musik hub mengalah selagi musik portal masuk.
            if (AudioManager.Instance != null)
                AudioManager.Instance.MusicDuck = Mathf.SmoothStep(0.15f, 1f, Mathf.InverseLerp(2.5f, Portal.MusicRadius, nearestMusic));

            NexusKiosk kiosk = null;
            foreach (var k in _kiosks)
            {
                float d = Vector3.Distance(pos, Flat(k.transform.position));
                if (d < k.Radius && d < best) { best = d; kiosk = k; portal = null; }
            }

            _nearestPortal = portal;
            _nearestKiosk = kiosk;
            _camera.SetFramingTarget(portal != null ? portal.transform : null);

            if (PanelOpen) _hud.SetPrompt(null);
            else if (portal != null)
                _hud.SetPrompt(portal.CanEnter
                    ? $"<color=#E8C77A>[E]</color>  Masuk ke {portal.Info.displayName}"
                    : $"{portal.Info.displayName}  <color=#8A8496>Sealed</color>");
            else if (kiosk != null) _hud.SetPrompt($"<color=#E8C77A>[E]</color>  {kiosk.Label}");
            else _hud.SetPrompt(null);
        }

        private Portal FindPortal(string gameId)
        {
            if (string.IsNullOrEmpty(gameId)) return null;
            foreach (var p in _portals)
                if (string.Equals(p.GameId, gameId, System.StringComparison.OrdinalIgnoreCase)) return p;
            return null;
        }

        private string ResolveResonance()
        {
            if (MetaProgression.Instance != null) return MetaProgression.Instance.GetResonatingGameId(System.DateTime.Now.Date);

            // Fallback saat scene dibuka langsung tanpa Bootstrap.
            var ids = new System.Collections.Generic.List<string>();
            foreach (var p in _portals) if (p.Info != null && p.Info.isEnabled) ids.Add(p.Info.id);
            return ResonanceService.Pick(System.DateTime.Now.Date, ids);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
