using System.Collections.Generic;
using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // Hiasan latar: burung, pesawat, dan bintang. Tidak memengaruhi permainan.
    public class SkyBackdrop : MonoBehaviour
    {
        // Jarak latar di belakang awan pijakan
        private const float Depth = 12f;
        // Latar ikut naik 85% dari gerak kamera, supaya terasa jauh
        private const float Parallax = 0.85f;
        // Burung dan pesawat muncul 15 m dari tengah layar
        private const float EdgeX = 15f;

        // Burung muncul sampai ketinggian 170 m
        private const float BirdsUntil = 170f;
        // Pesawat mulai muncul di 140 m
        private const float PlanesFrom = 140f;
        // Pesawat berhenti muncul di 400 m
        private const float PlanesUntil = 400f;
        // Bintang mulai terlihat di 260 m
        private const float StarsFrom = 260f;
        // Bintang terang penuh di 480 m
        private const float StarsFull = 480f;

        // Kamera permainan
        [SerializeField] private SkyCamera _camera;
        // Cetakan kawanan burung
        [SerializeField] private Transform _flockTemplate;
        // Cetakan pesawat
        [SerializeField] private Transform _planeTemplate;
        // Partikel bintang
        [SerializeField] private ParticleSystem _stars;

        // Data satu burung atau pesawat yang sedang terbang
        private struct Flyer
        {
            // Objeknya
            public Transform Body;
            // Posisinya dihitung dari kamera
            public Vector2 Offset;
            // Kecepatan terbangnya
            public float Speed;
            // Apakah ini pesawat
            public bool IsPlane;
        }

        // Daftar yang sedang terbang
        private readonly List<Flyer> _flyers = new List<Flyer>();
        // Gudang burung
        private readonly Stack<Transform> _flockPool = new Stack<Transform>();
        // Gudang pesawat
        private readonly Stack<Transform> _planePool = new Stack<Transform>();

        // Alat mengatur terang bintang tanpa membuat material baru
        private MaterialPropertyBlock _block;
        // Penampil gambar bintang
        private ParticleSystemRenderer _starRenderer;
        // Ketinggian kamera di frame sebelumnya
        private float _lastCameraY;
        // Sisa waktu sampai burung atau pesawat berikutnya muncul
        private float _nextSpawn;
        // Waktu berjalan untuk kepakan sayap
        private float _time;
        // Kode properti warna di shader
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        // Jumlah pesawat yang terbang, untuk alat pengambil screenshot
        public int PlaneCount => _flyers.FindAll(f => f.IsPlane).Count;

        // Menyambungkan cetakan latar (dipanggil SkyJumpBuilder)
        public void Configure(SkyCamera cam, Transform flockTemplate, Transform planeTemplate, ParticleSystem stars)
        {
            // Simpan kamera
            _camera = cam;
            // Simpan cetakan burung
            _flockTemplate = flockTemplate;
            // Simpan cetakan pesawat
            _planeTemplate = planeTemplate;
            // Simpan partikel bintang
            _stars = stars;
        }

        // Logika membersihkan latar setiap ronde baru
        public void ResetRun()
        {
            // Simpan semua yang terbang ke gudang
            foreach (var f in _flyers) Release(f);
            // Kosongkan daftarnya
            _flyers.Clear();
            // Catat ketinggian kamera
            _lastCameraY = _camera.transform.position.y;
            // Burung pertama muncul setelah 1,5 detik
            _nextSpawn = 1.5f;

            // Hanya saat ronde pertama
            if (_starRenderer == null)
            {
                // Siapkan alat pengatur terang bintang
                _block = new MaterialPropertyBlock();
                // Ambil penampil gambar bintang
                _starRenderer = _stars.GetComponent<ParticleSystemRenderer>();
            }
            // Sembunyikan bintang
            SetStarAlpha(0f);
            // Tabur bintang kalau belum ada
            if (_stars.particleCount == 0) ScatterStars();
        }

        // Logika menabur 160 bintang di posisi acak, cukup sekali
        private void ScatterStars()
        {
            // Ulangi untuk 160 bintang
            for (int i = 0; i < 160; i++)
            {
                // Siapkan data satu bintang
                var p = new ParticleSystem.EmitParams
                {
                    // Posisi acak
                    position = new Vector3(Random.Range(-22f, 22f), Random.Range(-18f, 18f), 0f),
                    // Ukuran acak
                    startSize = Random.Range(0.18f, 0.5f),
                    // Dibuat sangat lama supaya tidak hilang
                    startLifetime = 100000f,
                    // Warna acak antara putih dan kekuningan
                    startColor = Color.Lerp(Color.white, new Color(1f, 0.92f, 0.75f), Random.value),
                    // Pakai posisi di atas, bukan posisi bawaan
                    applyShapeToPosition = false
                };
                // Munculkan satu bintang
                _stars.Emit(p, 1);
            }
        }

        // Logika latar setiap frame, dijalankan setelah kamera bergerak
        private void LateUpdate()
        {
            // Berhenti kalau latar belum disiapkan
            if (_block == null) return;
            // Lama frame ini
            float dt = Time.deltaTime;
            // Posisi kamera sekarang
            Vector3 cam = _camera.transform.position;
            // Seberapa jauh kamera naik
            float rise = cam.y - _lastCameraY;
            // Ingat ketinggian kamera untuk frame berikutnya
            _lastCameraY = cam.y;
            // Ketinggian permainan saat ini
            float altitude = _camera.Altitude;
            // Tambah waktu animasi
            _time += dt;

            // Kurangi waktu tunggu
            _nextSpawn -= dt;
            // Kalau waktunya habis, munculkan burung atau pesawat
            if (_nextSpawn <= 0f) Spawn(altitude);

            // Periksa semua yang sedang terbang
            for (int i = _flyers.Count - 1; i >= 0; i--)
            {
                // Ambil satu
                Flyer f = _flyers[i];

                // Geser menyamping
                f.Offset.x += f.Speed * dt;
                // Turun pelan saat kamera naik, supaya terasa jauh
                f.Offset.y -= rise * (1f - Parallax);

                // Kalau sudah keluar layar
                if (Mathf.Abs(f.Offset.x) > EdgeX + 1f || f.Offset.y < -12f)
                {
                    // Simpan ke gudang
                    Release(f);
                    // Hapus dari daftar
                    _flyers.RemoveAt(i);
                    // Lanjut ke yang berikutnya
                    continue;
                }

                // Terapkan posisinya
                f.Body.position = new Vector3(cam.x + f.Offset.x, cam.y + f.Offset.y, Depth);
                // Kalau burung, kepakkan sayapnya
                if (!f.IsPlane) Flap(f.Body);
                // Kalau pesawat dan kamera melesat, bersihkan asapnya
                else if (dt > 0f && rise / dt > 4f) f.Body.GetComponentInChildren<TrailRenderer>().Clear();
                // Simpan perubahannya ke daftar
                _flyers[i] = f;
            }

            // Atur terang bintang sesuai ketinggian
            SetStarAlpha(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(StarsFrom, StarsFull, altitude)));
        }

        // Logika memunculkan burung atau pesawat
        private void Spawn(float altitude)
        {
            // Burung boleh muncul di ketinggian rendah
            bool birds = altitude < BirdsUntil;
            // Pesawat boleh muncul di ketinggian menengah
            bool planes = altitude >= PlanesFrom && altitude < PlanesUntil;
            // Kalau dua-duanya tidak boleh
            if (!birds && !planes)
            {
                // Coba lagi dua detik kemudian
                _nextSpawn = 2f;
                // Tidak memunculkan apa-apa
                return;
            }

            // Pilih pesawat atau burung
            bool plane = planes && (!birds || Random.value < 0.5f);
            // Pilih arah terbang secara acak
            float direction = Random.value < 0.5f ? 1f : -1f;

            // Ambil objeknya dari gudang yang sesuai
            Transform body = plane ? Take(_planePool, _planeTemplate) : Take(_flockPool, _flockTemplate);
            // Atur arah hadap dan ukurannya
            body.localScale = new Vector3(direction, 1f, 1f) * (plane ? Random.Range(1.4f, 1.8f) : Random.Range(0.7f, 1f));
            // Siapkan data terbangnya
            var flyer = new Flyer
            {
                // Objeknya
                Body = body,
                // Mulai dari tepi layar, di bagian atas
                Offset = new Vector2(-direction * EdgeX, Random.Range(3f, 8f)),
                // Kecepatan acak sesuai arah
                Speed = direction * (plane ? Random.Range(2.2f, 3f) : Random.Range(1.6f, 2.4f)),
                // Catat apakah ini pesawat
                IsPlane = plane
            };
            // Taruh di posisi awal
            body.position = new Vector3(_camera.transform.position.x + flyer.Offset.x, _camera.transform.position.y + flyer.Offset.y, Depth);

            // Kalau pesawat
            if (plane)
                // Hapus sisa asap lamanya
                foreach (var trail in body.GetComponentsInChildren<TrailRenderer>()) trail.Clear();
            // Masukkan ke daftar yang sedang terbang
            _flyers.Add(flyer);
            // Acak waktu kemunculan berikutnya
            _nextSpawn = plane ? Random.Range(6f, 10f) : Random.Range(4f, 8f);
        }

        // Logika sayap burung mengepak
        private void Flap(Transform flock)
        {
            // Ulangi untuk setiap burung di kawanan
            for (int b = 0; b < flock.childCount; b++)
            {
                // Ambil satu burung
                Transform bird = flock.GetChild(b);
                // Hitung sudut kepakan, tiap burung sedikit berbeda
                float angle = Mathf.Sin(_time * 11f + b * 1.3f) * 38f;
                // Putar sayap kiri
                bird.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, angle);
                // Putar sayap kanan ke arah sebaliknya
                bird.GetChild(1).localRotation = Quaternion.Euler(0f, 0f, -angle);
            }
        }

        // Logika mengambil dari gudang, atau menggandakan cetakan kalau gudang kosong
        private Transform Take(Stack<Transform> pool, Transform template)
        {
            // Ambil dari gudang, atau gandakan cetakan kalau kosong
            Transform t = pool.Count > 0 ? pool.Pop() : Instantiate(template, transform);
            // Tampilkan objeknya
            t.gameObject.SetActive(true);
            // Kembalikan objeknya
            return t;
        }

        // Logika menyimpan ke gudang
        private void Release(Flyer f)
        {
            // Sembunyikan objeknya
            f.Body.gameObject.SetActive(false);
            // Masukkan ke gudang burung atau pesawat
            (f.IsPlane ? _planePool : _flockPool).Push(f.Body);
        }

        // Logika mengatur terang bintang
        private void SetStarAlpha(float alpha)
        {
            // Pasang tingkat terang
            _block.SetColor(BaseColor, new Color(1f, 1f, 1f, alpha));
            // Terapkan ke bintang
            _starRenderer.SetPropertyBlock(_block);
            // Matikan bintang kalau tidak terlihat
            _starRenderer.enabled = alpha > 0.01f;
        }
    }
}
