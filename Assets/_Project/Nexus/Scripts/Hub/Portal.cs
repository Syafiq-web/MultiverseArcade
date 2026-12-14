using System.Collections.Generic;
using MultiverseArcade.Core;
using TMPro;
using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    public enum PortalState { Sealed, Open, Resonating }

    /// <summary>
    /// Satu portal dimensi = satu game (GDD v3.0 bagian 2.2).
    /// Visual greybox digerakkan lewat MaterialPropertyBlock agar tidak menggandakan material.
    /// </summary>
    public class Portal : MonoBehaviour
    {
        public static readonly List<Portal> All = new List<Portal>();

        [SerializeField] private GameInfo _info;
        [SerializeField] private Renderer _surface;
        [SerializeField] private Renderer[] _accents;
        [SerializeField] private Transform _ring;
        [SerializeField] private Transform _spawnPoint;
        [SerializeField] private CanvasGroup _preview;
        [SerializeField] private TextMeshProUGUI _title;
        [SerializeField] private TextMeshProUGUI _details;

        /// <summary>Jarak musik portal mulai terdengar.</summary>
        public const float MusicRadius = 7f;

        [Header("Feel")]
        [SerializeField] private float _previewRadius = 3f;
        [SerializeField] private float _ringSpinSpeed = 40f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
        private static readonly Color SealedColor = new Color(0.16f, 0.15f, 0.2f);

        private MaterialPropertyBlock _mpb;
        private ParticleSystem _particles;
        private AudioSource _audio;
        private SettingsScaledAudio _scaledAudio;
        private AudioClip _sealedClip;
        private float _previewAlpha;
        private float _pulse;
        private float _flash; // 1 -> 0: kilatan aksen saat Sigil baru menyala
        private float _scrollOffset;

        /// <summary>Titik tengah permukaan portal (target kamera Portal Dive).</summary>
        public Vector3 SurfaceCenter => _surface != null ? _surface.transform.position : transform.position + Vector3.up * 2f;
        public Color ThemeColor => _info != null ? _info.themeColor : Color.white;

        /// <summary>Kilatkan bingkai portal (Sigil baru, GDD v3.0 bagian 3.2 langkah 6).</summary>
        public void FlashAccents() => _flash = 1f;

        public GameInfo Info => _info;
        public string GameId => _info != null ? _info.id : string.Empty;
        public PortalState State { get; private set; } = PortalState.Sealed;
        public bool CanEnter => State != PortalState.Sealed;
        public bool HasMusic => CanEnter && _info != null && _info.musicStem != null;
        public Transform SpawnPoint => _spawnPoint != null ? _spawnPoint : transform;
        public float PreviewRadius => _previewRadius;

        /// <summary>Dipakai NexusBuilder; runtime cukup membaca field serialized.</summary>
        public void Configure(GameInfo info, Renderer surface, Renderer[] accents, Transform ring, Transform spawnPoint,
            CanvasGroup preview, TextMeshProUGUI title, TextMeshProUGUI details)
        {
            _info = info;
            _surface = surface;
            _accents = accents;
            _ring = ring;
            _spawnPoint = spawnPoint;
            _preview = preview;
            _title = title;
            _details = details;
        }

        private void Awake()
        {
            _particles = GetComponentInChildren<ParticleSystem>();
            _audio = GetComponentInChildren<AudioSource>();
            _scaledAudio = GetComponentInChildren<SettingsScaledAudio>();
            if (_audio != null) _sealedClip = _audio.clip;
        }

#if UNITY_EDITOR
        // Warna portal dipasang saat runtime; tanpa ini semua portal kelabu di Scene view sebelum Play.
        private void OnValidate()
        {
            if (Application.isPlaying || _info == null) return;
            State = _info.isEnabled ? PortalState.Open : PortalState.Sealed;
            ApplyColor(1f);
        }
#endif

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public void Refresh(string resonatingGameId, SaveData save)
        {
            if (_info == null || !_info.isEnabled) State = PortalState.Sealed;
            else State = string.Equals(resonatingGameId, _info.id, System.StringComparison.OrdinalIgnoreCase)
                ? PortalState.Resonating : PortalState.Open;

            if (_ring != null) _ring.gameObject.SetActive(State == PortalState.Resonating);
            if (_particles != null)
            {
                if (State == PortalState.Sealed)
                {
                    _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                else
                {
                    var main = _particles.main;
                    main.startColor = ThemeColor;
                    _particles.Play(true);
                }
            }
            RefreshAudio();
            ApplyColor(1f);
            WriteLabels(save);
        }

        private void RefreshAudio()
        {
            if (_audio == null) return;

            AudioClip targetClip = null;
            float targetVol = 0f;
            float targetMaxDist = MusicRadius;

            if (State == PortalState.Sealed)
            {
                targetClip = _sealedClip;
                targetVol = 0.25f;
                targetMaxDist = 5f;
            }
            else if (_info != null && _info.musicStem != null)
            {
                targetClip = _info.musicStem;
                targetVol = 0.4f; // lagu game dimaster lebih keras dari musik hub
                targetMaxDist = MusicRadius;
            }

            _audio.maxDistance = targetMaxDist;
            if (_scaledAudio != null) _scaledAudio.SetBaseVolume(targetVol);
            else _audio.volume = targetVol;

            if (targetClip == null)
            {
                _audio.Stop();
                _audio.clip = null;
            }
            else if (_audio.clip != targetClip || !_audio.isPlaying)
            {
                _audio.clip = targetClip;
                _audio.Play();
            }
        }

        /// <summary>Dipanggil Wanderer tiap frame: jarak ke pemain untuk fade panel preview.</summary>
        public void SetPlayerDistance(float distance)
        {
            float target = distance <= _previewRadius ? 1f : 0f;
            _previewAlpha = Mathf.MoveTowards(_previewAlpha, target, Time.deltaTime * 6f);
        }

        private void Update()
        {
            if (_preview != null)
            {
                _preview.alpha = _previewAlpha;
                // Panel world-space selalu menghadap kamera agar terbaca dari sudut mana pun.
                var cam = Camera.main;
                if (cam != null) _preview.transform.rotation = Quaternion.LookRotation(_preview.transform.position - cam.transform.position);
            }

            if (State == PortalState.Sealed) return;

            // Ring adalah cakram yang diputar 90 derajat; sumbu normalnya adalah local Y.
            if (_ring != null) _ring.Rotate(0f, _ringSpinSpeed * Time.deltaTime, 0f, Space.Self);

            // Permukaan "bernapas"; Resonating berdenyut lebih kuat dan lebih cepat.
            float speed = State == PortalState.Resonating ? 3.2f : 1.6f;
            float depth = State == PortalState.Resonating ? 0.45f : 0.2f;
            _pulse += Time.deltaTime * speed;
            _flash = Mathf.MoveTowards(_flash, 0f, Time.deltaTime * 0.8f);
            float scrollSpeed = State == PortalState.Resonating ? 0.18f : 0.08f;
            _scrollOffset = (_scrollOffset + scrollSpeed * Time.deltaTime) % 1f;
            ApplyColor(1f + Mathf.Sin(_pulse) * depth + _flash * 4f);
        }

        private void ApplyColor(float intensity)
        {
            _mpb ??= new MaterialPropertyBlock();
            // Portal tersegel tetap gelap, tetapi warna dimensinya masih samar terlihat.
            bool isSealed = State == PortalState.Sealed || _info == null;
            Color baseColor = isSealed ? Color.Lerp(SealedColor, ThemeColor, 0.3f) : _info.themeColor;
            Color emission = baseColor * (isSealed ? 0.28f : 1.4f * intensity);

            if (_surface != null)
            {
                _surface.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, baseColor);
                _mpb.SetColor(EmissionId, emission);
                _mpb.SetVector(BaseMapStId, new Vector4(1f, 1f, 0f, _scrollOffset));
                _surface.SetPropertyBlock(_mpb);
            }

            if (_accents == null) return;
            foreach (var r in _accents)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionId, baseColor * (isSealed ? 0.35f : 0.8f + _flash * 5f));
                r.SetPropertyBlock(_mpb);
            }
        }

        private void WriteLabels(SaveData save)
        {
            if (_info == null) return;
            if (_title != null) _title.text = _info.displayName;
            if (_details == null) return;

            if (State == PortalState.Sealed)
            {
                string owner = string.IsNullOrEmpty(_info.ownerName) ? "" : $"{_info.ownerName}\n";
                _details.text = $"{owner}<color=#8A8496>Sealed</color>";
                return;
            }

            int sigil = save != null ? save.GetSigilTier(_info.id) : 0;
            int best = save != null ? FindHighScore(save, _info.id) : 0;
            string label = string.IsNullOrEmpty(_info.scoreLabel) ? "Score" : _info.scoreLabel;
            string resonance = State == PortalState.Resonating ? "\n<color=#E8C77A>Resonating  x2 Shards</color>" : "";
            _details.text = $"{_info.genre}\nSigil {SigilGlyphs(sigil)}   Best {label}: {best}{resonance}\n<color=#E8C77A>[E]</color> Masuk";
        }

        // Teks biasa: font TMP bawaan tidak menjamin glyph simbol seperti belah ketupat.
        private static readonly string[] TierNames = { "Bronze", "Silver", "Gold" };
        private static string SigilGlyphs(int tier) => tier <= 0
            ? "<color=#8A8496>belum ada</color>"
            : $"<color=#E8C77A>{TierNames[Mathf.Clamp(tier, 1, 3) - 1]}</color> ({tier}/3)";

        private static int FindHighScore(SaveData save, string gameId)
        {
            if (save.highScores == null) return 0;
            var e = save.highScores.Find(h => string.Equals(h.gameId, gameId, System.StringComparison.OrdinalIgnoreCase));
            return e != null ? e.highScore : 0;
        }
    }
}
