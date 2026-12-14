using System.Collections.Generic;
using MultiverseArcade.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Layar loading "terowongan dimensi" (GDD v3.0 bagian 3.2 langkah 4). Dipasang di overlay loading global
    /// (Bootstrap). Cincin muncul dari tengah dan membesar makin cepat ke arah layar, diwarnai dimensi tujuan,
    /// sehingga flash Portal Dive menyambung mulus ke loading.
    /// </summary>
    public class DimensionTunnel : MonoBehaviour
    {
        [SerializeField] private Image _background;
        [SerializeField] private RectTransform _ringRoot;
        [SerializeField] private Image _progressFill;
        [SerializeField] private float _spawnInterval = 0.09f;
        [SerializeField] private float _ringLifetime = 0.9f;

        private static readonly Color Dark = new Color(0.043f, 0.035f, 0.07f, 1f);
        private static readonly Color NexusGold = new Color(0.91f, 0.78f, 0.48f, 1f);
        private static Sprite s_ringSprite;

        private readonly List<(RectTransform rt, Image img, float age)> _rings = new List<(RectTransform, Image, float)>();
        private readonly Stack<(RectTransform rt, Image img)> _pool = new Stack<(RectTransform, Image)>();
        private Color _theme;
        private float _spawnTimer;
        private float _elapsed;

        public void Configure(Image background, RectTransform ringRoot, Image progressFill)
        {
            _background = background;
            _ringRoot = ringRoot;
            _progressFill = progressFill;
        }

        private void OnEnable()
        {
            _theme = ResolveTheme();
            _elapsed = 0f;
            _spawnTimer = 0f;
            if (_progressFill != null) _progressFill.color = _theme;
        }

        private void OnDisable()
        {
            foreach (var r in _rings) Recycle(r.rt, r.img);
            _rings.Clear();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _elapsed += dt;

            // Mulai dari warna penuh flash Portal Dive, lalu tenggelam ke gelap dengan sisa warna dimensi.
            if (_background != null)
                _background.color = Color.Lerp(_theme, Color.Lerp(Dark, _theme, 0.08f), Ease.OutQuad(Mathf.Clamp01(_elapsed / 0.4f)));

            _spawnTimer -= dt;
            if (_spawnTimer <= 0f)
            {
                _spawnTimer = _spawnInterval;
                Spawn();
            }

            for (int i = _rings.Count - 1; i >= 0; i--)
            {
                var (rt, img, age) = _rings[i];
                age += dt;
                float k = age / _ringLifetime;
                if (k >= 1f)
                {
                    Recycle(rt, img);
                    _rings.RemoveAt(i);
                    continue;
                }
                // Percepatan kuadrat: cincin terasa melaju ke arah kamera.
                float s = Mathf.Lerp(0.04f, 3.2f, k * k);
                rt.localScale = new Vector3(s, s, 1f);
                float a = Mathf.Sin(k * Mathf.PI) * 0.55f;
                img.color = new Color(_theme.r, _theme.g, _theme.b, a);
                _rings[i] = (rt, img, age);
            }
        }

        private void Spawn()
        {
            if (_ringRoot == null) return;
            (RectTransform rt, Image img) ring;
            if (_pool.Count > 0)
            {
                ring = _pool.Pop();
                ring.rt.gameObject.SetActive(true);
            }
            else
            {
                var go = new GameObject("Ring", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_ringRoot, false);
                var img = go.GetComponent<Image>();
                img.sprite = s_ringSprite != null ? s_ringSprite : (s_ringSprite = BuildRingSprite());
                img.raycastTarget = false;
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = new Vector2(900f, 900f);
                ring = (rt, img);
            }
            ring.rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            ring.rt.SetAsFirstSibling(); // cincin baru (kecil) di belakang cincin lama (besar)
            _rings.Add((ring.rt, ring.img, 0f));
        }

        private void Recycle(RectTransform rt, Image img)
        {
            if (rt == null) return;
            rt.gameObject.SetActive(false);
            _pool.Push((rt, img));
        }

        private static Color ResolveTheme()
        {
            string target = SceneLoader.Instance != null ? SceneLoader.Instance.TargetScene : null;
            if (string.IsNullOrEmpty(target) || target == SceneNames.Nexus) return NexusGold;
            var registry = GameManager.Instance != null ? GameManager.Instance.Registry : null;
            var info = registry != null ? registry.GetGameByScene(target) : null;
            return info != null ? info.themeColor : NexusGold;
        }

        // Cincin tipis dengan tepi lembut, dibuat prosedural: tidak perlu aset tekstur.
        private static Sprite BuildRingSprite()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c; // 0 di tengah, 1 di tepi
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.92f) / 0.05f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }
}
