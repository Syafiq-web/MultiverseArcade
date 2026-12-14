using System.Collections.Generic;
using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // SkyBackdrop: latar burung, pesawat, bintang.
    // Hiasan murni, tidak memengaruhi skor atau pijakan.
    //   Burung  : muncul di bawah 170 m.   Pesawat: 140 - 400 m.   Bintang: memudar masuk 260 - 480 m.
    // Burung dan pesawat juga memakai pool (gudang) seperti pijakan.
    /// <summary>
    /// Latar di belakang pijakan: kawanan burung di ketinggian rendah, pesawat di tengah,
    /// lalu bintang yang muncul pelan saat mendekati luar angkasa. Tidak memengaruhi permainan.
    /// </summary>
    public class SkyBackdrop : MonoBehaviour
    {
        private const float Depth = 12f;
        // Bergerak 85% bersama kamera: cukup lambat untuk terasa jauh, cukup cepat agar tetap terlihat.
        private const float Parallax = 0.85f;
        private const float EdgeX = 15f;
        private const float BirdsUntil = 170f;
        private const float PlanesFrom = 140f;
        private const float PlanesUntil = 400f;
        private const float StarsFrom = 260f;
        private const float StarsFull = 480f;

        [SerializeField] private SkyCamera _camera;
        [SerializeField] private Transform _flockTemplate;
        [SerializeField] private Transform _planeTemplate;
        [SerializeField] private ParticleSystem _stars;

        private struct Flyer
        {
            public Transform Body;
            public Vector2 Offset;
            public float Speed;
            public bool IsPlane;
        }

        private readonly List<Flyer> _flyers = new List<Flyer>();
        private readonly Stack<Transform> _flockPool = new Stack<Transform>();
        private readonly Stack<Transform> _planePool = new Stack<Transform>();
        private MaterialPropertyBlock _block;
        private ParticleSystemRenderer _starRenderer;
        private float _lastCameraY;
        private float _nextSpawn;
        private float _time;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        /// <summary>Jumlah pesawat yang sedang terbang, untuk alat capture visual.</summary>
        public int PlaneCount => _flyers.FindAll(f => f.IsPlane).Count;

        public void Configure(SkyCamera cam, Transform flockTemplate, Transform planeTemplate, ParticleSystem stars)
        {
            _camera = cam;
            _flockTemplate = flockTemplate;
            _planeTemplate = planeTemplate;
            _stars = stars;
        }

        public void ResetRun()
        {
            foreach (var f in _flyers) Release(f);
            _flyers.Clear();
            _lastCameraY = _camera.transform.position.y;
            _nextSpawn = 1.5f;
            if (_starRenderer == null)
            {
                _block = new MaterialPropertyBlock();
                _starRenderer = _stars.GetComponent<ParticleSystemRenderer>();
            }
            SetStarAlpha(0f);
            if (_stars.particleCount == 0) ScatterStars();
        }

        // Bintang ikut kamera (ruang lokal) karena jaraknya tak terhingga; cukup ditabur sekali.
        private void ScatterStars()
        {
            for (int i = 0; i < 160; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = new Vector3(Random.Range(-22f, 22f), Random.Range(-18f, 18f), 0f),
                    startSize = Random.Range(0.18f, 0.5f),
                    startLifetime = 100000f,
                    startColor = Color.Lerp(Color.white, new Color(1f, 0.92f, 0.75f), Random.value),
                    applyShapeToPosition = false
                };
                _stars.Emit(p, 1);
            }
        }

        // Latar bergerak dengan parallax (efek jauh).
        // LateUpdate dijalankan Unity setelah semua Update, jadi kamera sudah selesai bergerak di frame ini.
        // Burung dan pesawat ikut naik 85% dari gerak kamera (Parallax). Karena sedikit lebih lambat dari
        // pijakan, mata menangkapnya sebagai benda yang jauh di belakang.
        // Yang sudah keluar layar dikembalikan ke gudang.
        private void LateUpdate()
        {
            if (_block == null) return;
            float dt = Time.deltaTime;
            Vector3 cam = _camera.transform.position;
            float rise = cam.y - _lastCameraY;
            _lastCameraY = cam.y;
            float altitude = _camera.Altitude;
            _time += dt;

            _nextSpawn -= dt;
            if (_nextSpawn <= 0f) Spawn(altitude);

            for (int i = _flyers.Count - 1; i >= 0; i--)
            {
                Flyer f = _flyers[i];
                f.Offset.x += f.Speed * dt;
                f.Offset.y -= rise * (1f - Parallax);
                if (Mathf.Abs(f.Offset.x) > EdgeX + 1f || f.Offset.y < -12f)
                {
                    Release(f);
                    _flyers.RemoveAt(i);
                    continue;
                }
                f.Body.position = new Vector3(cam.x + f.Offset.x, cam.y + f.Offset.y, Depth);
                if (!f.IsPlane) Flap(f.Body);
                // Saat kamera melesat (roket), jejak asap akan tertarik jadi garis panjang; hentikan dulu.
                else if (dt > 0f && rise / dt > 4f) f.Body.GetComponentInChildren<TrailRenderer>().Clear();
                _flyers[i] = f;
            }

            SetStarAlpha(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(StarsFrom, StarsFull, altitude)));
        }

        // Memunculkan burung atau pesawat di latar.
        // Setiap 4-10 detik, pilih burung atau pesawat sesuai ketinggian, arah terbang acak (kiri/kanan),
        // muncul dari tepi layar di separuh atas layar lalu terbang menyeberang.
        private void Spawn(float altitude)
        {
            bool birds = altitude < BirdsUntil;
            bool planes = altitude >= PlanesFrom && altitude < PlanesUntil;
            if (!birds && !planes)
            {
                _nextSpawn = 2f;
                return;
            }
            bool plane = planes && (!birds || Random.value < 0.5f);
            float direction = Random.value < 0.5f ? 1f : -1f;

            Transform body = plane ? Take(_planePool, _planeTemplate) : Take(_flockPool, _flockTemplate);
            body.localScale = new Vector3(direction, 1f, 1f) * (plane ? Random.Range(1.4f, 1.8f) : Random.Range(0.7f, 1f));
            var flyer = new Flyer
            {
                Body = body,
                // Muncul di separuh atas layar lalu turun pelan, jadi jarang tertutup pijakan.
                Offset = new Vector2(-direction * EdgeX, Random.Range(3f, 8f)),
                Speed = direction * (plane ? Random.Range(2.2f, 3f) : Random.Range(1.6f, 2.4f)),
                IsPlane = plane
            };
            body.position = new Vector3(_camera.transform.position.x + flyer.Offset.x, _camera.transform.position.y + flyer.Offset.y, Depth);
            if (plane)
                foreach (var trail in body.GetComponentsInChildren<TrailRenderer>()) trail.Clear();
            _flyers.Add(flyer);
            _nextSpawn = plane ? Random.Range(6f, 10f) : Random.Range(4f, 8f);
        }

        private void Flap(Transform flock)
        {
            for (int b = 0; b < flock.childCount; b++)
            {
                Transform bird = flock.GetChild(b);
                float angle = Mathf.Sin(_time * 11f + b * 1.3f) * 38f;
                // Anak 0 dan 1 tiap burung adalah sayap kiri dan kanan.
                bird.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, angle);
                bird.GetChild(1).localRotation = Quaternion.Euler(0f, 0f, -angle);
            }
        }

        private Transform Take(Stack<Transform> pool, Transform template)
        {
            Transform t = pool.Count > 0 ? pool.Pop() : Instantiate(template, transform);
            t.gameObject.SetActive(true);
            return t;
        }

        private void Release(Flyer f)
        {
            f.Body.gameObject.SetActive(false);
            (f.IsPlane ? _planePool : _flockPool).Push(f.Body);
        }

        private void SetStarAlpha(float alpha)
        {
            _block.SetColor(BaseColor, new Color(1f, 1f, 1f, alpha));
            _starRenderer.SetPropertyBlock(_block);
            _starRenderer.enabled = alpha > 0.01f;
        }
    }
}
