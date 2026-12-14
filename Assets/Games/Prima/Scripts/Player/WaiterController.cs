using UnityEngine;
using UnityEngine.AI;

namespace MultiverseArcade.Prima
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class WaiterController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float _moveSpeed = 5.5f;
        [SerializeField] private float _angularSpeed = 720f;

        [Header("Tray & Hands")]
        [SerializeField] private Transform _trayHoldPoint;
        [SerializeField] private GameObject _carryingFoodVisual;
        [SerializeField] private GameObject _carryingDishesVisual;

        [Header("Animation")]
        [SerializeField] private Animator _animator;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private NavMeshAgent _agent;
        private Camera _mainCamera;
        private bool _canControl = true;

        public Transform TrayHoldPoint => _trayHoldPoint != null ? _trayHoldPoint : transform;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _agent.speed = _moveSpeed;
            _agent.angularSpeed = _angularSpeed;
            _agent.acceleration = 24f;
            _agent.stoppingDistance = 0.2f;
            // Nonaktifkan avoidance agar pelayan tidak pernah terhalang oleh pelanggan
            _agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            _mainCamera = Camera.main;
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
        }

        private void Update()
        {
            if (_animator != null && _agent != null)
            {
                _animator.SetFloat(SpeedHash, _agent.velocity.magnitude);
            }
        }

        public void MoveToDestination(Vector3 targetPosition)
        {
            if (!_canControl || _agent == null) return;
            _agent.SetDestination(targetPosition);
        }

        public void SetControlEnabled(bool enabled)
        {
            _canControl = enabled;
            if (!enabled && _agent != null && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
            }
            else if (enabled && _agent != null && _agent.isOnNavMesh)
            {
                _agent.isStopped = false;
            }
        }

        public void SetCarryingFood(bool isCarrying)
        {
            if (_carryingFoodVisual != null)
            {
                _carryingFoodVisual.SetActive(isCarrying);
            }
        }

        public void SetCarryingDishes(bool isCarrying)
        {
            if (_carryingDishesVisual != null)
            {
                _carryingDishesVisual.SetActive(isCarrying);
            }
        }
    }
}
