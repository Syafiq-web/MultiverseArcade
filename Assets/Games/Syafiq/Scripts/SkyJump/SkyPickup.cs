using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // Jenis item: kristal (tambah skor) dan roket (terbang naik)
    public enum PickupKind { Crystal, Rocket }

    // Satu item yang bisa diambil. Kristal dan roket memakai script ini.
    public class SkyPickup : MonoBehaviour
    {
        // Jarak sentuh kristal: terambil kalau badan Nimbo kurang dari 0,95 m dari kristal
        private const float CrystalRadius = 0.95f;
        // Jarak sentuh roket: terambil kalau badan Nimbo kurang dari 1,1 m dari roket
        private const float RocketRadius = 1.1f;

        // Model kristal
        [SerializeField] private GameObject _crystal;
        // Model roket
        [SerializeField] private GameObject _rocket;

        // Posisi dasar item, sebelum ditambah gerak mengambang
        private Vector3 _base;
        // Waktu berjalan untuk gerak mengambang dan berputar
        private float _time;

        // Jenis item saat ini
        public PickupKind Kind { get; private set; }

        // Menyambungkan model item (dipanggil SkyJumpBuilder)
        public void Configure(GameObject crystal, GameObject rocket)
        {
            // Simpan model kristal
            _crystal = crystal;
            // Simpan model roket
            _rocket = rocket;
        }

        // Logika menyiapkan item: tampilkan kristal atau roket sesuai jenisnya
        public void Setup(PickupKind kind, Vector3 position)
        {
            // Simpan jenis item
            Kind = kind;
            // Simpan posisi dasar
            _base = position;
            // Waktu awal dibuat berbeda, supaya item tidak bergerak serempak
            _time = position.x;
            // Tampilkan kristal kalau jenisnya kristal
            _crystal.SetActive(kind == PickupKind.Crystal);
            // Tampilkan roket kalau jenisnya roket
            _rocket.SetActive(kind == PickupKind.Rocket);
            // Tampilkan item
            gameObject.SetActive(true);
            // Langsung taruh item di posisinya
            Tick(0f);
        }

        // Logika item mengambang naik-turun dan berputar
        public void Tick(float dt)
        {
            // Tambah waktu animasi
            _time += dt;
            // Gerakkan item naik-turun pelan
            transform.position = _base + Vector3.up * (Mathf.Sin(_time * 3f) * 0.12f);
            // Putar item terus-menerus
            transform.rotation = Quaternion.Euler(0f, _time * 110f, 0f);
        }

        // Logika cek sentuhan: item terambil kalau jarak Nimbo lebih kecil dari jarak sentuhnya
        public bool Touches(Vector3 point)
        {
            // Pilih jarak sentuh: kristal atau roket
            float r = Kind == PickupKind.Crystal ? CrystalRadius : RocketRadius;
            // Hitung jarak Nimbo ke item
            Vector2 d = point - transform.position;
            // Tersentuh kalau jaraknya lebih kecil dari jarak sentuh
            return d.sqrMagnitude < r * r;
        }
    }
}
