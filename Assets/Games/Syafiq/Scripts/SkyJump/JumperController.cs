using System;
using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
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
                to.y = from.y + _velocity.y * dt - 0.5f * _gravity * dt * dt;
                _velocity.y -= _gravity * dt;
            }
            transform.position = to;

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

        private void Land(Platform platform)
        {
            Vector3 p = transform.position;
            p.y = platform.TopY;
            transform.position = p;
            // Kecepatan permainan hanya berganti saat mendarat, agar satu lompatan tidak berubah lengkungnya di udara.
            SetPaceFor(p.y);
            Jump(platform.Kind == PlatformKind.Spring ? SkyJumpRules.SpringHeight : SkyJumpRules.BounceHeight);
            platform.Step();
            Bounced?.Invoke(platform);
        }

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

        private static float Wrap(float x)
        {
            if (x > SkyJumpRules.WrapX) return x - 2f * SkyJumpRules.WrapX;
            return x < -SkyJumpRules.WrapX ? x + 2f * SkyJumpRules.WrapX : x;
        }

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
