using System.Collections.Generic;
using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    /// <summary>
    /// Menyusun pijakan tanpa akhir. Setiap pijakan utama dijamin terjangkau dari pijakan utama sebelumnya,
    /// termasuk saat keduanya bergeser ke arah berlawanan.
    /// </summary>
    public class PlatformSpawner : MonoBehaviour
    {
        private const float SpawnAhead = 6f;
        private const float RecycleBelow = 2f;
        // Roket berakhir sedikit di atas pijakan aman ini.
        private const float RescueDrop = 1.2f;

        [SerializeField] private Platform _platformTemplate;
        [SerializeField] private SkyPickup _pickupTemplate;

        private readonly List<Platform> _platforms = new List<Platform>();
        private readonly List<SkyPickup> _pickups = new List<SkyPickup>();
        private readonly Stack<Platform> _platformPool = new Stack<Platform>();
        private readonly Stack<SkyPickup> _pickupPool = new Stack<SkyPickup>();

        private System.Random _random;
        private float _lastX;
        private float _lastAmplitude;
        private float _lastY;
        private float _nextCrystalY;
        private float _nextRocketY;
        private float _rescueY = -1f;
        // Pijakan cadangan terakhir; pijakan berikutnya juga harus terjangkau dari sini, supaya tidak ada jalan buntu.
        private float _sideX;
        private bool _hasSide;

        public IReadOnlyList<Platform> Platforms => _platforms;

        public void Configure(Platform platformTemplate, SkyPickup pickupTemplate)
        {
            _platformTemplate = platformTemplate;
            _pickupTemplate = pickupTemplate;
        }

        public void ResetRun(int seed, float viewTop)
        {
            foreach (var p in _platforms) Release(p, _platformPool);
            foreach (var p in _pickups) Release(p, _pickupPool);
            _platforms.Clear();
            _pickups.Clear();

            _random = new System.Random(seed);
            _lastX = _lastAmplitude = _lastY = 0f;
            _nextCrystalY = Range(10f, 18f);
            _nextRocketY = SkyJumpRules.RocketFrom + Range(5f, 40f);
            _rescueY = -1f;
            _hasSide = false;

            AddPlatform(PlatformKind.Normal, new Vector3(0f, 0f, 0f), 4.5f, 0f);
            Fill(viewTop);
        }

        public void Tick(float dt, float viewBottom, float viewTop)
        {
            Fill(viewTop);
            float limit = viewBottom - RecycleBelow;
            for (int i = _platforms.Count - 1; i >= 0; i--)
            {
                var p = _platforms[i];
                if (p.Tick(dt) && p.TopY > limit) continue;
                Release(p, _platformPool);
                _platforms.RemoveAt(i);
            }
            for (int i = _pickups.Count - 1; i >= 0; i--)
            {
                var p = _pickups[i];
                p.Tick(dt);
                if (p.transform.position.y > limit) continue;
                Release(p, _pickupPool);
                _pickups.RemoveAt(i);
            }
        }

        /// <summary>Pijakan tertinggi yang dilewati kaki pada frame ini, atau null.</summary>
        public Platform FindLanding(float fromY, float toY, float x, float footHalfWidth)
        {
            Platform best = null;
            foreach (var p in _platforms)
            {
                if (!p.Solid || fromY < p.TopY || toY > p.TopY) continue;
                if (Mathf.Abs(x - p.CenterX) > p.HalfWidth + footHalfWidth) continue;
                if (best == null || p.TopY > best.TopY) best = p;
            }
            return best;
        }

        public bool TryCollect(Vector3 point, bool allowRocket, out PickupKind kind)
        {
            for (int i = 0; i < _pickups.Count; i++)
            {
                var p = _pickups[i];
                if (p.Kind == PickupKind.Rocket && !allowRocket) continue;
                if (!p.Touches(point)) continue;
                kind = p.Kind;
                Release(p, _pickupPool);
                _pickups.RemoveAt(i);
                return true;
            }
            kind = default;
            return false;
        }

        /// <summary>Siapkan pijakan selebar layar di tempat roket akan berakhir.</summary>
        public void PlanRescue(float rocketEndY)
        {
            _rescueY = rocketEndY - RescueDrop;
            _nextRocketY = Mathf.Max(_nextRocketY, rocketEndY + Range(60f, 130f));
        }

        private void Fill(float viewTop)
        {
            while (_lastY < viewTop + SpawnAhead) SpawnNext();
        }

        private void SpawnNext()
        {
            float altitude = _lastY;
            float rise = Range(SkyJumpRules.MinGap(altitude), SkyJumpRules.MaxGap(altitude));
            float y = altitude + rise;

            if (_rescueY > 0f && y >= _rescueY)
            {
                // y >= _rescueY berarti jaraknya dari pijakan terakhir tidak melebihi jarak normal.
                float rescueY = Mathf.Max(_rescueY, altitude + 0.5f);
                _rescueY = -1f;
                _hasSide = false;
                AddPlatform(PlatformKind.Normal, new Vector3(0f, rescueY, 0f), SkyJumpRules.WrapX * 2f, 0f);
                return;
            }

            float width = SkyJumpRules.PlatformWidth(y) * Range(0.92f, 1.08f);
            PlatformKind kind = SkyJumpRules.PickKind(y, Range(0f, 1f));
            float amplitude = kind == PlatformKind.Moving ? Range(1.2f, 1.9f) : 0f;

            float edge = SkyJumpRules.HalfWidth - width * 0.5f - amplitude;
            float reach = Mathf.Min(SkyJumpRules.SafeReach(rise), SkyJumpRules.MaxStepX) - amplitude - _lastAmplitude;
            float lo = Mathf.Max(-edge, _lastX - reach), hi = Mathf.Min(edge, _lastX + reach);
            if (_hasSide && Mathf.Max(lo, _sideX - reach) <= Mathf.Min(hi, _sideX + reach))
            {
                lo = Mathf.Max(lo, _sideX - reach);
                hi = Mathf.Min(hi, _sideX + reach);
            }
            float x = Range(lo, hi);
            float fromX = _lastX;
            AddPlatform(kind, new Vector3(x, y, 0f), width, amplitude);

            // Pijakan cadangan di sisi seberang: banyak di awal supaya ramah, habis di ketinggian 300 m.
            // Jaraknya dibatasi agar dari pijakan utama maupun cadangan selalu ada jalan naik.
            float extraChance = Mathf.Lerp(0.55f, 0f, Mathf.InverseLerp(0f, 300f, y));
            _hasSide = false;
            if (amplitude <= 0f && Range(0f, 1f) < extraChance)
            {
                float side = x > 0f ? -1f : 1f;
                float sideX = x + side * Range(width + 0.6f, SkyJumpRules.MaxStepX * 0.65f);
                if (Mathf.Abs(sideX) <= edge)
                {
                    Place(PlatformKind.Normal, new Vector3(sideX, y + Range(0f, 0.3f), 0f), width, 0f);
                    _sideX = sideX;
                    _hasSide = true;
                }
            }

            if (y >= _nextRocketY && kind == PlatformKind.Normal)
            {
                AddPickup(PickupKind.Rocket, new Vector3(x, y + 1.6f, 0f));
                _nextRocketY = y + Range(160f, 240f);
            }
            else if (y >= _nextCrystalY)
            {
                // Di antara dua pijakan, jadi terambil dengan mengikuti jalur alami.
                AddPickup(PickupKind.Crystal, new Vector3((x + fromX) * 0.5f, y + 1.3f, 0f));
                _nextCrystalY = y + Range(18f, 34f);
            }
        }

        private void AddPlatform(PlatformKind kind, Vector3 position, float width, float amplitude)
        {
            Place(kind, position, width, amplitude);
            _lastX = position.x;
            _lastY = position.y;
            _lastAmplitude = amplitude;
        }

        private void Place(PlatformKind kind, Vector3 position, float width, float amplitude)
        {
            Platform p = _platformPool.Count > 0 ? _platformPool.Pop() : Instantiate(_platformTemplate, transform);
            float speed = amplitude > 0f ? Range(1.2f, 1.7f) : 0f;
            p.Setup(kind, position, width, amplitude, speed, Range(0f, Mathf.PI * 2f));
            _platforms.Add(p);
        }

        private void AddPickup(PickupKind kind, Vector3 position)
        {
            SkyPickup p = _pickupPool.Count > 0 ? _pickupPool.Pop() : Instantiate(_pickupTemplate, transform);
            p.Setup(kind, position);
            _pickups.Add(p);
        }

        private static void Release<T>(T item, Stack<T> pool) where T : Component
        {
            item.gameObject.SetActive(false);
            pool.Push(item);
        }

        private float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);
    }
}
