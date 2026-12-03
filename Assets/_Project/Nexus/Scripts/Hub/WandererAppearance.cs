using MultiverseArcade.Core;
using MultiverseArcade.Nexus.Meta;
using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>
    /// Menerapkan kosmetik yang dipakai ke Wanderer: warna badan, jejak, dan headgear greybox.
    /// Bentuk headgear dibangun dari primitive; diganti model asli saat art pass M5.
    /// </summary>
    public class WandererAppearance : MonoBehaviour
    {
        [SerializeField] private Renderer _body;
        [SerializeField] private Transform _headAnchor;
        [SerializeField] private TrailRenderer _trail;
        [Tooltip("Material ber-_EMISSION untuk headgear; warna diatur lewat MaterialPropertyBlock.")]
        [SerializeField] private Material _accentMaterial;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int GltfBaseColorId = Shader.PropertyToID("baseColorFactor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private int _bodyColorId = BaseColorId;
        private Color _defaultBody = Color.white;
        private bool _captured;
        private GameObject _headgear;
        private MaterialPropertyBlock _mpb;

        public void Configure(Renderer body, Transform headAnchor, TrailRenderer trail, Material accentMaterial)
        {
            _body = body;
            _headAnchor = headAnchor;
            _trail = trail;
            _accentMaterial = accentMaterial;
        }

        public HeadgearShape CurrentHeadgear { get; private set; }
        [field: SerializeField] public float BodyTintStrength { get; set; } = 1f;

        public void Apply(SaveData data, CosmeticCatalog catalog)
        {
            _mpb ??= new MaterialPropertyBlock();
            if (!_captured && _body != null)
            {
                var mat = _body.sharedMaterial;
                _bodyColorId = mat.HasProperty(BaseColorId) ? BaseColorId
                    : (mat.HasProperty(GltfBaseColorId) ? GltfBaseColorId : BaseColorId);
                _defaultBody = mat.HasProperty(_bodyColorId) ? mat.GetColor(_bodyColorId) : Color.white;
                _captured = true;
            }

            var bodyItem = WalletService.GetEquipped(data, catalog, CosmeticCategory.BodyColor);
            if (_body != null)
            {
                _body.GetPropertyBlock(_mpb);
                _mpb.SetColor(_bodyColorId, bodyItem != null ? Color.Lerp(_defaultBody, bodyItem.color, BodyTintStrength) : _defaultBody);
                _body.SetPropertyBlock(_mpb);
            }

            var trailItem = WalletService.GetEquipped(data, catalog, CosmeticCategory.Trail);
            if (_trail != null)
            {
                _trail.emitting = trailItem != null;
                if (trailItem == null) _trail.Clear();
                else
                {
                    var c = trailItem.color;
                    _trail.startColor = new Color(c.r, c.g, c.b, 0.85f);
                    _trail.endColor = new Color(c.r, c.g, c.b, 0f);
                }
            }

            var headItem = WalletService.GetEquipped(data, catalog, CosmeticCategory.Headgear);
            BuildHeadgear(headItem != null ? headItem.headgear : HeadgearShape.None, headItem != null ? headItem.color : Color.white);
        }

        private void BuildHeadgear(HeadgearShape shape, Color color)
        {
            if (_headgear != null) Destroy(_headgear);
            CurrentHeadgear = shape;
            if (shape == HeadgearShape.None || _headAnchor == null) return;

            _headgear = new GameObject($"Headgear_{shape}");
            _headgear.transform.SetParent(_headAnchor, false);

            switch (shape)
            {
                case HeadgearShape.Crown:
                    Part(PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0f), new Vector3(0.4f, 0.05f, 0.4f), color);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.PI * 2f / 5f;
                        Part(PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * 0.16f, 0.14f, Mathf.Sin(a) * 0.16f), new Vector3(0.07f, 0.16f, 0.07f), color)
                            .transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                    }
                    break;
                case HeadgearShape.Antenna:
                    Part(PrimitiveType.Cylinder, new Vector3(0f, 0.18f, 0f), new Vector3(0.035f, 0.18f, 0.035f), color * 0.7f);
                    Part(PrimitiveType.Sphere, new Vector3(0f, 0.4f, 0f), Vector3.one * 0.11f, color, glow: true);
                    break;
                case HeadgearShape.Halo:
                    for (int i = 0; i < 10; i++)
                    {
                        float a = i * Mathf.PI * 2f / 10f;
                        Part(PrimitiveType.Sphere, new Vector3(Mathf.Cos(a) * 0.24f, 0.32f, Mathf.Sin(a) * 0.24f), Vector3.one * 0.075f, color, glow: true);
                    }
                    break;
                case HeadgearShape.Horns:
                    Part(PrimitiveType.Cube, new Vector3(-0.17f, 0.1f, 0.02f), new Vector3(0.07f, 0.24f, 0.07f), color)
                        .transform.localRotation = Quaternion.Euler(0f, 0f, 28f);
                    Part(PrimitiveType.Cube, new Vector3(0.17f, 0.1f, 0.02f), new Vector3(0.07f, 0.24f, 0.07f), color)
                        .transform.localRotation = Quaternion.Euler(0f, 0f, -28f);
                    break;
            }
        }

        private GameObject Part(PrimitiveType type, Vector3 pos, Vector3 scale, Color color, bool glow = false)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_headgear.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (_accentMaterial != null) r.sharedMaterial = _accentMaterial;
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, color);
            _mpb.SetColor(EmissionId, glow ? color * 2f : color * 0.25f);
            r.SetPropertyBlock(_mpb);
            return go;
        }
    }
}
