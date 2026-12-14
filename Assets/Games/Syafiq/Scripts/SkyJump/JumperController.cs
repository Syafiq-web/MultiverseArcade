using System;
using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // JumperController: Nimbo.
    // Mengatur gerak Nimbo. Nimbo memantul sendiri; pemain hanya mengatur kiri-kanan.
    // Tidak memakai Rigidbody (fisika bawaan Unity). Posisi dihitung sendiri dengan rumus,
    // supaya tinggi lompatan sama persis di semua komputer dan mudah diuji.
    // _velocity.x = kecepatan kiri-kanan, _velocity.y = kecepatan naik (+) atau turun (-).
    /// <summary>
    /// Nimbo: memantul sendiri, pemain hanya mengatur arah mendatar lewat mouse atau tombol.
    /// Geraknya dihitung sendiri (tanpa Rigidbody) supaya tinggi lompatan sama persis di semua frame rate.
    /// Posisi transform = telapak kaki.
    /// </summary>
    public class JumperController : MonoBehaviour
    {
        private const float FootHalfWidth = 0.3f;
        private const float RunAcceleration = 110f;
        // Tombol: ketukan singkat untuk geser halus, ditahan untuk melesat.
        private const float TapSpeed = 0.55f;
        private const float HoldSpeed = 1.35f;
        private const float HoldRampTime = 0.3f;
        // Mouse: yang dibaca gerakannya, bukan posisi kursor, jadi tembus sisi layar tidak membingungkan.
        private const float DragUnitsPerInput = 0.15f;
        private const float MaxDragSpeed = 45f;
        // Sisa gerakan yang boleh disusulkan setelah tangan berhenti; kecil supaya Nimbo ikut berhenti.
        private const float MaxDragBacklog = 1.2f;
        private const float DragMuteTime = 0.1f;

        [SerializeField] private Transform _visual;
        [SerializeField] private Transform _crest;
        [SerializeField] private GameObject _rocket;

        private Vector2 _velocity;
        private float _gravity;
        private float _runSpeed;
        private float _holdTime;
        private float _holdDirection;
        private float _dragBacklog;
        private float _dragSpeed;
        private float _dragMute;
        private float _stretch;
        private float _stretchVelocity;
        private float _rocketTime = -1f;
        private float _rocketFromY;

        public event Action<Platform> Bounced;
        public event Action RocketEnded;

        public Vector2 Velocity => _velocity;
        public float Altitude => transform.position.y;
        public bool InRocket => _rocketTime >= 0f;
        /// <summary>Pengganti input keyboard untuk test otomatis.</summary>
        public float? SteerOverride { get; set; }
        /// <summary>Pengganti gerakan mouse per frame (satuan Input "Mouse X") untuk test otomatis.</summary>
        public float? DragOverride { get; set; }

        public void Configure(Transform visual, Transform crest, GameObject rocket)
        {
            _visual = visual;
            _crest = crest;
            _rocket = rocket;
        }

        public void ResetTo(Vector3 feet)
        {
            transform.position = feet;
            _velocity = Vector2.zero;
            _stretch = _stretchVelocity = 0f;
            _holdTime = 0f;
            _rocketTime = -1f;
            _rocket.SetActive(false);
            MuteDrag();
            SetPaceFor(0f);
            Animate(0f);
        }

        public void Launch() => Jump(SkyJumpRules.BounceHeight);

        /// <summary>Abaikan mouse sesaat: mengunci kursor menghasilkan lonjakan gerakan palsu.</summary>
        public void MuteDrag()
        {
            _dragMute = DragMuteTime;
            _dragBacklog = _dragSpeed = 0f;
        }

        public void StartRocket()
        {
            _rocketTime = 0f;
            _rocketFromY = Altitude;
            _rocket.SetActive(true);
        }

        // Gerak Nimbo setiap frame.
        // Dipanggil SkyJumpGame setiap frame. Urutannya:
        //   1. Baca kontrol: tombol (KeyStep) dan mouse (DragStep) -> berapa meter geser ke kiri/kanan.
        //   2. Posisi x baru = x lama + geseran. Wrap: keluar tepi kiri muncul di kanan, dan sebaliknya.
        //   3. Posisi y baru dengan rumus gerak + gravitasi (lihat penjelasan di bawah). Saat roket, pakai rumus roket.
        //   4. Kalau sedang TURUN, tanya spawner: adakah pijakan yang dilewati kaki di frame ini?
        //      Kalau ada -> Land (mendarat lalu memantul). Saat naik tidak dicek, jadi Nimbo bisa menembus
        //      pijakan dari bawah, seperti game lompat pada umumnya.
        //   5. Animasi badan (gepeng / melar / miring).
        public void Tick(float dt, PlatformSpawner spawner)
        {
            if (dt <= 0f) return;
            float keys = KeyStep(dt);
            float drag = DragStep(dt);

            Vector3 from = transform.position;
            Vector3 to = from;
            to.x = Wrap(from.x + keys + drag);

            if (InRocket) to.y = RocketAltitude(dt);
            else
            {
                // Rumus jatuh (gravitasi), dijalankan setiap frame.
                // Rumus fisika GLBB: y baru = y lama + v * t - 1/2 * g * t^2, lalu kecepatan dikurangi g * t.
                // Artinya setiap frame kecepatan naik makin kecil, sampai nol di puncak, lalu negatif (jatuh).
                // Contoh di 0 - 50 m (g = 22,22, kecepatan awal lompat v = 13,33 m/s), 60 frame per detik:
                //   frame 1 : v = 13,33 -> naik 0,22 m, v jadi 12,96
                //   ...       v terus berkurang 0,37 per frame
                //   detik 0,6: v = 0, Nimbo di puncak tepat 4 m di atas pijakan
                //   setelah itu v negatif, Nimbo turun lagi dengan lengkung yang sama.
                // Rumus ini memakai suku 1/2 * g * t^2, bukan sekadar y += v * t, supaya hasilnya tepat
                // walau panjang frame berbeda-beda. Lengkung lompatannya sama di laptop 30 fps maupun 144 fps.
                to.y = from.y + _velocity.y * dt - 0.5f * _gravity * dt * dt; // posisi tinggi baru
                _velocity.y -= _gravity * dt;                                  // gravitasi mengurangi kecepatan
            }
            transform.position = to;

            // Cek mendarat hanya saat Nimbo sedang turun (kecepatan <= 0).
            // Saat naik tidak dicek, sehingga Nimbo bisa menembus awan dari bawah lalu mendarat di atasnya.
            // Cara mendeteksinya ada di PlatformSpawner.FindLanding.
            if (!InRocket && _velocity.y <= 0f && spawner != null)
            {
                Platform hit = spawner.FindLanding(from.y, to.y, to.x, FootHalfWidth);
                if (hit != null) Land(hit);
            }
            Animate(dt);
        }

        /// <summary>Gerak diam di pijakan awal saat hitung mundur.</summary>
        public void TickIdle(float dt)
        {
            _stretch = Mathf.Sin(Time.time * 4f) * 0.05f;
            Animate(dt);
        }

        // Kontrol tombol A/D atau panah.
        // Ketukan singkat = geser pelan (55% kecepatan), ditahan 0,3 detik = melesat (135%).
        // _holdTime menghitung berapa lama tombol arah yang sama ditahan.
        // MoveTowards: kecepatan berubah bertahap (percepatan 110 m/s^2), tidak langsung loncat,
        // supaya gerak terasa halus tapi tetap responsif.
        private float KeyStep(float dt)
        {
            float steer = Mathf.Clamp(SteerOverride ?? Input.GetAxisRaw("Horizontal"), -1f, 1f);
            float direction = Mathf.Approximately(steer, 0f) ? 0f : Mathf.Sign(steer);
            _holdTime = direction != 0f && direction == _holdDirection ? _holdTime + dt : 0f;
            _holdDirection = direction;

            float pace = Mathf.Lerp(TapSpeed, HoldSpeed, _holdTime / HoldRampTime);
            _velocity.x = Mathf.MoveTowards(_velocity.x, steer * _runSpeed * pace, RunAcceleration * dt);
            return _velocity.x * dt;
        }

        // Kontrol mouse.
        // Yang dibaca adalah GERAKAN mouse ("Mouse X"), bukan posisi kursor (kursor dikunci di tengah).
        // Gerakan dikumpulkan di _dragBacklog, lalu dicicil maksimal 45 m/s supaya tidak loncat.
        // Sisa yang belum terkejar dibatasi 1,2 m: begitu tangan berhenti, Nimbo juga cepat berhenti.
        // _dragMute: 0,1 detik setelah kursor dikunci, gerakan diabaikan karena Unity mengirim lonjakan palsu.
        private float DragStep(float dt)
        {
            float input = DragOverride ?? Input.GetAxisRaw("Mouse X");
            if (_dragMute > 0f)
            {
                _dragMute -= dt;
                return 0f;
            }
            _dragBacklog += input * DragUnitsPerInput;
            float step = Mathf.Clamp(_dragBacklog, -MaxDragSpeed * dt, MaxDragSpeed * dt);
            _dragBacklog = Mathf.Clamp(_dragBacklog - step, -MaxDragBacklog, MaxDragBacklog);
            _dragSpeed = Mathf.Lerp(_dragSpeed, step / dt, 1f - Mathf.Exp(-20f * dt));
            return step;
        }

        // Mendarat dan memantul.
        // Kaki Nimbo diletakkan tepat di permukaan pijakan, tempo disesuaikan ketinggian baru,
        // lalu Nimbo dilompatkan lagi: 10 m kalau pegas, 4 m kalau biasa.
        // platform.Step() memberi tahu pijakan bahwa ia diinjak (melesak, atau mulai hancur kalau rapuh).
        // Bounced?.Invoke mengumumkan event supaya SkyJumpGame memutar suara dan partikel.
        private void Land(Platform platform)
        {
            Vector3 p = transform.position;
            // Kaki ditempelkan tepat ke permukaan. Di satu frame Nimbo bisa sudah turun sedikit di bawah
            // permukaan (misal 0,1 m); tanpa ini lompatan berikutnya dimulai dari tempat yang lebih rendah.
            p.y = platform.TopY;
            transform.position = p;
            // Kecepatan permainan hanya berganti saat mendarat, agar satu lompatan tidak berubah lengkungnya di udara.
            SetPaceFor(p.y);
            Jump(platform.Kind == PlatformKind.Spring ? SkyJumpRules.SpringHeight : SkyJumpRules.BounceHeight);
            platform.Step();
            Bounced?.Invoke(platform);
        }

        // Rumus kecepatan lompat: bagian kedua dari jaminan "setiap lompatan tepat 4 meter".
        // Fisika: benda yang dilempar ke atas dengan kecepatan v akan berhenti setelah naik h = v^2 / (2 * g).
        // Dibalik: supaya naik tepat setinggi height, kecepatan awalnya v = akar(2 * g * height).
        // Contoh dengan g dari SkyJumpRules.Gravity:
        //   Di 0 - 50 m : g = 22,22 -> v = akar(2 * 22,22 * 4) = 13,33 m/s -> tinggi = 13,33^2 / 44,44 = 4,00 m
        //   Di 500 m    : g = 45,35 -> v = akar(2 * 45,35 * 4) = 19,05 m/s -> tinggi = 19,05^2 / 90,70 = 4,00 m
        //   Pegas       : height = 10, di 0 - 50 m v = 21,08 m/s -> tinggi 10 m.
        // Jadi tingginya selalu tepat, karena g dan v dihitung dari tinggi yang sama.
        // Ringkasnya urutan jaminan 4 m:
        //   1. SkyJumpRules.Gravity : g dihitung dari tinggi 4 m dan waktu ke puncak.
        //   2. Jump (fungsi ini)    : v dihitung dari g dan tinggi 4 m.
        //   3. Tick                 : posisi dihitung dengan rumus GLBB setiap frame.
        // _stretch = -0.38 membuat badan Nimbo gepeng sesaat (hanya tampilan).
        private void Jump(float height)
        {
            _velocity.y = Mathf.Sqrt(2f * _gravity * height);
            _stretch = -0.38f;
            _stretchVelocity = 0f;
        }

        private void SetPaceFor(float altitude)
        {
            _gravity = SkyJumpRules.Gravity(altitude);
            _runSpeed = SkyJumpRules.RunSpeed(altitude);
        }

        // Gerak roket.
        // Selama roket, gravitasi tidak dipakai. Ketinggian mengikuti kurva smoothstep p*p*(3-2p):
        // mulai pelan, cepat di tengah, melambat di akhir. Total naik 100 m dalam 3,2 detik.
        // Setelah selesai, roket disembunyikan dan Nimbo jatuh biasa ke pijakan penyelamat.
        private float RocketAltitude(float dt)
        {
            float before = Altitude;
            _rocketTime += dt;
            float p = Mathf.Clamp01(_rocketTime / SkyJumpRules.RocketDuration);
            float y = _rocketFromY + SkyJumpRules.RocketHeight * p * p * (3f - 2f * p);
            _velocity.y = (y - before) / dt;
            if (p >= 1f)
            {
                _rocketTime = -1f;
                _velocity.y = 0f;
                _rocket.SetActive(false);
                RocketEnded?.Invoke();
            }
            return y;
        }

        // Tembus sisi layar.
        // Kalau x lewat 8,6 m di kanan, Nimbo dipindah ke kiri (dan sebaliknya). Perpindahannya tertutup
        // dinding awan di kedua sisi layar, jadi pemain tidak melihat Nimbo "teleport".
        private static float Wrap(float x)
        {
            if (x > SkyJumpRules.WrapX) return x - 2f * SkyJumpRules.WrapX;
            return x < -SkyJumpRules.WrapX ? x + 2f * SkyJumpRules.WrapX : x;
        }

        // Animasi Nimbo (squash and stretch).
        // Hanya tampilan, tidak memengaruhi fisika:
        //   - Gepeng saat mendarat, melar saat melesat, memakai pegas teredam (bergoyang lalu diam).
        //   - Tinggi dikali y, lebar dibagi akar(y), jadi "volume" badan terasa tetap.
        //   - Badan miring ke arah gerak, jambul di kepala tertinggal sedikit supaya terasa lembut.
        private void Animate(float dt)
        {
            if (dt > 0f)
            {
                // Pegas teredam: gepeng saat mendarat, melar saat melesat, lalu kembali ke bentuk asal.
                float target = Mathf.Clamp(Mathf.Abs(_velocity.y) * 0.011f, 0f, 0.24f);
                _stretchVelocity += ((target - _stretch) * 420f - _stretchVelocity * 24f) * dt;
                _stretch = Mathf.Clamp(_stretch + _stretchVelocity * dt, -0.45f, 0.45f);
            }
            float y = 1f + _stretch;
            float side = 1f / Mathf.Sqrt(y);
            _visual.localScale = new Vector3(side, y, side);

            float lean = Mathf.Clamp((_velocity.x + _dragSpeed) / _runSpeed, -1.4f, 1.4f);
            float blend = dt > 0f ? 1f - Mathf.Exp(-14f * dt) : 1f;
            _visual.localRotation = Quaternion.Slerp(_visual.localRotation, Quaternion.Euler(0f, -lean * 32f, -lean * 14f), blend);
            // Jambul tertinggal dari badan supaya Nimbo terasa lembut.
            float drag = Mathf.Clamp(-_velocity.y * 1.6f, -28f, 34f);
            _crest.localRotation = Quaternion.Slerp(_crest.localRotation, Quaternion.Euler(drag, 0f, lean * 30f), blend * 0.6f);
        }
    }
}
