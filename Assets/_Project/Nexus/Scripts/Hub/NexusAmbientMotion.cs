using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>Gerak idle kecil untuk objek hub: putar pelan + melayang naik-turun.</summary>
    public class NexusAmbientMotion : MonoBehaviour
    {
        [SerializeField] private float _spinDegreesPerSecond = 12f;
        [SerializeField] private float _floatAmplitude = 0.15f;
        [SerializeField] private float _floatPeriod = 4f;

        private Vector3 _basePos;

        private void Awake() => _basePos = transform.localPosition;

        private void Update()
        {
            transform.Rotate(0f, _spinDegreesPerSecond * Time.deltaTime, 0f, Space.World);
            float y = Mathf.Sin(Time.time * Mathf.PI * 2f / _floatPeriod) * _floatAmplitude;
            transform.localPosition = _basePos + Vector3.up * y;
        }
    }
}
