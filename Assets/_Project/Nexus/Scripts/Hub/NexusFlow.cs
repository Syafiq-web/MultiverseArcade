using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Meta;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Alur scene Nexus (GDD v3.0 bagian 3): Title -> jelajah -> masuk portal, dan kembali dari game
    /// di depan portal asal. Menu Esc sementara (Lanjut/Keluar) sampai Terminal hadir di M4.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class NexusFlow : MonoBehaviour
    {
        public static NexusFlow Instance { get; private set; }

        [SerializeField] private WandererController _wanderer;
        [SerializeField] private NexusCamera _camera;
        [SerializeField] private Transform _spawnPad;
        [SerializeField] private Portal[] _portals;
        [SerializeField] private NexusHUD _hud;
        [SerializeField] private QuickJumpMenu _quickJump;
        [SerializeField] private CanvasGroup _titleGroup;
        [SerializeField] private CanvasGroup _escMenu;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _quitButton;
        [SerializeField] private float _interactRadius = 3f;

        // Saat scene Nexus dibuka langsung di Editor (tanpa Bootstrap), title tetap tampil sekali.
        private static bool s_titleShownWithoutManager;

        private Portal _nearest;
        private bool _escOpen;

        public bool InTitle { get; private set; }
        public bool IsEntering { get; private set; }
        public WandererController Wanderer => _wanderer;
        public Portal[] Portals => _portals;

        public void Configure(WandererController wanderer, NexusCamera cam, Transform spawnPad, Portal[] portals,
            NexusHUD hud, QuickJumpMenu quickJump, CanvasGroup titleGroup, CanvasGroup escMenu, Button resume, Button quit)
        {
            _wanderer = wanderer;
            _camera = cam;
            _spawnPad = spawnPad;
            _portals = portals;
            _hud = hud;
            _quickJump = quickJump;
            _titleGroup = titleGroup;
            _escMenu = escMenu;
            _resumeButton = resume;
            _quitButton = quit;
        }

        private void Awake()
        {
            Instance = this;
            var gm = GameManager.Instance;
            InTitle = gm != null ? !gm.HasShownTitle : !s_titleShownWithoutManager;

            _camera.TitleMode = InTitle;
            _wanderer.InputLocked = InTitle;
            _titleGroup.alpha = InTitle ? 1f : 0f;
            SetEscMenu(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (InTitle && GameManager.Instance != null) GameManager.Instance.SetState(AppState.Title);

            SaveData save = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            string resonating = ResolveResonance();
            foreach (var p in _portals) p.Refresh(resonating, save);

            PlaceWanderer();
            _camera.SnapToTarget();

            _quickJump.Bind(_portals, p => EnterPortal(p));
            _resumeButton.onClick.AddListener(() => SetEscMenu(false));
            _quitButton.onClick.AddListener(Quit);

            ShowPendingReward(save);
        }

        private void Update()
        {
            if (IsEntering) return;

            if (InTitle)
            {
                if (Input.anyKeyDown) DismissTitle();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_quickJump.IsOpen) _quickJump.SetOpen(false);
                else SetEscMenu(!_escOpen);
            }

            if (!_escOpen && Input.GetKeyDown(KeyCode.Tab)) _quickJump.SetOpen(!_quickJump.IsOpen);

            _wanderer.InputLocked = _escOpen || _quickJump.IsOpen;
            UpdateNearestPortal();

            if (_nearest != null && !_wanderer.InputLocked && Input.GetKeyDown(KeyCode.E))
                EnterPortal(_nearest);
        }

        private void LateUpdate()
        {
            if (_titleGroup != null)
                _titleGroup.alpha = Mathf.MoveTowards(_titleGroup.alpha, InTitle ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);
        }

        public void DismissTitle()
        {
            if (!InTitle) return;
            InTitle = false;
            s_titleShownWithoutManager = true;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.HasShownTitle = true;
                GameManager.Instance.SetState(AppState.Nexus);
            }
            _camera.TitleMode = false;
            _wanderer.InputLocked = false;
        }

        public bool EnterPortal(string gameId)
        {
            foreach (var p in _portals)
                if (string.Equals(p.GameId, gameId, System.StringComparison.OrdinalIgnoreCase)) return EnterPortal(p);
            return false;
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
            _quickJump.SetOpen(false);
            _hud.SetPrompt(null);

            // M3 menambahkan Portal Dive (push-in kamera + distorsi) sebelum loading.
            if (GameManager.Instance != null) GameManager.Instance.LoadGame(portal.GameId);
            else SceneManager.LoadScene(portal.Info.sceneName);
            return true;
        }

        private void UpdateNearestPortal()
        {
            Portal nearest = null;
            float best = float.MaxValue;
            Vector3 pos = _wanderer.transform.position;

            foreach (var p in _portals)
            {
                float d = Vector3.Distance(Flat(pos), Flat(p.transform.position));
                p.SetPlayerDistance(d);
                if (d < _interactRadius && d < best) { best = d; nearest = p; }
            }

            _nearest = nearest;
            _camera.SetFramingTarget(nearest != null ? nearest.transform : null);

            if (nearest == null || _wanderer.InputLocked) _hud.SetPrompt(null);
            else if (nearest.CanEnter) _hud.SetPrompt($"<color=#E8C77A>[E]</color>  Masuk ke {nearest.Info.displayName}");
            else _hud.SetPrompt($"{nearest.Info.displayName}  <color=#8A8496>Sealed</color>");
        }

        private void PlaceWanderer()
        {
            Transform spawn = _spawnPad;
            string returning = GameManager.Instance != null ? GameManager.Instance.LastExitedGameId : null;
            if (!InTitle && !string.IsNullOrEmpty(returning))
                foreach (var p in _portals)
                    if (string.Equals(p.GameId, returning, System.StringComparison.OrdinalIgnoreCase)) { spawn = p.SpawnPoint; break; }

            _wanderer.Teleport(spawn.position, spawn.rotation);
        }

        private string ResolveResonance()
        {
            if (MetaProgression.Instance != null) return MetaProgression.Instance.GetResonatingGameId(System.DateTime.Now.Date);

            // Fallback saat scene dibuka langsung tanpa Bootstrap.
            var ids = new System.Collections.Generic.List<string>();
            foreach (var p in _portals) if (p.Info != null && p.Info.isEnabled) ids.Add(p.Info.id);
            return ResonanceService.Pick(System.DateTime.Now.Date, ids);
        }

        private void ShowPendingReward(SaveData save)
        {
            int shards = save != null ? save.shards : 0;
            RewardReceipt? receipt = MetaProgression.Instance != null ? MetaProgression.Instance.ConsumePendingReceipt() : null;

            if (receipt == null)
            {
                _hud.SetShards(shards);
                return;
            }

            // Panel hadiah penuh datang di M3; M2 cukup toast + hitungan naik.
            var r = receipt.Value;
            _hud.SetShards(r.shardsAfter, r.shardsBefore);
            string sigil = r.SigilUpgraded ? $"   Sigil naik ke tier {r.sigilAfter}" : "";
            string reso = r.breakdown.resonanceApplied ? "   (Resonansi x2)" : "";
            _hud.ShowToast(r.breakdown.earlyQuit ? "Keluar terlalu cepat: tidak ada Shards."
                : $"+{r.breakdown.total} Shards{reso}{sigil}", 4f);
        }

        private void SetEscMenu(bool open)
        {
            _escOpen = open;
            if (_escMenu == null) return;
            _escMenu.alpha = open ? 1f : 0f;
            _escMenu.interactable = open;
            _escMenu.blocksRaycasts = open;
        }

        private void Quit()
        {
            if (GameManager.Instance != null) GameManager.Instance.QuitApplication();
            else Application.Quit();
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
