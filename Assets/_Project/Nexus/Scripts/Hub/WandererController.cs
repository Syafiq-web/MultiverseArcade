using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Avatar hub (GDD v3.0 bagian 5). CharacterController + akselerasi/deselerasi terkontrol,
    /// rotasi halus, dan lean visual. Input lama (Horizontal/Vertical) sesuai DEC-001.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class WandererController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float _maxSpeed = 5f;
        [SerializeField] private float _accelTime = 0.08f;
        [SerializeField] private float _decelTime = 0.06f;
        [SerializeField] private float _turnSpeed = 720f;
        [SerializeField] private float _gravity = -25f;
        [Tooltip("Radius area jalan platform; pemain dijaga tetap di dalamnya.")]
        [SerializeField] private float _walkRadius = 12f;

        [Header("Visual")]
        [SerializeField] private Transform _visual;
        [SerializeField] private float _leanAngle = 10f;
        [SerializeField] private float _bobHeight = 0.04f;

        private CharacterController _cc;
        private Vector3 _velocity;
        private Vector3 _prevVelocity;
        private float _verticalSpeed;
        private Vector3 _visualBasePos;
        private float _bobPhase;

        public bool InputLocked { get; set; }
        public Vector3 Velocity => _velocity;

        public void Configure(Transform visual) => _visual = visual;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (_visual != null) _visualBasePos = _visual.localPosition;
        }

        /// <summary>Pindah instan (spawn/return). CharacterController harus dimatikan sesaat.</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            _cc.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            _cc.enabled = true;
            _velocity = Vector3.zero;
            _prevVelocity = Vector3.zero;
        }

        private void Update()
        {
            Vector3 input = InputLocked ? Vector3.zero : ReadInput();
            Vector3 target = input * _maxSpeed;

            // Akselerasi: waktu dari diam ke kecepatan penuh = _accelTime; deselerasi lebih tajam agar berhenti terasa pasti.
            float rate = _maxSpeed / (target.sqrMagnitude > 0.0001f ? _accelTime : _decelTime);
            _velocity = Vector3.MoveTowards(_velocity, target, rate * Time.deltaTime);

            _verticalSpeed = _cc.isGrounded ? -1f : _verticalSpeed + _gravity * Time.deltaTime;
            _cc.Move((_velocity + Vector3.up * _verticalSpeed) * Time.deltaTime);
            KeepInsidePlatform();

            if (_velocity.sqrMagnitude > 0.04f)
            {
                Quaternion look = Quaternion.LookRotation(new Vector3(_velocity.x, 0f, _velocity.z));
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, _turnSpeed * Time.deltaTime);
            }

            AnimateVisual();
            _prevVelocity = _velocity;
        }

        private Vector3 ReadInput()
        {
            Vector3 raw = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            raw = Vector3.ClampMagnitude(raw, 1f);

            // Gerak relatif terhadap arah hadap kamera (yaw saja), supaya "atas" selalu menjauh dari kamera.
            var cam = Camera.main;
            if (cam == null) return raw;
            float yaw = cam.transform.eulerAngles.y;
            return Quaternion.Euler(0f, yaw, 0f) * raw;
        }

        private void KeepInsidePlatform()
        {
            Vector3 flat = new Vector3(transform.position.x, 0f, transform.position.z);
            if (flat.magnitude <= _walkRadius) return;

            Vector3 clamped = flat.normalized * _walkRadius;
            _cc.enabled = false;
            transform.position = new Vector3(clamped.x, transform.position.y, clamped.z);
            _cc.enabled = true;
            // Buang komponen kecepatan yang menembus tepi agar tidak "menempel" bergetar.
            _velocity -= Vector3.Project(_velocity, flat.normalized);
        }

        private void AnimateVisual()
        {
            if (_visual == null) return;

            // Lean: miring ke arah akselerasi lokal, memberi bobot pada start/stop dan belokan.
            Vector3 accel = (_velocity - _prevVelocity) / Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 localAccel = Vector3.ClampMagnitude(transform.InverseTransformDirection(accel) / (_maxSpeed / _accelTime), 1f);
            Quaternion targetLean = Quaternion.Euler(localAccel.z * _leanAngle, 0f, -localAccel.x * _leanAngle);
            _visual.localRotation = Quaternion.Slerp(_visual.localRotation, targetLean, 1f - Mathf.Exp(-12f * Time.deltaTime));

            // Bob langkah saat bergerak, napas pelan saat diam.
            float speed01 = _velocity.magnitude / _maxSpeed;
            _bobPhase += Time.deltaTime * Mathf.Lerp(2f, 12f, speed01);
            float bob = Mathf.Lerp(_bobHeight * 0.4f, _bobHeight * 2.5f, speed01) * Mathf.Abs(Mathf.Sin(_bobPhase));
            _visual.localPosition = _visualBasePos + Vector3.up * bob;
        }
    }
}
