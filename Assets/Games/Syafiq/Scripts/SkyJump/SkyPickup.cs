using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    public enum PickupKind { Crystal, Rocket }

    // SkyPickup: kristal dan roket.
    // Satu objek untuk dua jenis benda; Setup menyalakan model kristal atau model roket.
    // Tick membuatnya naik-turun pelan (sin) dan berputar supaya menarik perhatian.
    // Touches: kena kalau jarak titik badan Nimbo ke benda lebih kecil dari radiusnya.
    // Dipakai sqrMagnitude (jarak kuadrat) supaya tidak perlu menghitung akar, lebih ringan.
    /// <summary>Benda yang bisa diambil: kristal (bonus skor) atau roket.</summary>
    public class SkyPickup : MonoBehaviour
    {
        // Radius dibuat murah hati: pemain lebih kesal karena nyaris kena daripada senang karena presisi.
        private const float CrystalRadius = 0.95f;
        private const float RocketRadius = 1.1f;

        [SerializeField] private GameObject _crystal;
        [SerializeField] private GameObject _rocket;

        private Vector3 _base;
        private float _time;

        public PickupKind Kind { get; private set; }

        public void Configure(GameObject crystal, GameObject rocket)
        {
            _crystal = crystal;
            _rocket = rocket;
        }

        public void Setup(PickupKind kind, Vector3 position)
        {
            Kind = kind;
            _base = position;
            _time = position.x;
            _crystal.SetActive(kind == PickupKind.Crystal);
            _rocket.SetActive(kind == PickupKind.Rocket);
            gameObject.SetActive(true);
            Tick(0f);
        }

        public void Tick(float dt)
        {
            _time += dt;
            transform.position = _base + Vector3.up * (Mathf.Sin(_time * 3f) * 0.12f);
            transform.rotation = Quaternion.Euler(0f, _time * 110f, 0f);
        }

        public bool Touches(Vector3 point)
        {
            float r = Kind == PickupKind.Crystal ? CrystalRadius : RocketRadius;
            Vector2 d = point - transform.position;
            return d.sqrMagnitude < r * r;
        }
    }
}
