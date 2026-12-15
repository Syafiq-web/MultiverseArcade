using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // Mengatur kamera, warna background, dan awan di kedua sisi layar
    public class SkyCamera : MonoBehaviour
    {
        // Kehalusan kamera mengikuti Nimbo: makin kecil makin cepat
        private const float SmoothTime = 0.08f;
        // Ketinggian kamera saat ronde dimulai
        private const float StartY = 4.2f;
        // Kamera melihat 0,6 m di atas Nimbo
        private const float LookAhead = 0.6f;

        // Ketinggian pergantian warna background: Senja, Petang, Malam, Atmosfer Atas, Luar Angkasa
        private static readonly float[] ZoneAltitudes = { 0f, 50f, 150f, 300f, 500f };

        // Kamera permainan
        [SerializeField] private Camera _camera;
        // Warna langit tiap area
        [SerializeField] private Color[] _skyColors;

        // Awan di sisi kiri dan kanan layar
        [SerializeField] private Transform[] _bankClouds;
        // Tinggi satu putaran awan samping
        [SerializeField] private float _bankSpan;
        // Penampil gambar awan samping
        [SerializeField] private Renderer[] _bankRenderers;
        // Penampil gambar dinding samping
        [SerializeField] private Renderer[] _wallRenderers;

        // Alat mengganti warna objek tanpa membuat material baru
        private MaterialPropertyBlock _block;
        // Posisi awal awan samping
        private Vector3[] _bankStart;
        // Kecepatan kamera, dipakai untuk gerak halus
        private float _velocity;
        // Kode properti warna di shader
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        // Setengah tinggi layar
        public float HalfHeight => Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * -transform.position.z;
        // Batas bawah layar
        public float Bottom => transform.position.y - HalfHeight;
        // Batas atas layar
        public float Top => transform.position.y + HalfHeight;
        // Ketinggian kamera dihitung dari posisi awal
        public float Altitude => transform.position.y - StartY;

        // Menyambungkan kamera, warna, dan awan samping (dipanggil SkyJumpBuilder)
        public void Configure(Camera cam, Color[] skyColors, Transform[] bankClouds, float bankSpan,
            Renderer[] bankRenderers, Renderer[] wallRenderers)
        {
            // Simpan kamera
            _camera = cam;
            // Simpan warna langit
            _skyColors = skyColors;
            // Simpan awan samping
            _bankClouds = bankClouds;
            // Simpan tinggi putaran awan samping
            _bankSpan = bankSpan;
            // Simpan penampil awan samping
            _bankRenderers = bankRenderers;
            // Simpan penampil dinding
            _wallRenderers = wallRenderers;
        }

        // Logika mengembalikan kamera ke bawah setiap ronde baru
        public void ResetView()
        {
            // Hanya saat ronde pertama
            if (_bankStart == null)
            {
                // Siapkan alat pengganti warna
                _block = new MaterialPropertyBlock();
                // Siapkan tempat mencatat posisi awan samping
                _bankStart = new Vector3[_bankClouds.Length];
                // Catat posisi awal setiap awan samping
                for (int i = 0; i < _bankClouds.Length; i++) _bankStart[i] = _bankClouds[i].position;
            }

            // Kembalikan awan samping ke posisi awal
            for (int i = 0; i < _bankClouds.Length; i++) _bankClouds[i].position = _bankStart[i];
            // Hentikan gerak kamera
            _velocity = 0f;
            // Taruh kamera di ketinggian awal
            SetY(StartY);
        }

        // Logika kamera mengikuti Nimbo: hanya bisa naik, tidak pernah turun
        public void Follow(float targetY, float dt)
        {
            // Berhenti kalau waktu tidak berjalan
            if (dt <= 0f) return;
            // Ketinggian kamera sekarang
            float y = transform.position.y;
            // Tujuan kamera: sedikit di atas Nimbo, tidak pernah lebih rendah
            float goal = Mathf.Max(y, targetY + LookAhead);
            // Naik ke tujuan dengan halus
            SetY(Mathf.Max(y, Mathf.SmoothDamp(y, goal, ref _velocity, SmoothTime, Mathf.Infinity, dt)));
        }

        // Logika memindahkan kamera beserta latarnya
        private void SetY(float y)
        {
            // Ambil posisi kamera
            Vector3 p = transform.position;
            // Ganti ketinggiannya
            p.y = y;
            // Terapkan posisi baru
            transform.position = p;

            // Periksa setiap awan samping
            foreach (var cloud in _bankClouds)
            {
                // Ambil posisi awan samping
                Vector3 c = cloud.position;
                // Kalau tertinggal di bawah, pindahkan ke atas
                while (c.y < y - _bankSpan * 0.5f) c.y += _bankSpan;
                // Terapkan posisinya
                cloud.position = c;
            }

            // Ganti warna langit sesuai ketinggian
            ApplySky(SkyColor(y - StartY));
        }

        // Logika warna background: cari dua warna terdekat lalu campur, supaya bergantinya halus
        private Color SkyColor(float altitude)
        {
            // Periksa area dari yang paling tinggi
            for (int i = ZoneAltitudes.Length - 1; i > 0; i--)
                // Kalau ketinggian sudah masuk area ini
                if (altitude >= ZoneAltitudes[i - 1])
                    // Campur warna area ini dengan area berikutnya
                    return Color.Lerp(_skyColors[i - 1], _skyColors[i],
                        Mathf.InverseLerp(ZoneAltitudes[i - 1], ZoneAltitudes[i], altitude));
            // Kalau belum masuk area mana pun, pakai warna pertama
            return _skyColors[0];
        }

        // Logika menerapkan warna ke background, dinding, dan awan samping
        private void ApplySky(Color sky)
        {
            // Warnai background
            _camera.backgroundColor = sky;
            // Warnai dinding samping sama dengan langit
            Tint(_wallRenderers, sky);
            // Warnai awan samping sedikit lebih terang
            Tint(_bankRenderers, Color.Lerp(sky, Color.white, 0.28f));
        }

        // Logika mewarnai objek tanpa membuat material baru
        private void Tint(Renderer[] renderers, Color color)
        {
            // Pasang warna ke alat pengganti warna
            _block.SetColor(BaseColor, color);
            // Terapkan ke setiap objek
            foreach (var r in renderers) r.SetPropertyBlock(_block);
        }
    }
}
