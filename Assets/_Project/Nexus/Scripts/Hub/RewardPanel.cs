using System.Collections;
using System.Collections.Generic;
using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Panel hadiah Return Sequence (GDD v3.0 bagian 3.2 langkah 6): rincian Shards baris demi baris,
    /// total yang dihitung naik, Sigil baru, lalu partikel Shards terbang ke counter HUD.
    /// </summary>
    public class RewardPanel : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private TextMeshProUGUI _title;
        [SerializeField] private TextMeshProUGUI[] _rows;
        [SerializeField] private TextMeshProUGUI _total;
        [SerializeField] private TextMeshProUGUI _sigil;
        [SerializeField] private TextMeshProUGUI _hint;
        [SerializeField] private NexusHUD _hud;

        [Header("Timing (detik, unscaled)")]
        [SerializeField] private float _rowStagger = 0.12f;
        [SerializeField] private float _countDuration = 0.6f;
        [SerializeField] private float _autoDismissAfter = 8f;

        private static readonly string[] TierNames = { "", "Bronze", "Silver", "Gold" };
        private static Sprite s_shardSprite;

        private bool _dismiss;
        public bool IsOpen { get; private set; }

        public void Configure(CanvasGroup group, TextMeshProUGUI title, TextMeshProUGUI[] rows, TextMeshProUGUI total,
            TextMeshProUGUI sigil, TextMeshProUGUI hint, NexusHUD hud)
        {
            _group = group;
            _title = title;
            _rows = rows;
            _total = total;
            _sigil = sigil;
            _hint = hint;
            _hud = hud;
        }

        private void Awake() => SetVisible(0f);

        public void Dismiss() => _dismiss = true;

        public IEnumerator Show(RewardReceipt r, GameInfo info)
        {
            IsOpen = true;
            _dismiss = false;
            NexusSfx.Play(NexusCue.RewardOpen);
            var b = r.breakdown;

            _title.text = info != null ? info.displayName : r.gameId;
            var lines = BuildLines(b);
            for (int i = 0; i < _rows.Length; i++)
            {
                _rows[i].text = i < lines.Count ? lines[i] : "";
                _rows[i].alpha = 0f;
            }
            _total.text = "+0";
            _sigil.text = r.SigilUpgraded ? $"Sigil baru  <color=#E8C77A>{TierNames[Mathf.Clamp(r.sigilAfter, 1, 3)]}</color>" : "";
            _sigil.alpha = 0f;
            _hint.alpha = 0f;

            // Masuk: fade + skala sedikit memantul.
            yield return Animate(0.28f, k =>
            {
                SetVisible(Mathf.Clamp01(k * 1.6f));
                float s = Mathf.Lerp(0.92f, 1f, Ease.OutBack(k));
                // Yang memantul hanya kartu; scrim layar penuh cukup memudar.
                Transform card = _group.transform.childCount > 0 ? _group.transform.GetChild(0) : _group.transform;
                card.localScale = new Vector3(s, s, 1f);
            });

            // Baris muncul satu per satu sambil bergeser masuk dari kanan.
            for (int i = 0; i < lines.Count && i < _rows.Length; i++)
            {
                var row = _rows[i];
                Vector2 basePos = row.rectTransform.anchoredPosition;
                StartCoroutine(Animate(0.2f, k =>
                {
                    row.alpha = k;
                    row.rectTransform.anchoredPosition = basePos + new Vector2((1f - Ease.OutCubic(k)) * 40f, 0f);
                }));
                yield return Wait(_rowStagger);
            }

            yield return Animate(_countDuration, k => _total.text = $"+{Mathf.RoundToInt(b.total * Ease.OutCubic(k))}");

            if (r.SigilUpgraded)
                yield return Animate(0.35f, k =>
                {
                    _sigil.alpha = k;
                    float s = Mathf.Lerp(1.4f, 1f, Ease.OutCubic(k));
                    _sigil.rectTransform.localScale = new Vector3(s, s, 1f);
                });

            yield return Animate(0.25f, k => _hint.alpha = k);

            float waited = 0f;
            while (!_dismiss && !Input.anyKeyDown && waited < _autoDismissAfter)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            // Keluar: Shards terbang ke counter HUD sementara panel memudar.
            StartCoroutine(Animate(0.3f, k => SetVisible(1f - k)));
            yield return FlyShards(r);
            IsOpen = false;
        }

        private static List<string> BuildLines(RewardBreakdown b)
        {
            var lines = new List<string>();
            if (b.earlyQuit)
            {
                lines.Add("Keluar sebelum 30 detik");
                lines.Add("<color=#8A8496>Tidak ada Shards untuk match ini</color>");
                return lines;
            }

            lines.Add(Row("Partisipasi", $"+{b.participation}"));
            lines.Add(b.performance > 0
                ? Row($"Performa  <color=#E8C77A>{TierNames[b.sigilTier]}</color>", $"+{b.performance}")
                : Row("Performa  <color=#8A8496>di bawah Bronze</color>", "+0"));
            if (b.winBonus > 0) lines.Add(Row("Menang", $"+{b.winBonus}"));
            if (b.resonanceApplied) lines.Add(Row("<color=#E8C77A>Resonansi</color>", $"x{b.multiplier}"));
            if (b.total >= RewardService.CapPerMatch) lines.Add(Row("<color=#8A8496>Batas per match</color>", $"{RewardService.CapPerMatch}"));
            return lines;
        }

        private static string Row(string label, string value) => $"{label}<pos=78%>{value}";

        private IEnumerator FlyShards(RewardReceipt r)
        {
            RectTransform target = _hud != null ? _hud.ShardsTarget : null;
            int gained = r.shardsAfter - r.shardsBefore;
            if (target == null || gained <= 0)
            {
                if (_hud != null) _hud.SetShards(r.shardsAfter);
                yield break;
            }

            var canvas = GetComponentInParent<Canvas>().rootCanvas.transform;
            int count = Mathf.Clamp(gained / 5, 4, 14);
            Vector3 from = _total.rectTransform.position;
            Vector3 to = target.position;
            bool firstArrived = false;
            int arrived = 0;

            for (int i = 0; i < count; i++)
            {
                var rt = CreateShard(canvas);
                rt.position = from;
                // Lengkung Bezier dengan titik kontrol acak: tiap partikel menempuh jalur sendiri.
                Vector3 control = Vector3.Lerp(from, to, 0.35f) + (Vector3)(Random.insideUnitCircle * 220f) + Vector3.up * 120f;
                float delay = i * 0.04f;
                StartCoroutine(FlyOne(rt, from, control, to, delay, () =>
                {
                    if (!firstArrived)
                    {
                        firstArrived = true;
                        _hud.SetShards(r.shardsAfter, r.shardsBefore);
                    }
                    _hud.Punch();
                    arrived++;
                }));
            }

            // Tunggu berdasarkan kedatangan, bukan timer: dua Wait berurutan di FlyOne bisa melampaui
            // timer tunggal saat frame tersendat, sehingga partikel dihancurkan di tengah terbang.
            while (arrived < count) yield return null;
        }

        private IEnumerator FlyOne(RectTransform rt, Vector3 a, Vector3 c, Vector3 b, float delay, System.Action onArrive)
        {
            yield return Wait(delay);
            yield return Animate(0.55f, k =>
            {
                if (rt == null) return;
                float t = Ease.InQuad(k);
                Vector3 p = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b;
                rt.position = p;
                float s = Mathf.Lerp(1.2f, 0.6f, k);
                rt.localScale = new Vector3(s, s, 1f);
                rt.localRotation = Quaternion.Euler(0f, 0f, 45f + k * 180f);
            });
            onArrive?.Invoke();
            NexusSfx.Play(NexusCue.ShardArrive);
            if (rt != null) Destroy(rt.gameObject); // tiap partikel membersihkan dirinya sendiri
        }

        private static RectTransform CreateShard(Transform parent)
        {
            var go = new GameObject("ShardFx", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = s_shardSprite != null ? s_shardSprite : (s_shardSprite = BuildDiamondSprite());
            img.color = new Color(0.91f, 0.78f, 0.48f, 1f);
            img.raycastTarget = false;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(22f, 22f);
            return rt;
        }

        // Kotak lembut prosedural (diputar 45 derajat jadi belah ketupat); tanpa aset tekstur tambahan.
        private static Sprite BuildDiamondSprite()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Abs(x - (n - 1) * 0.5f) / (n * 0.5f);
                float dy = Mathf.Abs(y - (n - 1) * 0.5f) / (n * 0.5f);
                float edge = Mathf.Max(dx, dy);
                float a = Mathf.Clamp01((1f - edge) * 6f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        private void SetVisible(float a)
        {
            if (_group == null) return;
            _group.alpha = a;
            _group.blocksRaycasts = a > 0.01f;
        }

        private static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
        }

        private static IEnumerator Animate(float duration, System.Action<float> step)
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
