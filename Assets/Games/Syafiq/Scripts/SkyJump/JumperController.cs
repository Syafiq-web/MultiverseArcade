using System;
using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // Mengatur gerak Nimbo: kontrol, lompat, jatuh, mendarat, dan roket
    public class JumperController : MonoBehaviour
    {
        // Setengah lebar kaki: Nimbo masih mendarat walau 0,3 m keluar dari tepi awan
        private const float FootHalfWidth = 0.3f;

        // Seberapa cepat Nimbo mencapai kecepatan gesernya
        private const float RunAcceleration = 110f;
        // Tombol diketuk sebentar: geser 55% dari kecepatan normal
        private const float TapSpeed = 0.55f;
        // Tombol ditahan: geser 135% dari kecepatan normal
        private const float HoldSpeed = 1.35f;
        // Butuh ditahan 0,3 detik untuk mencapai kecepatan penuh
        private const float HoldRampTime = 0.3f;

        // Kepekaan mouse: makin besar, makin jauh Nimbo bergeser
        private const float DragUnitsPerInput = 0.15f;
        // Kecepatan geser terbesar dari mouse: 45 m per detik
        private const float MaxDragSpeed = 45f;
        // Sisa geseran mouse paling banyak 1,2 m, supaya Nimbo cepat berhenti
        private const float MaxDragBacklog = 1.2f;
        // Mouse diabaikan 0,1 detik setelah kursor dikunci
        private const float DragMuteTime = 0.1f;

        // Badan Nimbo
        [SerializeField] private Transform _visual;
        // Jambul di kepala Nimbo
        [SerializeField] private Transform _crest;
        // Model roket di punggung Nimbo
        [SerializeField] private GameObject _rocket;

        // Kecepatan Nimbo: x untuk kiri-kanan, y untuk naik-turun
        private Vector2 _velocity;
        // Gravitasi yang sedang berlaku
        private float _gravity;
        // Kecepatan geser yang sedang berlaku
        private float _runSpeed;

        // Sudah berapa lama tombol arah ditahan
        private float _holdTime;
        // Arah tombol yang sedang ditahan: -1 kiri, 1 kanan
        private float _holdDirection;
        // Geseran mouse yang belum dijalankan
        private float _dragBacklog;
        // Kecepatan geser dari mouse, untuk kemiringan badan
        private float _dragSpeed;
        // Sisa waktu mouse diabaikan
        private float _dragMute;

        // Seberapa gepeng atau melar badan Nimbo
        private float _stretch;
        // Kecepatan perubahan gepeng-melar
        private float _stretchVelocity;

        // Sudah berapa lama roket terbang, -1 berarti roket tidak menyala
        private float _rocketTime = -1f;
        // Ketinggian Nimbo saat roket mulai menyala
        private float _rocketFromY;

        // Pengumuman saat Nimbo memantul
        public event Action<Platform> Bounced;
        // Pengumuman saat roket habis
        public event Action RocketEnded;

        // Kecepatan Nimbo saat ini
        public Vector2 Velocity => _velocity;
        // Ketinggian Nimbo saat ini
        public float Altitude => transform.position.y;
        // Apakah Nimbo sedang naik roket
        public bool InRocket => _rocketTime >= 0f;

        // Pengganti tombol, khusus untuk test otomatis
        public float? SteerOverride { get; set; }
        // Pengganti mouse, khusus untuk test otomatis
        public float? DragOverride { get; set; }

        // Menyambungkan bagian tubuh Nimbo (dipanggil SkyJumpBuilder)
        public void Configure(Transform visual, Transform crest, GameObject rocket)
        {
            // Simpan badan Nimbo
            _visual = visual;
            // Simpan jambul
            _crest = crest;
            // Simpan model roket
            _rocket = rocket;
        }

        // Logika mengembalikan Nimbo ke posisi awal setiap ronde baru
        public void ResetTo(Vector3 feet)
        {
            // Taruh Nimbo di posisi awal
            transform.position = feet;
            // Hentikan semua gerakan
            _velocity = Vector2.zero;
            // Kembalikan bentuk badan ke normal
            _stretch = _stretchVelocity = 0f;
            // Kosongkan hitungan tombol ditahan
            _holdTime = 0f;
            // Tandai roket tidak menyala
            _rocketTime = -1f;
            // Sembunyikan model roket
            _rocket.SetActive(false);
            // Abaikan mouse sesaat
            MuteDrag();
            // Pakai gravitasi dan kecepatan untuk ketinggian 0
            SetPaceFor(0f);
            // Terapkan bentuk badan awal
            Animate(0f);
        }

        // Logika lompatan pertama setelah hitung mundur
        public void Launch() => Jump(SkyJumpRules.BounceHeight);

        // Logika mengabaikan mouse sesaat, karena kursor yang baru dikunci menghasilkan gerakan palsu
        public void MuteDrag()
        {
            // Pasang waktu jeda mouse
            _dragMute = DragMuteTime;
            // Buang sisa geseran mouse
            _dragBacklog = _dragSpeed = 0f;
        }

        // Logika menyalakan roket: catat ketinggian awal dan tampilkan modelnya
        public void StartRocket()
        {
            // Mulai hitung waktu roket
            _rocketTime = 0f;
            // Catat ketinggian saat roket mulai
            _rocketFromY = Altitude;
            // Tampilkan model roket
            _rocket.SetActive(true);
        }

        // Gerak Nimbo setiap frame
        public void Tick(float dt, PlatformSpawner spawner)
        {
            // Berhenti kalau waktu tidak berjalan
            if (dt <= 0f) return;

            // Ambil jarak geser dari tombol
            float keys = KeyStep(dt);
            // Ambil jarak geser dari mouse
            float drag = DragStep(dt);

            // Posisi Nimbo sebelum bergerak
            Vector3 from = transform.position;
            // Posisi tujuan, awalnya sama
            Vector3 to = from;
            // Geser kiri-kanan, tembus ke sisi seberang kalau lewat batas
            to.x = Wrap(from.x + keys + drag);

            // Kalau naik roket, ketinggian mengikuti roket
            if (InRocket) to.y = RocketAltitude(dt);
            // Kalau tidak, Nimbo melompat dan jatuh biasa
            else
            {
                // Rumus jatuh: ketinggian baru dari kecepatan dan gravitasi
                to.y = from.y + _velocity.y * dt - 0.5f * _gravity * dt * dt;
                // Gravitasi mengurangi kecepatan naik, sampai akhirnya turun
                _velocity.y -= _gravity * dt;
            }
            // Pindahkan Nimbo ke posisi baru
            transform.position = to;

            // Cek mendarat hanya saat turun dan tidak naik roket
            if (!InRocket && _velocity.y <= 0f && spawner != null)
            {
                // Cari awan yang permukaannya dilewati kaki
                Platform hit = spawner.FindLanding(from.y, to.y, to.x, FootHalfWidth);
                // Kalau ada, mendarat di awan itu
                if (hit != null) Land(hit);
            }
            // Perbarui animasi badan
            Animate(dt);
        }

        // Logika gerak diam saat hitung mundur
        public void TickIdle(float dt)
        {
            // Badan naik-turun pelan seperti bernapas
            _stretch = Mathf.Sin(Time.time * 4f) * 0.05f;
            // Terapkan animasinya
            Animate(dt);
        }

        // Logika kontrol tombol A/D atau panah
        private float KeyStep(float dt)
        {
            // Baca tombol: -1 kiri, 0 diam, 1 kanan
            float steer = Mathf.Clamp(SteerOverride ?? Input.GetAxisRaw("Horizontal"), -1f, 1f);
            // Ambil arahnya saja
            float direction = Mathf.Approximately(steer, 0f) ? 0f : Mathf.Sign(steer);
            // Tambah waktu ditahan, kembali ke nol kalau arahnya berubah
            _holdTime = direction != 0f && direction == _holdDirection ? _holdTime + dt : 0f;
            // Ingat arah untuk frame berikutnya
            _holdDirection = direction;

            // Makin lama ditahan, makin cepat gesernya
            float pace = Mathf.Lerp(TapSpeed, HoldSpeed, _holdTime / HoldRampTime);
            // Ubah kecepatan secara bertahap supaya halus
            _velocity.x = Mathf.MoveTowards(_velocity.x, steer * _runSpeed * pace, RunAcceleration * dt);
            // Kembalikan jarak geser di frame ini
            return _velocity.x * dt;
        }

        // Logika kontrol mouse
        private float DragStep(float dt)
        {
            // Baca gerakan mouse kiri-kanan
            float input = DragOverride ?? Input.GetAxisRaw("Mouse X");
            // Kalau mouse masih dalam jeda
            if (_dragMute > 0f)
            {
                // Kurangi sisa waktu jeda
                _dragMute -= dt;
                // Jangan bergeser dulu
                return 0f;
            }

            // Tambahkan gerakan mouse ke jarak yang harus ditempuh
            _dragBacklog += input * DragUnitsPerInput;
            // Ambil sebagian, dibatasi kecepatan terbesar
            float step = Mathf.Clamp(_dragBacklog, -MaxDragSpeed * dt, MaxDragSpeed * dt);
            // Simpan sisanya untuk frame berikutnya
            _dragBacklog = Mathf.Clamp(_dragBacklog - step, -MaxDragBacklog, MaxDragBacklog);
            // Haluskan kecepatan mouse untuk kemiringan badan
            _dragSpeed = Mathf.Lerp(_dragSpeed, step / dt, 1f - Mathf.Exp(-20f * dt));
            // Kembalikan jarak geser di frame ini
            return step;
        }

        // Mendarat dan memantul
        private void Land(Platform platform)
        {
            // Ambil posisi Nimbo
            Vector3 p = transform.position;
            // Samakan tinggi kaki dengan permukaan awan, supaya tidak tembus
            p.y = platform.TopY;
            // Terapkan posisinya
            transform.position = p;

            // Sesuaikan gravitasi dan kecepatan dengan ketinggian ini
            SetPaceFor(p.y);
            // Lompat lagi: awan kuning lebih tinggi, awan lain biasa
            Jump(platform.Kind == PlatformKind.Spring ? SkyJumpRules.SpringHeight : SkyJumpRules.BounceHeight);

            // Beri tahu awan bahwa ia diinjak
            platform.Step();
            // Umumkan pantulan, untuk suara dan partikel
            Bounced?.Invoke(platform);
        }

        // Rumus kecepatan lompat: v = akar(2 x g x tinggi), supaya sampai tepat di tinggi yang diminta
        private void Jump(float height)
        {
            // Beri kecepatan ke atas yang pas untuk tinggi lompatan
            _velocity.y = Mathf.Sqrt(2f * _gravity * height);
            // Gepengkan badan
            _stretch = -0.38f;
            // Mulai gerakan melar dari nol
            _stretchVelocity = 0f;
        }

        // Logika menyesuaikan gravitasi dan kecepatan geser dengan ketinggian
        private void SetPaceFor(float altitude)
        {
            // Ambil gravitasi untuk ketinggian ini
            _gravity = SkyJumpRules.Gravity(altitude);
            // Ambil kecepatan geser untuk ketinggian ini
            _runSpeed = SkyJumpRules.RunSpeed(altitude);
        }

        // Logika cara terbang roket
        private float RocketAltitude(float dt)
        {
            // Catat ketinggian sebelum bergerak
            float before = Altitude;
            // Tambah waktu terbang
            _rocketTime += dt;
            // Ubah waktu jadi kemajuan 0 (mulai) sampai 1 (habis)
            float p = Mathf.Clamp01(_rocketTime / SkyJumpRules.RocketDuration);
            // Hitung ketinggian: mulai pelan, cepat di tengah, melambat di akhir
            float y = _rocketFromY + SkyJumpRules.RocketHeight * p * p * (3f - 2f * p);
            // Hitung kecepatan naik, dipakai untuk animasi badan
            _velocity.y = (y - before) / dt;

            // Kalau waktu roket sudah habis
            if (p >= 1f)
            {
                // Tandai roket mati
                _rocketTime = -1f;
                // Nolkan kecepatan, supaya Nimbo mulai jatuh
                _velocity.y = 0f;
                // Sembunyikan model roket
                _rocket.SetActive(false);
                // Umumkan bahwa roket habis
                RocketEnded?.Invoke();
            }
            // Kembalikan ketinggian baru
            return y;
        }

        // Logika tembus sisi layar: keluar dari kanan muncul di kiri, dan sebaliknya
        private static float Wrap(float x)
        {
            // Lewat batas kanan: pindah ke kiri
            if (x > SkyJumpRules.WrapX) return x - 2f * SkyJumpRules.WrapX;
            // Lewat batas kiri: pindah ke kanan
            return x < -SkyJumpRules.WrapX ? x + 2f * SkyJumpRules.WrapX : x;
        }

        // Logika animasi badan Nimbo (hanya tampilan, tidak memengaruhi lompatan)
        private void Animate(float dt)
        {
            // Hanya kalau waktu berjalan
            if (dt > 0f)
            {
                // Makin cepat naik atau turun, badan makin melar
                float target = Mathf.Clamp(Mathf.Abs(_velocity.y) * 0.011f, 0f, 0.24f);
                // Tarik bentuk badan ke arah itu seperti pegas
                _stretchVelocity += ((target - _stretch) * 420f - _stretchVelocity * 24f) * dt;
                // Terapkan perubahan bentuk, dengan batas
                _stretch = Mathf.Clamp(_stretch + _stretchVelocity * dt, -0.45f, 0.45f);
            }
            // Tinggi badan
            float y = 1f + _stretch;
            // Lebar badan: makin tinggi makin kurus
            float side = 1f / Mathf.Sqrt(y);
            // Terapkan ukuran badan
            _visual.localScale = new Vector3(side, y, side);

            // Hitung kemiringan dari kecepatan geser
            float lean = Mathf.Clamp((_velocity.x + _dragSpeed) / _runSpeed, -1.4f, 1.4f);
            // Hitung kehalusan gerak
            float blend = dt > 0f ? 1f - Mathf.Exp(-14f * dt) : 1f;
            // Miringkan badan pelan-pelan ke arah gerak
            _visual.localRotation = Quaternion.Slerp(_visual.localRotation, Quaternion.Euler(0f, -lean * 32f, -lean * 14f), blend);

            // Hitung kemiringan jambul dari kecepatan naik-turun
            float drag = Mathf.Clamp(-_velocity.y * 1.6f, -28f, 34f);
            // Gerakkan jambul lebih lambat dari badan
            _crest.localRotation = Quaternion.Slerp(_crest.localRotation, Quaternion.Euler(drag, 0f, lean * 30f), blend * 0.6f);
        }
    }
}
