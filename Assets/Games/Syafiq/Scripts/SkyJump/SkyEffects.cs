using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // Partikel kecil untuk setiap kejadian: mendarat, ambil kristal, dan roket
    public class SkyEffects : MonoBehaviour
    {
        // Debu awan
        [SerializeField] private ParticleSystem _puff;
        // Serpihan awan pink
        [SerializeField] private ParticleSystem _debris;
        // Percikan awan kuning
        [SerializeField] private ParticleSystem _sparks;
        // Kilau kristal
        [SerializeField] private ParticleSystem _glitter;
        // Asap roket
        [SerializeField] private ParticleSystem _trail;

        // Warna debu sesuai jenis awan
        [SerializeField] private Color[] _kindColors;

        // Menyambungkan partikel (dipanggil SkyJumpBuilder)
        public void Configure(ParticleSystem puff, ParticleSystem debris, ParticleSystem sparks, ParticleSystem glitter,
            ParticleSystem trail, Color[] kindColors)
        {
            // Simpan partikel debu
            _puff = puff;
            // Simpan partikel serpihan
            _debris = debris;
            // Simpan partikel percikan
            _sparks = sparks;
            // Simpan partikel kilau
            _glitter = glitter;
            // Simpan asap roket
            _trail = trail;
            // Simpan daftar warna debu
            _kindColors = kindColors;
        }

        // Logika membersihkan semua partikel setiap ronde baru
        public void Clear()
        {
            // Bersihkan semua partikel
            foreach (var ps in new[] { _puff, _debris, _sparks, _glitter, _trail }) ps.Clear();
            // Matikan asap roket
            SetTrail(false);
        }

        // Logika partikel saat Nimbo mendarat
        public void Land(Vector3 feet, PlatformKind kind)
        {
            // Ambil warna sesuai jenis awan
            Color tint = _kindColors[(int)kind];
            // Ulangi untuk 7 butir debu
            for (int i = 0; i < 7; i++)
            {
                // Bergantian ke kanan dan ke kiri
                float side = i % 2 == 0 ? 1f : -1f;
                // Tembakkan debu ke samping kaki
                Emit(_puff, feet + new Vector3(side * Random.Range(0.1f, 0.45f), 0.05f, -0.4f),
                    new Vector3(side * Random.Range(1.2f, 2.6f), Random.Range(0.1f, 0.7f), 0f),
                    Random.Range(1f, 1.6f), tint);
            }

            // Kalau awan pink
            if (kind == PlatformKind.Vanishing)
            {
                // Ulangi untuk 12 serpihan
                for (int i = 0; i < 12; i++)
                    // Tembakkan serpihan ke segala arah
                    Emit(_debris, feet + new Vector3(Random.Range(-0.8f, 0.8f), -0.15f, -0.3f),
                        new Vector3(Random.Range(-2.2f, 2.2f), Random.Range(-0.5f, 2.4f), 0f),
                        Random.Range(0.4f, 0.7f), tint);
            }

            // Kalau awan kuning
            else if (kind == PlatformKind.Spring)
            {
                // Ulangi untuk 10 percikan
                for (int i = 0; i < 10; i++)
                    // Tembakkan percikan ke atas
                    Emit(_sparks, feet + new Vector3(Random.Range(-0.3f, 0.3f), 0.2f, -0.4f),
                        new Vector3(Random.Range(-2.5f, 2.5f), Random.Range(3f, 6f), 0f),
                        Random.Range(0.5f, 0.8f), new Color(1f, 0.86f, 0.45f));
            }
        }

        // Logika kilau melingkar saat kristal diambil
        public void Crystal(Vector3 at)
        {
            // Ulangi untuk 9 kilau
            for (int i = 0; i < 9; i++)
            {
                // Bagi arahnya rata membentuk lingkaran
                float a = i * Mathf.PI * 2f / 9f;
                // Tembakkan kilau ke arah itu
                Emit(_glitter, at + new Vector3(0f, 0f, -0.5f), new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * Random.Range(2f, 3.4f),
                    Random.Range(0.6f, 0.9f), new Color(0.6f, 1f, 0.95f));
            }
        }

        // Logika menyalakan dan mematikan asap roket
        public void SetTrail(bool on)
        {
            // Ambil pengatur asap
            var emission = _trail.emission;
            // Nyalakan atau matikan kalau keadaannya berubah
            if (emission.enabled != on) emission.enabled = on;
        }

        // Logika menembakkan satu partikel
        private static void Emit(ParticleSystem ps, Vector3 position, Vector3 velocity, float size, Color color)
        {
            // Siapkan data satu partikel
            var p = new ParticleSystem.EmitParams
            {
                // Posisinya
                position = position,
                // Arah dan kecepatannya
                velocity = velocity,
                // Ukurannya
                startSize = size,
                // Warnanya
                startColor = color,
                // Putaran acak
                rotation = Random.Range(0f, 360f),
                // Pakai posisi di atas, bukan posisi bawaan
                applyShapeToPosition = false
            };
            // Munculkan partikelnya
            ps.Emit(p, 1);
        }
    }
}
