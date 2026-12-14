using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // Platform: satu pijakan awan.
    // Satu objek dipakai untuk keempat jenis pijakan. Bedanya hanya diatur di Setup:
    //   Normal    : putih, diam.               Moving    : biru, berayun kiri-kanan.
    //   Spring    : kuning, ada pegas di atas. Vanishing : pink, hancur setelah diinjak.
    // Warnanya diambil dari _materials sesuai urutan enum PlatformKind.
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
        public float TopY => _base.y;
        public float CenterX => transform.position.x;
        public float HalfWidth => _width * 0.5f;
        public bool Solid => _vanish < 0f;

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
            _spring.SetActive(kind == PlatformKind.Spring);
            foreach (var r in _cloudRenderers) r.sharedMaterial = _materials[(int)kind];
            gameObject.SetActive(true);
            Tick(0f);
        }

        // Pijakan diinjak saat Nimbo mendarat.
        // Pijakan diberi dorongan ke bawah (_dipVelocity = -5) supaya terlihat melesak lalu memantul balik.
        // Kalau jenisnya rapuh, penghitung hancur (_vanish) mulai berjalan.
        public void Step()
        {
            _dipVelocity = -5f;
            if (Kind == PlatformKind.Vanishing) _vanish = 0f;
        }

        // Gerak dan animasi pijakan setiap frame.
        //   - Ayunan : x = posisi dasar + sin(fase) * amplitude. Sin bolak-balik -1..1, jadi pijakan berayun.
        //              Pijakan diam punya amplitude 0, jadi tidak bergerak.
        //   - Melesak: pegas teredam pada _dip (turun sedikit lalu kembali).
        //   - Hancur : pijakan rapuh menyusut ke 0 dalam 0,28 detik.
        // Mengembalikan false kalau pijakan rapuh sudah habis, tanda spawner boleh membuangnya ke gudang.
        /// <returns>False bila pijakan sudah habis dan boleh dikembalikan ke pool.</returns>
        public bool Tick(float dt)
        {
            _phase += _speed * dt;
            _dipVelocity += (-_dip * 260f - _dipVelocity * 16f) * dt;
            _dip += _dipVelocity * dt;

            float shrink = 1f;
            if (_vanish >= 0f)
            {
                _vanish += dt;
                float p = Mathf.Clamp01(_vanish / VanishTime);
                shrink = 1f - p * p;
            }
            transform.position = _base + new Vector3(Mathf.Sin(_phase) * _amplitude, _dip, 0f);
            _cloud.localScale = new Vector3(_width * shrink, shrink, shrink);
            return _vanish < VanishTime;
        }
    }
}
