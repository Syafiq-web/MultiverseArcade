using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    /// <summary>
    /// Kamera yang hanya naik, ditambah dinding awan di kedua sisi dan warna langit menurut ketinggian.
    /// </summary>
    public class SkyCamera : MonoBehaviour
    {
        private const float SmoothTime = 0.08f;
        private const float StartY = 4.2f;
        private const float LookAhead = 0.6f;

        // Warna langit di ketinggian 0, 50, 150, 300, 500 m.
        private static readonly float[] ZoneAltitudes = { 0f, 50f, 150f, 300f, 500f };

        [SerializeField] private Camera _camera;
        [SerializeField] private Color[] _skyColors;
        [SerializeField] private Transform[] _bankClouds;
        [SerializeField] private float _bankSpan;
        [SerializeField] private Renderer[] _bankRenderers;
        [SerializeField] private Renderer[] _wallRenderers;

        private MaterialPropertyBlock _block;
        private Vector3[] _bankStart;
        private float _velocity;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public float HalfHeight => Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * -transform.position.z;
        public float Bottom => transform.position.y - HalfHeight;
        public float Top => transform.position.y + HalfHeight;
        public float Altitude => transform.position.y - StartY;

        public void Configure(Camera cam, Color[] skyColors, Transform[] bankClouds, float bankSpan,
            Renderer[] bankRenderers, Renderer[] wallRenderers)
        {
            _camera = cam;
            _skyColors = skyColors;
            _bankClouds = bankClouds;
            _bankSpan = bankSpan;
            _bankRenderers = bankRenderers;
            _wallRenderers = wallRenderers;
        }

        public void ResetView()
        {
            if (_bankStart == null)
            {
                _block = new MaterialPropertyBlock();
                _bankStart = new Vector3[_bankClouds.Length];
                for (int i = 0; i < _bankClouds.Length; i++) _bankStart[i] = _bankClouds[i].position;
            }
            for (int i = 0; i < _bankClouds.Length; i++) _bankClouds[i].position = _bankStart[i];
            _velocity = 0f;
            SetY(StartY);
        }

        public void Follow(float targetY, float dt)
        {
            if (dt <= 0f) return;
            float y = transform.position.y;
            float goal = Mathf.Max(y, targetY + LookAhead);
            SetY(Mathf.Max(y, Mathf.SmoothDamp(y, goal, ref _velocity, SmoothTime, Mathf.Infinity, dt)));
        }

        private void SetY(float y)
        {
            Vector3 p = transform.position;
            p.y = y;
            transform.position = p;

            foreach (var cloud in _bankClouds)
            {
                Vector3 c = cloud.position;
                while (c.y < y - _bankSpan * 0.5f) c.y += _bankSpan;
                cloud.position = c;
            }
            ApplySky(SkyColor(y - StartY));
        }

        private Color SkyColor(float altitude)
        {
            for (int i = ZoneAltitudes.Length - 1; i > 0; i--)
                if (altitude >= ZoneAltitudes[i - 1])
                    return Color.Lerp(_skyColors[i - 1], _skyColors[i],
                        Mathf.InverseLerp(ZoneAltitudes[i - 1], ZoneAltitudes[i], altitude));
            return _skyColors[0];
        }

        private void ApplySky(Color sky)
        {
            _camera.backgroundColor = sky;
            // Dinding sewarna langit: tetap menutupi Nimbo saat pindah sisi, tapi tepinya tidak terlihat sebagai garis.
            Tint(_wallRenderers, sky);
            Tint(_bankRenderers, Color.Lerp(sky, Color.white, 0.28f));
        }

        private void Tint(Renderer[] renderers, Color color)
        {
            _block.SetColor(BaseColor, color);
            foreach (var r in renderers) r.SetPropertyBlock(_block);
        }
    }
}
