using System.Collections.Generic;
using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // PlatformSpawner: pembuat level tanpa akhir.
    // Level Lompat Awan tidak digambar manual. Spawner membuat pijakan sambil pemain naik,
    // seperti memasang anak tangga sambil memanjat: selalu ada pijakan sampai 6 m di atas layar.
    // Posisinya acak, tapi dibatasi aturan di SkyJumpRules, jadi setiap pijakan pasti bisa dicapai.
    // Inilah sebabnya pijakan tidak terlihat di scene sebelum Play: semuanya dibuat saat game berjalan.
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

        // Object pooling (daur ulang objek).
        // _platforms     : pijakan yang sedang aktif di layar.
        // _platformPool  : "gudang" pijakan bekas yang sudah tidak terpakai (disembunyikan).
        // Membuat dan menghapus objek terus-menerus itu berat dan bikin game patah-patah.
        // Jadi pijakan yang sudah lewat di bawah layar disimpan ke gudang, lalu dipakai lagi di atas.
        // Jumlah objek tetap sedikit walau game dimainkan sampai ribuan meter.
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

        // Menyusun ulang pijakan saat mulai ronde.
        // Semua pijakan lama dikembalikan ke gudang, angka acak dibuat ulang dari seed,
        // lalu pijakan awal lebar (4,5 m) ditaruh di titik 0 dan layar diisi pijakan sampai atas.
        // Kristal pertama di 10-18 m, roket pertama di 155-190 m.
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

        // Setiap frame: tambah pijakan di atas, daur ulang yang di bawah.
        // 1. Fill: tambah pijakan sampai 6 m di atas tepi atas layar.
        // 2. Gerakkan setiap pijakan (yang bergerak berayun, yang rapuh menyusut).
        //    Pijakan yang sudah 2 m di bawah layar, atau yang rapuh dan sudah habis, dikembalikan ke gudang.
        // 3. Sama untuk kristal dan roket.
        // Loop berjalan mundur (dari indeks terakhir) supaya aman saat menghapus isi list di tengah loop.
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

        // Deteksi mendarat.
        // Dipanggil Nimbo saat sedang turun. Sebuah pijakan dianggap terinjak kalau:
        //   - masih padat (pijakan rapuh yang sedang hancur tidak dihitung),
        //   - di frame sebelumnya kaki ada DI ATAS permukaannya, dan sekarang sudah DI BAWAH atau pas
        //     (artinya kaki melewati permukaan di frame ini),
        //   - posisi x kaki berada di dalam lebar pijakan (ditambah lebar kaki 0,3 m).
        // Kalau ada beberapa, dipilih yang paling tinggi.
        // Cara ini tidak memakai collider Unity, jadi Nimbo tidak akan menembus pijakan walau jatuh cepat.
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

        // Mengambil kristal/roket.
        // Cek satu per satu apakah titik badan Nimbo menyentuh kristal atau roket.
        // Kalau kena: benda dikembalikan ke gudang dan jenisnya dikirim balik lewat "out kind".
        // Roket tidak bisa diambil saat roket lain masih menyala (allowRocket = false).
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

        // Pijakan penyelamat setelah roket.
        // Mencatat bahwa nanti, tepat di bawah titik akhir roket, harus dibuat pijakan selebar layar.
        // Roket berikutnya juga digeser paling cepat 60-130 m setelah roket ini selesai.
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

        // Membuat satu pijakan (inti generator).
        // Setiap pijakan baru ditentukan dengan langkah ini:
        //   1. TINGGI : naik secara acak antara MinGap dan MaxGap dari pijakan terakhir.
        //   2. Kalau sudah sampai titik penyelamat roket -> buat pijakan selebar layar, selesai.
        //   3. LEBAR dan JENIS : lebar menurut ketinggian (+/- 8%), jenis dipilih PickKind.
        //      Pijakan bergerak diberi ayunan 1,2 - 1,9 m.
        //   4. POSISI KIRI-KANAN : rentang [lo, hi] yang boleh dipakai dihitung dari:
        //        - edge  : jangan keluar dari batas layar (HalfWidth),
        //        - reach : jangan lebih jauh dari jangkauan aman lompatan (SafeReach, paling jauh MaxStepX),
        //                  dikurangi ayunan pijakan bergerak, supaya tetap terjangkau saat ia berayun menjauh.
        //      Lalu x dipilih acak di dalam rentang itu.
        //   5. Kadang tambah pijakan cadangan dan kristal/roket (lihat di bawah).
        // Hasilnya acak (tiap main beda) tapi selalu bisa dilewati.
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
            // Tidak ada jalan buntu.
            // Kalau ronde sebelumnya punya pijakan cadangan, rentang posisi dipersempit lagi supaya pijakan
            // baru terjangkau dari pijakan utama MAUPUN cadangan. Jadi di mana pun pemain mendarat,
            // selalu ada jalan naik.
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

        // Mengambil pijakan dari gudang (daur ulang).
        // Kalau gudang (pool) masih ada isinya, pakai yang bekas (Pop). Kalau kosong, baru buat baru
        // dengan Instantiate dari cetakan PlatformTemplate yang ada di scene. Lalu Setup mengatur
        // jenis, posisi, lebar, dan ayunannya.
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

        // Angka acak dari seed.
        // Memakai System.Random yang dibuat dari seed, bukan Random milik Unity. Dengan seed yang sama,
        // urutan angka acaknya selalu sama, jadi susunan pijakan bisa diulang persis untuk pengujian.
        private float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);
    }
}
