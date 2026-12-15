using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // SkyEffects: partikel.
    // Partikel = banyak gambar kecil yang muncul, bergerak, lalu hilang. Di sini dipakai untuk "rasa":
    //   Land    : debu awan ke kiri-kanan kaki (dan serpihan kalau rapuh, percikan kalau pegas).
    //   Crystal : kilau melingkar 9 titik.
    //   SetTrail: asap roket menyala/mati.
    // Emit menembakkan satu partikel dengan posisi, kecepatan, ukuran, dan warna tertentu.
    // Sengaja tidak ada getar layar supaya tidak terlalu ramai.
    /// <summary>
    /// Partikel kecil untuk setiap peristiwa: debu awan saat mendarat, serpihan saat pijakan hancur,
    /// percikan saat pegas, kilau saat kristal, dan asap saat roket. Sengaja tanpa getar layar.
    /// </summary>
    public class SkyEffects : MonoBehaviour
    {
        [SerializeField] private ParticleSystem _puff;
        [SerializeField] private ParticleSystem _debris;
        [SerializeField] private ParticleSystem _sparks;
        [SerializeField] private ParticleSystem _glitter;
        [SerializeField] private ParticleSystem _trail;
        // Urut sesuai PlatformKind, supaya debu berwarna sama dengan awannya.
        [SerializeField] private Color[] _kindColors;

        public void Configure(ParticleSystem puff, ParticleSystem debris, ParticleSystem sparks, ParticleSystem glitter,
            ParticleSystem trail, Color[] kindColors)
        {
            _puff = puff;
            _debris = debris;
            _sparks = sparks;
            _glitter = glitter;
            _trail = trail;
            _kindColors = kindColors;
        }

        public void Clear()
        {
            foreach (var ps in new[] { _puff, _debris, _sparks, _glitter, _trail }) ps.Clear();
            SetTrail(false);
        }

        public void Land(Vector3 feet, PlatformKind kind)
        {
            Color tint = _kindColors[(int)kind];
            // Debu menyebar ke kiri dan kanan kaki, tidak ke atas, agar tidak menutupi Nimbo.
            for (int i = 0; i < 7; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                Emit(_puff, feet + new Vector3(side * Random.Range(0.1f, 0.45f), 0.05f, -0.4f),
                    new Vector3(side * Random.Range(1.2f, 2.6f), Random.Range(0.1f, 0.7f), 0f),
                    Random.Range(1f, 1.6f), tint);
            }

            if (kind == PlatformKind.Vanishing)
            {
                for (int i = 0; i < 12; i++)
                    Emit(_debris, feet + new Vector3(Random.Range(-0.8f, 0.8f), -0.15f, -0.3f),
                        new Vector3(Random.Range(-2.2f, 2.2f), Random.Range(-0.5f, 2.4f), 0f),
                        Random.Range(0.4f, 0.7f), tint);
            }
            else if (kind == PlatformKind.Spring)
            {
                for (int i = 0; i < 10; i++)
                    Emit(_sparks, feet + new Vector3(Random.Range(-0.3f, 0.3f), 0.2f, -0.4f),
                        new Vector3(Random.Range(-2.5f, 2.5f), Random.Range(3f, 6f), 0f),
                        Random.Range(0.5f, 0.8f), new Color(1f, 0.86f, 0.45f));
            }
        }

        public void Crystal(Vector3 at)
        {
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI * 2f / 9f;
                Emit(_glitter, at + new Vector3(0f, 0f, -0.5f), new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * Random.Range(2f, 3.4f),
                    Random.Range(0.6f, 0.9f), new Color(0.6f, 1f, 0.95f));
            }
        }

        public void SetTrail(bool on)
        {
            var emission = _trail.emission;
            if (emission.enabled != on) emission.enabled = on;
        }

        private static void Emit(ParticleSystem ps, Vector3 position, Vector3 velocity, float size, Color color)
        {
            var p = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startSize = size,
                startColor = color,
                rotation = Random.Range(0f, 360f),
                applyShapeToPosition = false
            };
            ps.Emit(p, 1);
        }
    }
}
