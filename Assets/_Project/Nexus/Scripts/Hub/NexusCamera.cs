using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Kamera hub: orbit orang ketiga yang diputar mouse, zoom dengan scroll, mendekat bila terhalang,
    /// orbit lebar untuk Title, dan pose override untuk sinematik portal.
    /// </summary>
    public class NexusCamera : MonoBehaviour
    {
        private const float MinPitch = 4f;
        private const float MaxPitch = 62f;

        [SerializeField] private Transform _target;
        [Tooltip("AudioListener di posisi pemain: volume portal mengikuti jarak pemain, bukan jarak kamera.")]
        [SerializeField] private Transform _ears;
        [SerializeField] private float _pitch = 20f;
        [SerializeField] private float _distance = 6.2f;
        [SerializeField] private float _minDistance = 3.2f;
        [SerializeField] private float _maxDistance = 10f;
        [SerializeField] private float _eyeHeight = 1.25f;
        [SerializeField] private float _smoothTime = 0.09f;
        [SerializeField] private float _sensitivity = 2.2f;
        [Tooltip("Porsi jarak pemain->portal yang dipakai sebagai titik fokus saat dekat portal.")]
        [SerializeField, Range(0f, 1f)] private float _portalFraming = 0.18f;

        [Header("Title orbit")]
        [SerializeField] private float _titleDistance = 27f;
        [SerializeField] private float _titlePitch = 18f;
        [SerializeField] private float _titleOrbitSpeed = 4f;

        private readonly RaycastHit[] _hits = new RaycastHit[8];
        private Vector3 _focus;
        private Vector3 _focusVel;
        private Vector3 _frameOffset;
        private Vector3 _frameVel;
        private float _yaw, _yawTarget;
        private float _pitchNow, _pitchTarget;
        private float _zoom, _zoomTarget;
        private float _clearance;
        private float _titleBlend; // 1 = penuh di orbit title
        private Transform _framePortal;
        private float _frameFraction;
        private float _muteLookUntil;
        private bool _lookEnabled;
        private bool _titleMode;

        // Override pose untuk sinematik (Portal Dive). Blend 0 = kamera normal, 1 = pose override penuh.
        private Vector3 _overridePos;
        private Quaternion _overrideRot;
        private float _overrideBlend;

        public float Yaw => _yaw;

        public bool TitleMode
        {
            get => _titleMode;
            set
            {
                // Keluar dari Title: berhenti di arah utara terdekat, bukan memutar balik berkali-kali.
                if (_titleMode && !value) _yawTarget = Mathf.Round(_yaw / 360f) * 360f;
                _titleMode = value;
            }
        }

        /// <summary>Mouse memutar kamera. Dimatikan selama Title, panel, dan sinematik.</summary>
        public bool LookEnabled
        {
            get => _lookEnabled;
            set
            {
                // Mengunci kursor memindahkannya ke tengah layar; lompatan itu bukan gerakan pemain.
                if (value && !_lookEnabled) _muteLookUntil = Time.unscaledTime + 0.1f;
                _lookEnabled = value;
            }
        }

        public void Configure(Transform target, Transform ears)
        {
            _target = target;
            _ears = ears;
        }

        /// <summary>Portal yang sedang didekati; null bila tidak ada.</summary>
        public void SetFramingTarget(Transform portal) => SetFramingTarget(portal, _portalFraming);

        /// <summary>fraction 0..1: seberapa jauh titik fokus digeser dari pemain ke target (mis. lirikan ke Core).</summary>
        public void SetFramingTarget(Transform target, float fraction)
        {
            _framePortal = target;
            _frameFraction = fraction;
        }

        public void SetOverride(Vector3 position, Quaternion rotation, float blend)
        {
            _overridePos = position;
            _overrideRot = rotation;
            _overrideBlend = Mathf.Clamp01(blend);
        }

        public void ClearOverride() => _overrideBlend = 0f;

        /// <summary>Putaran manual dalam derajat; dipakai input mouse dan test.</summary>
        public void Rotate(float yaw, float pitch)
        {
            _yawTarget += yaw;
            _pitchTarget = Mathf.Clamp(_pitchTarget - pitch, MinPitch, MaxPitch);
        }

        public void SnapToTarget()
        {
            if (_target == null) return;
            _focus = _target.position;
            _focusVel = _frameOffset = _frameVel = Vector3.zero;
            _clearance = _zoom;
            Apply(0f);
        }

        /// <summary>Pindah seketika dan menghadap arah tertentu (muncul di depan portal).</summary>
        public void SnapToTarget(Vector3 lookDirection)
        {
            _yaw = _yawTarget = Mathf.Atan2(lookDirection.x, lookDirection.z) * Mathf.Rad2Deg;
            _pitchNow = _pitchTarget = _pitch;
            SnapToTarget();
        }

        private void Awake()
        {
            _pitchNow = _pitchTarget = _pitch;
            _zoom = _zoomTarget = _clearance = _distance;
        }

        private void Start()
        {
            _titleBlend = TitleMode ? 1f : 0f;
            Apply(0f);
        }

        private void LateUpdate()
        {
            if (_target == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (LookEnabled && Time.unscaledTime >= _muteLookUntil)
            {
                Rotate(Input.GetAxisRaw("Mouse X") * _sensitivity, Input.GetAxisRaw("Mouse Y") * _sensitivity * 0.8f);
                _zoomTarget = Mathf.Clamp(_zoomTarget - Input.mouseScrollDelta.y * 0.7f, _minDistance, _maxDistance);
            }

            _focus = Vector3.SmoothDamp(_focus, _target.position, ref _focusVel, _smoothTime);
            // Geseran ke portal diredam terpisah dan lebih lambat; digabung, kamera tersentak di batas radius portal.
            Vector3 offset = _framePortal != null ? (_framePortal.position - _target.position) * _frameFraction : Vector3.zero;
            _frameOffset = Vector3.SmoothDamp(_frameOffset, offset, ref _frameVel, 0.45f);

            // Blend title -> gameplay dengan easing eksponensial, bukan potongan instan.
            _titleBlend = Mathf.Lerp(_titleBlend, TitleMode ? 1f : 0f, Damp(2.8f, dt));
            if (TitleMode) _yaw = _yawTarget = _yaw + _titleOrbitSpeed * dt;
            else _yaw = Mathf.Lerp(_yaw, _yawTarget, Damp(Mathf.Lerp(22f, 3f, Mathf.Clamp01(_titleBlend * 3f)), dt));
            _pitchNow = Mathf.Lerp(_pitchNow, _pitchTarget, Damp(22f, dt));
            _zoom = Mathf.Lerp(_zoom, _zoomTarget, Damp(9f, dt));

            Apply(dt);
        }

        private void Apply(float dt)
        {
            Quaternion rot = Quaternion.Euler(Mathf.Lerp(_pitchNow, _titlePitch, _titleBlend), _yaw, 0f);
            Vector3 focus = _focus + _frameOffset + Vector3.up * _eyeHeight;

            // Mendekat cepat saat terhalang, mundur lagi pelan.
            float clear = FreeDistance(focus, rot * Vector3.back, _zoom);
            _clearance = dt <= 0f ? clear : Mathf.Lerp(_clearance, clear, Damp(clear < _clearance ? 24f : 5f, dt));

            Vector3 pivot = Vector3.Lerp(focus, new Vector3(0f, 2.5f, 0f), _titleBlend);
            float dist = Mathf.Lerp(Mathf.Min(_clearance, _zoom), _titleDistance, _titleBlend);
            Vector3 pos = pivot + rot * Vector3.back * dist;
            if (_overrideBlend > 0f)
            {
                pos = Vector3.Lerp(pos, _overridePos, _overrideBlend);
                rot = Quaternion.Slerp(rot, _overrideRot, _overrideBlend);
            }
            transform.SetPositionAndRotation(pos, rot);
            if (_ears != null) _ears.SetPositionAndRotation(Vector3.Lerp(focus, pos, _titleBlend), rot);
        }

        private float FreeDistance(Vector3 from, Vector3 dir, float max)
        {
            int n = Physics.SphereCastNonAlloc(from, 0.22f, dir, _hits, max, ~0, QueryTriggerInteraction.Ignore);
            float best = max;
            for (int i = 0; i < n; i++)
            {
                // distance 0 = sudah bersentuhan sejak awal (mis. collider pemain sendiri).
                if (_hits[i].distance <= 0f || _hits[i].transform == _target) continue;
                best = Mathf.Min(best, _hits[i].distance);
            }
            return Mathf.Max(1.2f, best);
        }

        private static float Damp(float rate, float dt) => 1f - Mathf.Exp(-rate * dt);
    }
}
