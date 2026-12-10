using System;
using System.Collections;
using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Meta;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Sinematik hub (GDD v3.0 bagian 3.2): Portal Dive saat masuk dan Return Sequence saat kembali.
    /// Semua timing memakai waktu unscaled agar tidak terpengaruh timeScale.
    /// </summary>
    public class NexusTransitions : MonoBehaviour
    {
        [SerializeField] private NexusCamera _camera;
        [SerializeField] private WandererController _wanderer;
        [SerializeField] private Image _flash;
        [SerializeField] private Volume _diveVolume;
        [SerializeField] private Transform _coreCrystal;
        [SerializeField] private RewardPanel _rewardPanel;
        [SerializeField] private NexusHUD _hud;
        [SerializeField] private NexusRestoration _restoration;

        [Header("Portal Dive")]
        [SerializeField] private float _diveDuration = 0.8f;
        [SerializeField] private float _divePitch = 0.55f;
        [Tooltip("Lebih jauh dari ini (mis. Quick Jump), Wanderer di-blink dulu ke depan portal agar kamera tidak menembus Core.")]
        [SerializeField] private float _blinkDistance = 4.5f;

        [Header("Return")]
        [SerializeField] private float _throwDuration = 0.55f;
        [SerializeField] private float _throwHeight = 0.7f;
        [SerializeField] private float _coreGlanceSeconds = 2.6f;

        public bool IsPlaying { get; private set; }
        public RewardPanel RewardPanel => _rewardPanel;

        public void Configure(NexusCamera cam, WandererController wanderer, Image flash, Volume diveVolume,
            Transform coreCrystal, RewardPanel rewardPanel, NexusHUD hud, NexusRestoration restoration)
        {
            _restoration = restoration;
            _camera = cam;
            _wanderer = wanderer;
            _flash = flash;
            _diveVolume = diveVolume;
            _coreCrystal = coreCrystal;
            _rewardPanel = rewardPanel;
            _hud = hud;
        }

        private void Awake()
        {
            SetFlash(Color.clear);
            if (_diveVolume != null) _diveVolume.weight = 0f;
        }

        /// <summary>Kamera menukik ke permukaan portal, Wanderer berjalan masuk, layar tenggelam ke warna dimensi.</summary>
        public IEnumerator Dive(Portal portal, Action onComplete)
        {
            IsPlaying = true;
            Color theme = portal.ThemeColor;
            Vector3 surface = portal.SurfaceCenter;
            Vector3 forward = portal.transform.forward; // menghadap Core, keluar dari permukaan

            Vector3 toPortal = portal.SpawnPoint.position - _wanderer.transform.position;
            toPortal.y = 0f;
            if (toPortal.magnitude > _blinkDistance)
            {
                // Blink: layar berkedip warna dimensi, Wanderer & kamera pindah ke depan portal di puncak kedipan.
                NexusSfx.Play(NexusCue.Blink);
                yield return Animate(0.14f, k => SetFlash(WithAlpha(theme, Ease.OutQuad(k) * 0.85f)));
                _wanderer.Teleport(portal.SpawnPoint.position, Quaternion.LookRotation(Flat(-forward)));
                _camera.SnapToTarget(-forward);
                yield return Animate(0.18f, k => SetFlash(WithAlpha(theme, (1f - Ease.OutQuad(k)) * 0.85f)));
            }

            Vector3 camEnd = surface + forward * 0.8f;
            Quaternion camEndRot = Quaternion.LookRotation(-forward);
            Vector3 walkFrom = _wanderer.transform.position;
            Vector3 walkTo = new Vector3(portal.transform.position.x, walkFrom.y, portal.transform.position.z);
            _wanderer.SetScripted(true);
            Quaternion turnFrom = _wanderer.transform.rotation, turnTo = Quaternion.LookRotation(Flat(-forward));
            NexusSfx.Play(NexusCue.PortalDive);

            yield return Animate(_diveDuration, k =>
            {
                _camera.SetOverride(camEnd, camEndRot, Ease.InCubic(k));
                _wanderer.transform.position = Vector3.Lerp(walkFrom, walkTo, Ease.InQuad(Ease.Clamp01Range(k, 0f, 0.75f)));
                _wanderer.transform.rotation = Quaternion.Slerp(turnFrom, turnTo, Ease.OutCubic(Ease.Clamp01Range(k, 0f, 0.3f)));
                // Wanderer "tersedot": mengecil di 30% akhir.
                float shrink = 1f - Ease.InQuad(Ease.Clamp01Range(k, 0.7f, 1f));
                _wanderer.VisualScale = shrink;
                if (_diveVolume != null) _diveVolume.weight = Ease.InQuad(k);
                if (AudioManager.Instance != null) AudioManager.Instance.SetMusicPitch(Mathf.Lerp(1f, _divePitch, k));
                SetFlash(WithAlpha(theme, Mathf.SmoothStep(0f, 1f, Ease.Clamp01Range(k, 0.55f, 1f))));
            });

            onComplete?.Invoke();
            // Scene akan di-unload; IsPlaying sengaja tetap true agar input tidak aktif lagi.
        }

        /// <summary>Layar keluar dari warna dimensi, Wanderer terlempar keluar portal, lalu panel hadiah.</summary>
        public IEnumerator Return(Portal portal, RewardReceipt? receipt, SaveData save, Action onDone)
        {
            IsPlaying = true;
            Color theme = portal.ThemeColor;
            Vector3 forward = portal.transform.forward;
            Vector3 start = new Vector3(portal.transform.position.x, portal.SpawnPoint.position.y, portal.transform.position.z) + forward * 0.3f;
            Vector3 land = portal.SpawnPoint.position;

            _wanderer.SetScripted(true);
            _wanderer.transform.SetPositionAndRotation(start, Quaternion.LookRotation(Flat(forward)));
            _camera.SnapToTarget(-forward);
            SetFlash(WithAlpha(theme, 1f));

            yield return Animate(_throwDuration, k =>
            {
                float e = Ease.OutCubic(k);
                _wanderer.transform.position = Vector3.Lerp(start, land, e) + Vector3.up * Mathf.Sin(k * Mathf.PI) * _throwHeight;
                SetFlash(WithAlpha(theme, 1f - Ease.OutQuad(Mathf.Clamp01(k * 1.1f))));
            });
            SetFlash(Color.clear);
            _wanderer.transform.position = land;
            _wanderer.Squash();
            NexusSfx.Play(NexusCue.ReturnLand);
            _wanderer.SetScripted(false);
            _wanderer.InputLocked = true;

            if (receipt.HasValue && receipt.Value.SigilUpgraded) portal.FlashAccents();
            yield return MaybeGlanceAtCore(save);

            if (receipt.HasValue && _rewardPanel != null)
            {
                var info = GameManager.Instance != null && GameManager.Instance.Registry != null
                    ? GameManager.Instance.Registry.GetGame(receipt.Value.gameId) : null;
                yield return _rewardPanel.Show(receipt.Value, info);
            }
            else if (_hud != null && save != null)
            {
                _hud.SetShards(save.shards);
            }

            _wanderer.InputLocked = false;
            IsPlaying = false;
            onDone?.Invoke();
        }

        // Kenaikan level Restorasi diputar sekali saja: kamera melirik Core yang berdenyut.
        private IEnumerator MaybeGlanceAtCore(SaveData save)
        {
            if (save == null || _coreCrystal == null) yield break;
            int level = RestorationRules.LevelFor(save.TotalSigils());
            if (level <= save.restorationLevelSeen) yield break;

            save.restorationLevelSeen = level;
            if (SaveManager.Instance != null) SaveManager.Instance.Save();

            // Kamera sedang membelakangi Core (menghadap portal), jadi ia berbalik penuh lalu kembali.
            Vector3 toCore = Flat(_coreCrystal.position - _wanderer.transform.position);
            Vector3 eye = _wanderer.transform.position - toCore * 1.5f + Vector3.up * 2.6f;
            Quaternion look = Quaternion.LookRotation(_coreCrystal.position + Vector3.down * 1.2f - eye);
            if (_restoration != null) _restoration.SetLevel(level, instant: false);
            Vector3 baseScale = _coreCrystal.localScale;
            yield return Animate(_coreGlanceSeconds, k =>
            {
                float turn = Mathf.SmoothStep(0f, 1f, Ease.Clamp01Range(k, 0f, 0.25f)) * (1f - Mathf.SmoothStep(0f, 1f, Ease.Clamp01Range(k, 0.75f, 1f)));
                _camera.SetOverride(eye, look, turn);
                float pulse = Mathf.Sin(Ease.Clamp01Range(k, 0.15f, 0.6f) * Mathf.PI) * 0.35f;
                _coreCrystal.localScale = baseScale * (1f + pulse);
            });
            _coreCrystal.localScale = baseScale;
            _camera.ClearOverride();
            if (_hud != null) _hud.ShowToast($"Nexus pulih ke level {level}", 3f);
        }

        private void SetFlash(Color c)
        {
            if (_flash == null) return;
            _flash.color = c;
            _flash.enabled = c.a > 0.001f;
        }

        private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward; }

        private static IEnumerator Animate(float duration, Action<float> step)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                step(Mathf.Clamp01(t / duration));
                yield return null;
            }
            step(1f);
        }
    }
}
