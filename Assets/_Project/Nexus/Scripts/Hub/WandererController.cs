using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Avatar hub (GDD v3.0 bagian 5). Kecepatan dan arah hadap sama-sama diredam (SmoothDamp),
    /// gerak relatif terhadap kamera. Input lama (Horizontal/Vertical) sesuai DEC-001.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class WandererController : MonoBehaviour
    {
        // Satu frame yang tersendat (mis. aset baru dimuat) tidak boleh berubah jadi lompatan posisi.
        private const float MaxStep = 1f / 20f;

        [Header("Movement")]
        [SerializeField] private float _maxSpeed = 5.2f;
        [SerializeField] private float _accelTime = 0.11f;
        [SerializeField] private float _decelTime = 0.09f;
        [SerializeField] private float _turnTime = 0.085f;
        [SerializeField] private float _gravity = -25f;
        [Tooltip("Radius area jalan platform; pemain dijaga tetap di dalamnya.")]
        [SerializeField] private float _walkRadius = 16.8f;

        [Header("Visual")]
        [SerializeField] private Transform _visual;
        [SerializeField] private ChibiRig _rig;

        private CharacterController _cc;
        private Transform _cam;
        private Vector3 _velocity;
        private Vector3 _velocityRef;
        private float _verticalSpeed;
        private float _yaw;
        private float _yawVel;
        private Vector3 _visualBasePos;
        private Vector3 _lastPos;
        private float _stepOffset; // selisih tinggi yang masih diredam setelah naik/turun undakan
        private float _squash;

        public bool InputLocked { get; set; }
        /// <summary>Sinematik mengendalikan transform langsung; fisika dan input dimatikan.</summary>
        public bool Scripted { get; private set; }
        public Transform Visual => _visual;
        public Vector3 Velocity => _velocity;
        public float MaxSpeed => _maxSpeed;

        /// <summary>Pengali skala visual untuk sinematik (Portal Dive mengecilkan Wanderer).</summary>
        public float VisualScale { get; set; } = 1f;

        /// <summary>Pengganti keyboard untuk test: x = kanan, y = maju, relatif kamera.</summary>
        public Vector2? MoveOverride { get; set; }

        public void Configure(Transform visual, ChibiRig rig)
        {
            _visual = visual;
            _rig = rig;
        }

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (_visual != null) _visualBasePos = _visual.localPosition;
            ResetMotion();
        }

        private void OnEnable() { if (_rig != null) _rig.Stepped += PlayStep; }
        private void OnDisable() { if (_rig != null) _rig.Stepped -= PlayStep; }

        private void PlayStep() => NexusSfx.Play(NexusCue.Footstep, Random.Range(0.75f, 1f));

        public void SetScripted(bool scripted)
        {
            Scripted = scripted;
            _cc.enabled = !scripted;
            ResetMotion();
        }

        /// <summary>Hentakan mendarat: badan memipih lalu memantul kembali.</summary>
        public void Squash(float amount = 1f) => _squash = Mathf.Max(_squash, amount);

        /// <summary>Pindah instan (spawn/return). CharacterController harus dimatikan sesaat.</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            _cc.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            _cc.enabled = true;
            ResetMotion();
        }

        private void ResetMotion()
        {
            _velocity = _velocityRef = Vector3.zero;
            _verticalSpeed = 0f;
            _yaw = transform.eulerAngles.y;
            _yawVel = 0f;
            _stepOffset = 0f;
            _lastPos = transform.position;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, MaxStep);
            if (dt <= 0f) return;

            if (Scripted) AnimateScripted(dt);
            else Move(dt);

            AnimateVisual(dt);
            _lastPos = transform.position;
        }

        private void Move(float dt)
        {
            Vector3 input = InputLocked ? Vector3.zero : ReadInput();
            bool moving = input.sqrMagnitude > 0.0001f;
            _velocity = Vector3.SmoothDamp(_velocity, input * _maxSpeed, ref _velocityRef, moving ? _accelTime : _decelTime, Mathf.Infinity, dt);
            if (!moving && _velocity.sqrMagnitude < 0.0004f) _velocity = _velocityRef = Vector3.zero;

            SlideAlongEdge(dt);
            float groundY = transform.position.y;
            _verticalSpeed = _cc.isGrounded ? -2f : _verticalSpeed + _gravity * dt;
            _cc.Move((_velocity + Vector3.up * _verticalSpeed) * dt);

            // Undakan plinth menaikkan collider seketika; badan menyusul pelan supaya tidak melompat.
            float rise = transform.position.y - groundY;
            if (Mathf.Abs(rise) > 0.02f) _stepOffset = Mathf.Clamp(_stepOffset - rise, -0.4f, 0.4f);

            // Berputar ke arah tombol, bukan ke arah kecepatan: badan merespons sejak frame pertama.
            if (moving)
                _yaw = Mathf.SmoothDampAngle(_yaw, Mathf.Atan2(input.x, input.z) * Mathf.Rad2Deg, ref _yawVel, _turnTime, 900f, dt);
            else
                _yawVel = Mathf.MoveTowards(_yawVel, 0f, 4000f * dt);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            // Kecepatan nyata, bukan kecepatan yang diminta: menabrak pilar tidak membuat kaki lari di tempat.
            Vector3 moved = transform.position - _lastPos;
            moved.y = 0f;
            if (_rig != null) _rig.Tick(Mathf.Clamp01(moved.magnitude / dt / _maxSpeed), _yawVel / 360f, false, dt);
        }

        private void AnimateScripted(float dt)
        {
            _yaw = transform.eulerAngles.y;
            if (_rig == null) return;
            Vector3 moved = transform.position - _lastPos;
            bool airborne = transform.position.y > 0.2f;
            moved.y = 0f;
            _rig.Tick(airborne ? 0f : Mathf.Clamp01(moved.magnitude / dt / _maxSpeed), 0f, airborne, dt);
        }

        private Vector3 ReadInput()
        {
            Vector2 raw = MoveOverride ?? new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            var dir = Vector3.ClampMagnitude(new Vector3(raw.x, 0f, raw.y), 1f);

            // Gerak relatif terhadap arah hadap kamera (yaw saja), supaya "atas" selalu menjauh dari kamera.
            if (_cam == null && Camera.main != null) _cam = Camera.main.transform;
            return _cam == null ? dir : Quaternion.Euler(0f, _cam.eulerAngles.y, 0f) * dir;
        }

        // Komponen kecepatan yang menembus tepi dibuang sebelum bergerak, jadi pemain meluncur menyusuri tepi
        // tanpa dipindah paksa setiap frame (penyebab getaran di versi lama).
        private void SlideAlongEdge(float dt)
        {
            Vector3 next = transform.position + _velocity * dt;
            next.y = 0f;
            float r = next.magnitude;
            if (r <= _walkRadius) return;

            Vector3 outward = next / r;
            Vector3 clamped = outward * _walkRadius;
            Vector3 here = transform.position;
            _velocity = new Vector3(clamped.x - here.x, 0f, clamped.z - here.z) / dt;
            _velocity = Vector3.ClampMagnitude(_velocity, _maxSpeed);
            float push = Vector3.Dot(_velocityRef, outward);
            if (push > 0f) _velocityRef -= outward * push;
        }

        private void AnimateVisual(float dt)
        {
            if (_visual == null) return;
            _stepOffset = Mathf.Lerp(_stepOffset, 0f, 1f - Mathf.Exp(-14f * dt));
            _visual.localPosition = _visualBasePos + Vector3.up * _stepOffset;

            // Squash saat mendarat: memipih lalu kembali (ease-out kuadrat), volume kira-kira tetap.
            _squash = Mathf.MoveTowards(_squash, 0f, dt * 4f);
            float sq = _squash * _squash * 0.28f;
            _visual.localScale = new Vector3(1f + sq * 0.6f, 1f - sq, 1f + sq * 0.6f) * Mathf.Max(0.001f, VisualScale);
        }
    }
}
