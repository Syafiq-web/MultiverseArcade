using System.Collections.Generic;
using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // Memunculkan awan dan item secara acak, lalu mendaur ulang yang sudah lewat
    public class PlatformSpawner : MonoBehaviour
    {
        // Awan baru disiapkan sampai 6 m di atas layar
        private const float SpawnAhead = 6f;
        // Awan didaur ulang setelah 2 m di bawah layar
        private const float RecycleBelow = 2f;

        // Awan penyelamat dipasang 1,2 m di bawah titik roket berakhir
        private const float RescueDrop = 1.2f;

        // Cetakan awan
        [SerializeField] private Platform _platformTemplate;
        // Cetakan item
        [SerializeField] private SkyPickup _pickupTemplate;

        // Daftar awan yang sedang tampil
        private readonly List<Platform> _platforms = new List<Platform>();
        // Daftar item yang sedang tampil
        private readonly List<SkyPickup> _pickups = new List<SkyPickup>();

        // Gudang awan bekas
        private readonly Stack<Platform> _platformPool = new Stack<Platform>();
        // Gudang item bekas
        private readonly Stack<SkyPickup> _pickupPool = new Stack<SkyPickup>();

        // Pengacak posisi dan jenis awan
        private System.Random _random;
        // Posisi kiri-kanan awan terakhir
        private float _lastX;
        // Jarak ayunan awan terakhir
        private float _lastAmplitude;
        // Ketinggian awan terakhir
        private float _lastY;

        // Ketinggian munculnya kristal berikutnya
        private float _nextCrystalY;
        // Ketinggian munculnya roket berikutnya
        private float _nextRocketY;
        // Ketinggian awan penyelamat, -1 berarti tidak ada
        private float _rescueY = -1f;

        // Posisi awan cadangan terakhir
        private float _sideX;
        // Apakah awan terakhir punya awan cadangan
        private bool _hasSide;

        // Daftar awan yang boleh dibaca script lain
        public IReadOnlyList<Platform> Platforms => _platforms;

        // Menyambungkan cetakan awan dan item (dipanggil SkyJumpBuilder)
        public void Configure(Platform platformTemplate, SkyPickup pickupTemplate)
        {
            // Simpan cetakan awan
            _platformTemplate = platformTemplate;
            // Simpan cetakan item
            _pickupTemplate = pickupTemplate;
        }

        // Logika menyusun ulang awan setiap ronde baru
        public void ResetRun(int seed, float viewTop)
        {
            // Simpan semua awan lama ke gudang
            foreach (var p in _platforms) Release(p, _platformPool);
            // Simpan semua item lama ke gudang
            foreach (var p in _pickups) Release(p, _pickupPool);
            // Kosongkan daftar awan
            _platforms.Clear();
            // Kosongkan daftar item
            _pickups.Clear();

            // Siapkan pengacak baru
            _random = new System.Random(seed);
            // Mulai dari tengah bawah
            _lastX = _lastAmplitude = _lastY = 0f;
            // Acak letak kristal pertama
            _nextCrystalY = Range(10f, 18f);
            // Acak letak roket pertama
            _nextRocketY = SkyJumpRules.RocketFrom + Range(5f, 40f);
            // Belum ada awan penyelamat
            _rescueY = -1f;
            // Belum ada awan cadangan
            _hasSide = false;

            // Pasang awan awal yang lebar di bawah Nimbo
            AddPlatform(PlatformKind.Normal, new Vector3(0f, 0f, 0f), 4.5f, 0f);
            // Isi awan sampai ke atas layar
            Fill(viewTop);
        }

        // Logika setiap frame: tambah awan di atas, daur ulang yang di bawah
        public void Tick(float dt, float viewBottom, float viewTop)
        {
            // Tambah awan baru di atas layar
            Fill(viewTop);

            // Batas bawah: lewat dari sini, didaur ulang
            float limit = viewBottom - RecycleBelow;
            // Periksa setiap awan
            for (int i = _platforms.Count - 1; i >= 0; i--)
            {
                // Ambil satu awan
                var p = _platforms[i];
                // Gerakkan awan. Kalau masih ada dan masih di layar, biarkan
                if (p.Tick(dt) && p.TopY > limit) continue;
                // Kalau tidak, simpan ke gudang
                Release(p, _platformPool);
                // Hapus dari daftar awan yang tampil
                _platforms.RemoveAt(i);
            }

            // Periksa setiap item
            for (int i = _pickups.Count - 1; i >= 0; i--)
            {
                // Ambil satu item
                var p = _pickups[i];
                // Gerakkan item
                p.Tick(dt);
                // Kalau masih di layar, biarkan
                if (p.transform.position.y > limit) continue;
                // Kalau tidak, simpan ke gudang
                Release(p, _pickupPool);
                // Hapus dari daftar item yang tampil
                _pickups.RemoveAt(i);
            }
        }

        // Logika kenapa awan bisa dipijak: cek apakah kaki Nimbo melewati garis permukaan awan
        public Platform FindLanding(float fromY, float toY, float x, float footHalfWidth)
        {
            // Awal pencarian: belum ada awan yang dipijak
            Platform best = null;
            // Periksa setiap awan
            foreach (var p in _platforms)
            {
                // Lewati awan yang sudah hancur atau permukaannya tidak dilewati kaki
                if (!p.Solid || fromY < p.TopY || toY > p.TopY) continue;

                // Lewati kalau kaki meleset ke samping awan
                if (Mathf.Abs(x - p.CenterX) > p.HalfWidth + footHalfWidth) continue;

                // Kalau ada beberapa, pilih yang paling tinggi
                if (best == null || p.TopY > best.TopY) best = p;
            }
            // Kembalikan awan yang dipijak, atau kosong kalau tidak ada
            return best;
        }

        // Logika mengambil item yang disentuh Nimbo
        public bool TryCollect(Vector3 point, bool allowRocket, out PickupKind kind)
        {
            // Periksa setiap item
            for (int i = 0; i < _pickups.Count; i++)
            {
                // Ambil satu item
                var p = _pickups[i];

                // Lewati item roket kalau Nimbo masih naik roket
                if (p.Kind == PickupKind.Rocket && !allowRocket) continue;
                // Lewati item yang tidak tersentuh
                if (!p.Touches(point)) continue;

                // Catat jenis item yang diambil
                kind = p.Kind;
                // Simpan item ke gudang
                Release(p, _pickupPool);
                // Hapus dari daftar item yang tampil
                _pickups.RemoveAt(i);
                // Beri tahu bahwa ada item yang diambil
                return true;
            }
            // Tidak ada item, jadi jenisnya dikosongkan
            kind = default;
            // Beri tahu bahwa tidak ada item yang diambil
            return false;
        }

        // Logika awan penyelamat selebar layar di titik roket berakhir
        public void PlanRescue(float rocketEndY)
        {
            // Catat ketinggian awan penyelamat, sedikit di bawah titik akhir roket
            _rescueY = rocketEndY - RescueDrop;
            // Jauhkan roket berikutnya supaya tidak muncul beruntun
            _nextRocketY = Mathf.Max(_nextRocketY, rocketEndY + Range(60f, 130f));
        }

        // Logika mengisi awan sampai sedikit di atas layar
        private void Fill(float viewTop)
        {
            // Terus buat awan sampai sedikit di atas layar
            while (_lastY < viewTop + SpawnAhead) SpawnNext();
        }

        // Membuat satu pijakan baru secara acak, tapi selalu bisa dijangkau
        private void SpawnNext()
        {
            // Ketinggian awan terakhir
            float altitude = _lastY;
            // Acak jarak naik ke awan baru
            float rise = Range(SkyJumpRules.MinGap(altitude), SkyJumpRules.MaxGap(altitude));
            // Ketinggian awan baru
            float y = altitude + rise;

            // Kalau sudah sampai di titik awan penyelamat
            if (_rescueY > 0f && y >= _rescueY)
            {
                // Tentukan ketinggiannya, minimal sedikit di atas awan terakhir
                float rescueY = Mathf.Max(_rescueY, altitude + 0.5f);
                // Tandai awan penyelamat sudah dipasang
                _rescueY = -1f;
                // Tidak ada awan cadangan di sini
                _hasSide = false;
                // Pasang awan penyelamat selebar layar
                AddPlatform(PlatformKind.Normal, new Vector3(0f, rescueY, 0f), SkyJumpRules.WrapX * 2f, 0f);
                // Selesai, tidak perlu awan lain
                return;
            }

            // Acak lebar awan sedikit supaya tidak seragam
            float width = SkyJumpRules.PlatformWidth(y) * Range(0.92f, 1.08f);
            // Pilih jenis awan secara acak
            PlatformKind kind = SkyJumpRules.PickKind(y, Range(0f, 1f));
            // Acak jarak ayunan, hanya untuk awan biru
            float amplitude = kind == PlatformKind.Moving ? Range(1.2f, 1.9f) : 0f;

            // Batas supaya awan tidak keluar layar
            float edge = SkyJumpRules.HalfWidth - width * 0.5f - amplitude;
            // Jarak yang terjangkau Nimbo, dikurangi ayunan kedua awan
            float reach = Mathf.Min(SkyJumpRules.SafeReach(rise), SkyJumpRules.MaxStepX) - amplitude - _lastAmplitude;
            // Batas kiri dan batas kanan posisi awan baru
            float lo = Mathf.Max(-edge, _lastX - reach), hi = Mathf.Min(edge, _lastX + reach);

            // Kalau ada awan cadangan, cari posisi yang terjangkau dari keduanya
            if (_hasSide && Mathf.Max(lo, _sideX - reach) <= Mathf.Min(hi, _sideX + reach))
            {
                // Persempit batas kiri
                lo = Mathf.Max(lo, _sideX - reach);
                // Persempit batas kanan
                hi = Mathf.Min(hi, _sideX + reach);
            }

            // Acak posisi di antara batas kiri dan kanan
            float x = Range(lo, hi);
            // Ingat posisi awan sebelumnya, untuk letak kristal
            float fromX = _lastX;
            // Pasang awan utama
            AddPlatform(kind, new Vector3(x, y, 0f), width, amplitude);

            // Peluang awan cadangan, makin tinggi makin jarang
            float extraChance = Mathf.Lerp(0.55f, 0f, Mathf.InverseLerp(0f, 300f, y));
            // Anggap belum ada awan cadangan
            _hasSide = false;
            // Undi apakah awan cadangan muncul
            if (amplitude <= 0f && Range(0f, 1f) < extraChance)
            {
                // Pilih sisi yang berlawanan dengan awan utama
                float side = x > 0f ? -1f : 1f;
                // Acak posisi awan cadangan
                float sideX = x + side * Range(width + 0.6f, SkyJumpRules.MaxStepX * 0.65f);
                // Hanya kalau masih di dalam layar
                if (Mathf.Abs(sideX) <= edge)
                {
                    // Pasang awan cadangan, selalu warna putih
                    Place(PlatformKind.Normal, new Vector3(sideX, y + Range(0f, 0.3f), 0f), width, 0f);
                    // Catat posisinya
                    _sideX = sideX;
                    // Tandai ada awan cadangan
                    _hasSide = true;
                }
            }

            // Kalau sudah waktunya roket dan awannya putih
            if (y >= _nextRocketY && kind == PlatformKind.Normal)
            {
                // Taruh roket di atas awan
                AddPickup(PickupKind.Rocket, new Vector3(x, y + 1.6f, 0f));
                // Acak letak roket berikutnya
                _nextRocketY = y + Range(160f, 240f);
            }

            // Kalau bukan roket dan sudah waktunya kristal
            else if (y >= _nextCrystalY)
            {
                // Taruh kristal di antara awan lama dan awan baru
                AddPickup(PickupKind.Crystal, new Vector3((x + fromX) * 0.5f, y + 1.3f, 0f));
                // Acak letak kristal berikutnya
                _nextCrystalY = y + Range(18f, 34f);
            }
        }

        // Logika memasang awan utama dan mencatatnya sebagai awan terakhir
        private void AddPlatform(PlatformKind kind, Vector3 position, float width, float amplitude)
        {
            // Pasang awannya
            Place(kind, position, width, amplitude);
            // Catat posisi kiri-kanannya
            _lastX = position.x;
            // Catat ketinggiannya
            _lastY = position.y;
            // Catat jarak ayunannya
            _lastAmplitude = amplitude;
        }

        // Logika mengambil awan dari gudang, atau menggandakan cetakan kalau gudang kosong
        private void Place(PlatformKind kind, Vector3 position, float width, float amplitude)
        {
            // Ambil awan dari gudang, atau gandakan cetakan kalau kosong
            Platform p = _platformPool.Count > 0 ? _platformPool.Pop() : Instantiate(_platformTemplate, transform);
            // Acak kecepatan ayunan, hanya untuk awan biru
            float speed = amplitude > 0f ? Range(1.2f, 1.7f) : 0f;
            // Atur jenis, posisi, lebar, dan ayunannya
            p.Setup(kind, position, width, amplitude, speed, Range(0f, Mathf.PI * 2f));
            // Masukkan ke daftar awan yang tampil
            _platforms.Add(p);
        }

        // Logika mengambil item dari gudang, atau menggandakan cetakan kalau gudang kosong
        private void AddPickup(PickupKind kind, Vector3 position)
        {
            // Ambil item dari gudang, atau gandakan cetakan kalau kosong
            SkyPickup p = _pickupPool.Count > 0 ? _pickupPool.Pop() : Instantiate(_pickupTemplate, transform);
            // Atur jenis dan posisinya
            p.Setup(kind, position);
            // Masukkan ke daftar item yang tampil
            _pickups.Add(p);
        }

        // Logika menyimpan ke gudang: disembunyikan, bukan dihapus
        private static void Release<T>(T item, Stack<T> pool) where T : Component
        {
            // Sembunyikan objeknya
            item.gameObject.SetActive(false);
            // Masukkan ke gudang
            pool.Push(item);
        }

        // Angka acak di antara dua nilai
        private float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);
    }
}
