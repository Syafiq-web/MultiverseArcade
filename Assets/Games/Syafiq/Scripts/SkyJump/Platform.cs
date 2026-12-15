using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // Satu awan pijakan. Keempat jenis awan memakai script ini.
    public class Platform : MonoBehaviour
    {
        // Awan pink habis menyusut 0,28 detik setelah diinjak
        private const float VanishTime = 0.28f;

        // Model awan
        [SerializeField] private Transform _cloud;
        // Penampil gambar awan, untuk diganti warnanya
        [SerializeField] private Renderer[] _cloudRenderers;
        // Model pegas, hanya untuk awan kuning
        [SerializeField] private GameObject _spring;
        // Daftar warna awan sesuai jenis
        [SerializeField] private Material[] _materials;

        // Posisi dasar awan, sebelum ditambah ayunan
        private Vector3 _base;
        // Lebar awan
        private float _width;

        // Jarak ayunan awan biru, 0 berarti awan diam
        private float _amplitude;
        // Kecepatan ayunan
        private float _speed;
        // Posisi ayunan saat ini
        private float _phase;

        // Seberapa dalam awan melesak saat diinjak
        private float _dip;
        // Kecepatan gerak melesak
        private float _dipVelocity;

        // Waktu sejak awan pink diinjak, -1 berarti belum diinjak
        private float _vanish = -1f;

        // Data yang dibaca untuk cek mendarat
        public PlatformKind Kind { get; private set; }
        // Tinggi permukaan awan yang dipijak
        public float TopY => _base.y;
        // Posisi tengah awan saat ini, termasuk ayunannya
        public float CenterX => transform.position.x;
        // Setengah lebar awan
        public float HalfWidth => _width * 0.5f;
        // Awan masih bisa dipijak selama belum mulai hilang
        public bool Solid => _vanish < 0f;

        // Menyambungkan bagian awan (dipanggil SkyJumpBuilder)
        public void Configure(Transform cloud, Renderer[] cloudRenderers, GameObject spring, Material[] materials)
        {
            // Simpan model awan
            _cloud = cloud;
            // Simpan penampil gambar awan
            _cloudRenderers = cloudRenderers;
            // Simpan model pegas
            _spring = spring;
            // Simpan daftar warna
            _materials = materials;
        }

        // Logika menyiapkan awan sebelum dipasang
        public void Setup(PlatformKind kind, Vector3 position, float width, float amplitude, float speed, float phase)
        {
            // Simpan jenis awan
            Kind = kind;
            // Simpan posisi dasar
            _base = position;
            // Simpan lebar awan
            _width = width;
            // Simpan jarak ayunan
            _amplitude = amplitude;
            // Simpan kecepatan ayunan
            _speed = speed;
            // Simpan posisi awal ayunan
            _phase = phase;
            // Kembalikan efek melesak ke nol
            _dip = _dipVelocity = 0f;
            // Tandai awan belum diinjak
            _vanish = -1f;

            // Pegas hanya tampil di awan kuning
            _spring.SetActive(kind == PlatformKind.Spring);
            // Beri warna sesuai jenis awan
            foreach (var r in _cloudRenderers) r.sharedMaterial = _materials[(int)kind];

            // Tampilkan awan
            gameObject.SetActive(true);
            // Langsung taruh awan di posisinya
            Tick(0f);
        }

        // Logika saat awan diinjak Nimbo
        public void Step()
        {
            // Dorong awan ke bawah supaya terlihat melesak
            _dipVelocity = -5f;
            // Kalau awan pink, mulai hitung waktu menghilang
            if (Kind == PlatformKind.Vanishing) _vanish = 0f;
        }

        // Logika gerak awan setiap frame
        public bool Tick(float dt)
        {
            // Majukan posisi ayunan awan biru
            _phase += _speed * dt;

            // Tarik awan kembali ke atas seperti pegas
            _dipVelocity += (-_dip * 260f - _dipVelocity * 16f) * dt;
            // Ubah kedalaman melesak sesuai kecepatannya
            _dip += _dipVelocity * dt;

            // Ukuran awal: utuh
            float shrink = 1f;
            // Kalau awan pink sudah diinjak
            if (_vanish >= 0f)
            {
                // Tambah waktu sejak diinjak
                _vanish += dt;
                // Ubah waktu jadi kemajuan 0 (baru diinjak) sampai 1 (habis)
                float p = Mathf.Clamp01(_vanish / VanishTime);
                // Kecilkan awan, mulai pelan lalu cepat
                shrink = 1f - p * p;
            }

            // Posisi awan: posisi dasar + ayunan kiri-kanan + melesak
            transform.position = _base + new Vector3(Mathf.Sin(_phase) * _amplitude, _dip, 0f);
            // Ukuran awan: lebar dikali penyusutan
            _cloud.localScale = new Vector3(_width * shrink, shrink, shrink);
            // Beri tahu spawner: awan masih ada atau sudah habis
            return _vanish < VanishTime;
        }
    }
}
