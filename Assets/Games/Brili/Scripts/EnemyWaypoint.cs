using UnityEngine;

namespace MultiverseArcade.Brili
{
    /// <summary>
    /// Menggerakkan musuh mengikuti urutan titik Waypoints menuju Castle Gate.
    /// Mengurangi Castle HP jika berhasil lolos sampai titik akhir.
    /// </summary>
    public class EnemyWaypoint : MonoBehaviour
    {
        [Header("Statistik Musuh")]
        [SerializeField] private float moveSpeed = 3.5f;
        [SerializeField] private int maxHp = 30;
        [SerializeField] private int coinReward = 15;
        [SerializeField] private int scoreReward = 20;
        [SerializeField] private int castleDamage = 1;

        private Transform[] _waypoints;
        private int _waypointIndex;
        private int _currentHp;
        private bool _isDead;

        public void Setup(Transform[] waypoints)
        {
            _waypoints = waypoints;
            _waypointIndex = 0;
            _currentHp = maxHp;
            _isDead = false;

            if (_waypoints != null && _waypoints.Length > 0)
            {
                transform.position = _waypoints[0].position;
                _waypointIndex = _waypoints.Length > 1 ? 1 : 0;
            }
        }

        private void Update()
        {
            if (_isDead || _waypoints == null || _waypoints.Length == 0) return;

            Transform targetPoint = _waypoints[_waypointIndex];
            Vector3 direction = targetPoint.position - transform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude > 0.001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, 10f * Time.deltaTime);
            }

            transform.position = Vector3.MoveTowards(
                transform.position,
                targetPoint.position,
                moveSpeed * Time.deltaTime
            );

            if (Vector3.Distance(transform.position, targetPoint.position) < 0.1f)
            {
                _waypointIndex++;
                if (_waypointIndex >= _waypoints.Length)
                {
                    ReachCastleGate();
                }
            }
        }

        public void TakeDamage(int damage)
        {
            if (_isDead) return;

            _currentHp -= damage;
            if (_currentHp <= 0)
            {
                _isDead = true;
                if (CastleDefenseManager.Instance != null)
                {
                    CastleDefenseManager.Instance.OnEnemyEliminated(coinReward, scoreReward);
                }
                Destroy(gameObject);
            }
        }

        private void ReachCastleGate()
        {
            _isDead = true;
            if (CastleDefenseManager.Instance != null)
            {
                CastleDefenseManager.Instance.DamageCastle(castleDamage);
            }
            Destroy(gameObject);
        }
    }
}
