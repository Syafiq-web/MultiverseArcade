using System.Collections.Generic;
using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Visual Restorasi Nexus level 0-4 (GDD v3.0 bagian 4.4):
    /// 0 Fractured: kristal redup, puing melayang acak. 1 Awakening: kristal berpendar.
    /// 2 Stabilizing: puing menyusun cincin orbit, jembatan cahaya ke portal. 3 Resonant: aurora.
    /// 4 Restored: kristal utuh, berputar cepat.
    /// </summary>
    public class NexusRestoration : MonoBehaviour
    {
        [SerializeField] private Renderer _crystal;
        [SerializeField] private Transform _crystalRoot;
        [SerializeField] private Light _coreLight;
        [SerializeField] private Transform[] _debris;
        [SerializeField] private Renderer[] _bridges;
        [SerializeField] private Renderer[] _aurora;
        [SerializeField] private float _transitionSeconds = 1.2f;

        [Header("Cincin orbit puing")]
        [SerializeField] private float _ringRadius = 4.2f;
        [SerializeField] private float _ringHeight = 1.4f;
        [SerializeField] private float _ringSpeed = 10f;

        // Nilai per level, indeks 0..4.
        private static readonly float[] CrystalGlow = { 0.15f, 0.55f, 0.8f, 1.0f, 1.25f };
        private static readonly float[] LightIntensity = { 0.5f, 1.4f, 2.2f, 2.8f, 3.6f };
        private static readonly float[] CrystalScale = { 0.85f, 0.95f, 1f, 1.05f, 1.3f };

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color Gold = new Color(0.91f, 0.78f, 0.48f);

        private readonly List<Vector3> _scattered = new List<Vector3>();
        private MaterialPropertyBlock _mpb;
        private float _from, _to, _t = 1f; // level kontinu agar transisi bisa dianimasikan
        private float _ringAngle;
        private Color[] _auroraBase;

        public int Level { get; private set; }

        public void Configure(Renderer crystal, Transform crystalRoot, Light coreLight, Transform[] debris, Renderer[] bridges, Renderer[] aurora)
        {
            _crystal = crystal;
            _crystalRoot = crystalRoot;
            _coreLight = coreLight;
            _debris = debris;
            _bridges = bridges;
            _aurora = aurora;
        }

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            foreach (var d in _debris) _scattered.Add(d.localPosition);
            _auroraBase = new Color[_aurora.Length];
            for (int i = 0; i < _aurora.Length; i++) _auroraBase[i] = _aurora[i].sharedMaterial.GetColor(BaseColorId);
        }

        public void SetLevel(int level, bool instant)
        {
            level = Mathf.Clamp(level, 0, 4);
            _from = instant ? level : CurrentValue();
            _to = level;
            _t = instant ? 1f : 0f;
            Level = level;
            Apply(CurrentValue());
        }

        private float CurrentValue() => Mathf.Lerp(_from, _to, Ease.OutCubic(Mathf.Clamp01(_t)));

        private void Update()
        {
            if (_t < 1f) _t += Time.unscaledDeltaTime / _transitionSeconds;
            _ringAngle += _ringSpeed * Time.deltaTime;
            Apply(CurrentValue());
        }

        private void Apply(float lv)
        {
            float glow = Sample(CrystalGlow, lv);
            if (_crystal != null)
            {
                _crystal.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionId, Gold * glow);
                _crystal.SetPropertyBlock(_mpb);
            }
            if (_coreLight != null) _coreLight.intensity = Sample(LightIntensity, lv);
            if (_crystalRoot != null) _crystalRoot.localScale = Vector3.one * Sample(CrystalScale, lv);

            // Level 1 -> 2: puing berpindah dari posisi acak ke cincin orbit.
            float order = Mathf.Clamp01(lv - 1f);
            float time = Time.time;
            for (int i = 0; i < _debris.Length; i++)
            {
                float a = (_ringAngle + i * 360f / _debris.Length) * Mathf.Deg2Rad;
                Vector3 ring = new Vector3(Mathf.Cos(a) * _ringRadius, _ringHeight, Mathf.Sin(a) * _ringRadius);
                Vector3 drift = _scattered[i] + Vector3.up * Mathf.Sin(time * 0.6f + i) * 0.25f;
                _debris[i].localPosition = Vector3.Lerp(drift, ring, Ease.OutCubic(order));
                _debris[i].Rotate(13f * Time.deltaTime, 21f * Time.deltaTime, 0f, Space.Self);
            }

            // Jembatan cahaya menyala bertahap mulai level 2.
            float bridge = Mathf.Clamp01(lv - 1f);
            foreach (var b in _bridges)
            {
                if (b == null) continue;
                b.enabled = bridge > 0.01f;
                b.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionId, Gold * (bridge * (1.2f + Mathf.Sin(time * 2f) * 0.2f)));
                b.SetPropertyBlock(_mpb);
            }

            // Aurora memudar masuk mulai level 3, bergoyang pelan.
            float aurora = Mathf.Clamp01(lv - 2f);
            for (int i = 0; i < _aurora.Length; i++)
            {
                var r = _aurora[i];
                r.enabled = aurora > 0.01f;
                Color c = _auroraBase[i];
                c.a *= aurora * (0.75f + Mathf.Sin(time * 0.5f + i * 1.7f) * 0.25f);
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                r.SetPropertyBlock(_mpb);
            }
        }

        private static float Sample(float[] table, float lv)
        {
            int lo = Mathf.Clamp(Mathf.FloorToInt(lv), 0, table.Length - 1);
            int hi = Mathf.Min(lo + 1, table.Length - 1);
            return Mathf.Lerp(table[lo], table[hi], lv - lo);
        }
    }
}
