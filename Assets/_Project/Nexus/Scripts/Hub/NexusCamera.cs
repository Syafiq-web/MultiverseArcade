using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Kamera hub (GDD v3.0 bagian 5): follow 3/4 dengan sudut tetap, SmoothDamp,
    /// framing portal saat pemain mendekat, dan orbit lebar untuk Title.
    /// </summary>
    public class NexusCamera : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [SerializeField] private float _pitch = 35f;
        [SerializeField] private float _distance = 8f;
        [SerializeField] private float _smoothTime = 0.15f;
        [Tooltip("Porsi jarak pemain->portal yang dipakai sebagai titik fokus saat dekat portal.")]
        [SerializeField, Range(0f, 1f)] private float _portalFraming = 0.35f;

        [Header("Title orbit")]
        [SerializeField] private float _titleDistance = 26f;
        [SerializeField] private float _titlePitch = 28f;
        [SerializeField] private float _titleOrbitSpeed = 4f;

        private Vector3 _focus;
        private Vector3 _focusVel;
        private float _yaw;
        private float _titleBlend = 0f; // 1 = penuh di orbit title
        private Transform _framePortal;
        private float _frameFraction;

        // Override pose untuk sinematik (Portal Dive). Blend 0 = kamera normal, 1 = pose override penuh.
        private Vector3 _overridePos;
        private Quaternion _overrideRot;
        private float _overrideBlend;

        public bool TitleMode { get; set; }

        public void Configure(Transform target) => _target = target;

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

        public void SnapToTarget()
        {
            if (_target == null) return;
            _focus = _target.position;
            _focusVel = Vector3.zero;
            Apply();
        }

        private void Start()
        {
            _titleBlend = TitleMode ? 1f : 0f;
            SnapToTarget();
        }

        private void LateUpdate()
        {
            if (_target == null) return;

            Vector3 desired = _target.position;
            if (_framePortal != null)
                desired = Vector3.Lerp(desired, _framePortal.position, _frameFraction);

            _focus = Vector3.SmoothDamp(_focus, desired, ref _focusVel, _smoothTime);

            // Blend title -> gameplay dengan easing eksponensial, bukan potongan instan.
            float blendTarget = TitleMode ? 1f : 0f;
            _titleBlend = Mathf.Lerp(_titleBlend, blendTarget, 1f - Mathf.Exp(-2.5f * Time.deltaTime));
            if (TitleMode) _yaw += _titleOrbitSpeed * Time.deltaTime;
            else _yaw = Mathf.LerpAngle(_yaw, 0f, 1f - Mathf.Exp(-2.5f * Time.deltaTime));

            Apply();
        }

        private void Apply()
        {
            float pitch = Mathf.Lerp(_pitch, _titlePitch, _titleBlend);
            float dist = Mathf.Lerp(_distance, _titleDistance, _titleBlend);
            Vector3 pivot = Vector3.Lerp(_focus, Vector3.zero, _titleBlend);

            Quaternion rot = Quaternion.Euler(pitch, _yaw, 0f);
            Vector3 pos = pivot - rot * Vector3.forward * dist + Vector3.up * 0.8f;
            if (_overrideBlend > 0f)
            {
                pos = Vector3.Lerp(pos, _overridePos, _overrideBlend);
                rot = Quaternion.Slerp(rot, _overrideRot, _overrideBlend);
            }
            transform.SetPositionAndRotation(pos, rot);
        }
    }
}
