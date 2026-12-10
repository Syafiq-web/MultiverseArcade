using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>Penjaga kios: bernapas, dan menoleh ke pemain yang mendekat.</summary>
    public class KioskKeeper : MonoBehaviour
    {
        [SerializeField] private float _noticeRadius = 5f;
        [SerializeField] private float _maxTurn = 55f;

        private Transform _player;
        private Quaternion _rest;
        private float _phase;

        private void Start()
        {
            _rest = transform.rotation;
            _phase = transform.position.x; // dua penjaga tidak bernapas serempak
            if (NexusFlow.Instance != null) _player = NexusFlow.Instance.Wanderer.transform;
        }

        private void Update()
        {
            float breath = Mathf.Sin(Time.time * 2.2f + _phase) * 0.012f;
            transform.localScale = new Vector3(1f - breath * 0.5f, 1f + breath, 1f - breath * 0.5f);

            Quaternion target = _rest;
            if (_player != null)
            {
                Vector3 to = _player.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude < _noticeRadius * _noticeRadius && to.sqrMagnitude > 0.01f)
                    target = Quaternion.RotateTowards(_rest, Quaternion.LookRotation(to), _maxTurn);
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-4f * Time.deltaTime));
        }
    }
}
