using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // Platform: satu pijakan awan.
    // Satu objek dipakai untuk keempat jenis pijakan. Bedanya hanya diatur di Setup:
    //   Normal    : putih, diam.               Moving    : biru, berayun kiri-kanan.
    //   Spring    : kuning, ada pegas di atas. Vanishing : pink, hancur setelah diinjak.
    // Warnanya diambil dari _materials sesuai urutan enum PlatformKind.
    // Alur hidup satu pijakan:
    //   Setup (dipasang spawner) -> Tick setiap frame (berayun / melesak / menyusut)
    //   -> Step saat diinjak Nimbo -> Tick mengembalikan false kalau sudah habis -> kembali ke gudang (pool).
    /// <summary>Satu pijakan awan. Dipakai ulang lewat pool; jenisnya diatur saat Setup.</summary>
    public class Platform : MonoBehaviour
    {
        private const float VanishTime = 0.28f;

        [SerializeField] private Transform _cloud;
        [SerializeField] private Renderer[] _cloudRenderers;
        [SerializeField] private GameObject _spring;
        [SerializeField] private Material[] _materials;

        private Vector3 _base;
        private float _width;
        private float _amplitude;
        private float _speed;
        private float _phase;
        private float _dip;
        private float _dipVelocity;
        private float _vanish = -1f;

        public PlatformKind Kind { get; private set; }
        // Data yang dibaca PlatformSpawner.FindLanding untuk menentukan Nimbo mendarat atau tidak:
        public float TopY => _base.y;                   // tinggi garis pijakan (efek melesak tidak ikut, jadi tetap stabil)
        public float CenterX => transform.position.x;   // posisi tengah SAAT INI, termasuk ayunan awan bergerak
        public float HalfWidth => _width * 0.5f;        // setengah lebar awan
        public bool Solid => _vanish < 0f;              // false begitu awan rapuh mulai hancur: tidak bisa dipijak lagi

        /// <param name="materials">Urut sesuai PlatformKind.</param>
        public void Configure(Transform cloud, Renderer[] cloudRenderers, GameObject spring, Material[] materials)
        {
            _cloud = cloud;
            _cloudRenderers = cloudRenderers;
            _spring = spring;
            _materials = materials;
        }

        public void Setup(PlatformKind kind, Vector3 position, float width, float amplitude, float speed, float phase)
        {
            Kind = kind;
            _base = position;
            _width = width;
            _amplitude = amplitude;
            _speed = speed;
            _phase = phase;
            _dip = _dipVelocity = 0f;
            _vanish = -1f;
            // Di sinilah satu objek berubah jadi salah satu dari 4 varian:
            _spring.SetActive(kind == PlatformKind.Spring);                              // pegas hanya tampil di awan kuning
            foreach (var r in _cloudRenderers) r.sharedMaterial = _materials[(int)kind]; // warna sesuai jenis (0 putih, 1 biru, 2 kuning, 3 pink)
            // Ayunan (_amplitude) dan kecepatannya (_speed) sudah diisi di atas: 0 untuk awan diam,
            // 1,2 - 1,9 m untuk awan bergerak. _phase acak supaya awan bergerak tidak berayun serempak.
            gameObject.SetActive(true);
            Tick(0f);
        }

        // Pijakan diinjak saat Nimbo mendarat.
        // Pijakan diberi dorongan ke bawah (_dipVelocity = -5) supaya terlihat melesak lalu memantul balik.
        // Kalau jenisnya rapuh, penghitung hancur (_vanish) mulai berjalan.
        // Kenapa awan pink sekali injak langsung hilang:
        //   _vanish bernilai -1 artinya "belum diinjak". Begitu diinjak, diset ke 0 dan mulai bertambah tiap frame.
        //   Sejak saat itu Solid menjadi false, jadi FindLanding tidak lagi menganggapnya pijakan:
        //   Nimbo yang turun lagi ke sana akan tembus dan jatuh.
        //   Di Tick, awan menyusut sampai habis dalam 0,28 detik, lalu dikembalikan ke gudang.
        //   Nimbo tetap memantul dari injakan pertama, jadi awan pink hanya bisa dipakai sekali.
        public void Step()
        {
            _dipVelocity = -5f;                               // dorong ke bawah: efek melesak
            if (Kind == PlatformKind.Vanishing) _vanish = 0f; // awan rapuh: mulai hitung waktu hancur
        }

        // Gerak dan animasi pijakan setiap frame.
        //   - Ayunan : x = posisi dasar + sin(fase) * amplitude. Sin bolak-balik -1..1, jadi pijakan berayun.
        //              Pijakan diam punya amplitude 0, jadi tidak bergerak.
        //   - Melesak: pegas teredam pada _dip (turun sedikit lalu kembali).
        //   - Hancur : pijakan rapuh menyusut ke 0 dalam 0,28 detik.
        // Mengembalikan false kalau pijakan rapuh sudah habis, tanda spawner boleh membuangnya ke gudang.
        // Kenapa awan biru bisa bergerak kiri-kanan:
        //   Posisi x = posisi dasar + sin(fase) * amplitude, dan fase bertambah setiap frame.
        //   sin naik-turun terus antara -1 dan 1, jadi awan berayun dari (dasar - amplitude) ke (dasar + amplitude).
        //   Contoh: dasar x = 3, amplitude 1,5 -> awan bolak-balik antara x = 1,5 dan x = 4,5.
        //   Kecepatan fase 1,2 - 1,7 per detik, jadi satu kali bolak-balik makan waktu sekitar 3,7 - 5,2 detik.
        //   Awan biasa, pegas, dan rapuh punya amplitude 0, jadi sin dikali 0 = tetap diam.
        //   Karena CenterX membaca posisi saat ini, pendaratan selalu dicek di tempat awan sedang berada.
        /// <returns>False bila pijakan sudah habis dan boleh dikembalikan ke pool.</returns>
        public bool Tick(float dt)
        {
            _phase += _speed * dt;                                    // majukan fase ayunan
            _dipVelocity += (-_dip * 260f - _dipVelocity * 16f) * dt; // pegas teredam: tarik balik ke 0, lalu redam
            _dip += _dipVelocity * dt;                                 // besar melesak saat ini (hanya tampilan)

            float shrink = 1f;
            if (_vanish >= 0f)
            {
                _vanish += dt;
                float p = Mathf.Clamp01(_vanish / VanishTime);
                shrink = 1f - p * p;                     // 1 = utuh, 0 = habis. Mulai pelan lalu cepat.
            }
            transform.position = _base + new Vector3(Mathf.Sin(_phase) * _amplitude, _dip, 0f); // ayunan + melesak
            _cloud.localScale = new Vector3(_width * shrink, shrink, shrink);                    // lebar dan susutan
            return _vanish < VanishTime;                 // false = awan rapuh sudah habis, boleh dibuang
        }
    }
}
