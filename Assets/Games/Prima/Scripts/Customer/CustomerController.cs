using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using TMPro;
using MultiverseArcade.Core;

namespace MultiverseArcade.Prima
{
    /// <summary>
    /// Mengatur perilaku pelanggan ala Diner Dash: antre, duduk, memesan,
    /// menunggu makanan, makan, membayar, atau pergi marah saat kesabaran habis.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class CustomerController : MonoBehaviour
    {
        public static event Action<CustomerController, int> OnCustomerPaid;
        public static event Action<CustomerController> OnCustomerLeftAngry;

        [Header("Customer State")]
        [SerializeField] private CustomerState _currentState = CustomerState.InQueue;
        [SerializeField] private float _currentPatience = 1.0f;
        [SerializeField] private MenuItemType _orderedMenu = MenuItemType.Burger;

        [Header("Timing & Reward")]
        [SerializeField] private float _patienceDuration = 40f;
        [SerializeField] private float _eatDuration = 3.5f;
        [SerializeField] private int _basePrice = 25;
        [SerializeField] private int _maxTip = 15;

        [Header("UI & Effect Anchors")]
        [SerializeField] private Transform _headUIPoint;
        [SerializeField] private GameObject _orderBubbleVisual;
        [SerializeField] private Image _patienceFillImage;
        [SerializeField] private TextMeshProUGUI _orderText;

        [Header("Audio")]
        [SerializeField] private AudioClip _coinEarnClip;
        [SerializeField] private AudioClip _angryLeaveClip;

        [Header("Animation")]
        [SerializeField] private Animator _animator;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private NavMeshAgent _agent;
        private DiningTable _assignedTable;
        private Vector3 _exitPoint;
        private float _stateTimer;
        private bool _hasPaid;
        private Camera _mainCamera;
        private WorldKeyPrompt _keyPrompt;

        public CustomerState CurrentState => _currentState;
        public float CurrentPatience => _currentPatience;
        public MenuItemType OrderedMenu => _orderedMenu;
        public Transform HeadUIPoint => _headUIPoint != null ? _headUIPoint : transform;
        public int AssignedTableNumber => _assignedTable != null ? _assignedTable.TableNumber : -1;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _agent.speed = 3.5f;
            _agent.stoppingDistance = 0.25f;
            // Nonaktifkan obstacle avoidance agar pelanggan tidak menghalangi pelayan
            _agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            _mainCamera = Camera.main;

            Collider col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;

            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_animator != null) _animator.applyRootMotion = false;

            _keyPrompt = WorldKeyPrompt.Attach(transform, new Vector3(0f, 3.05f, 0f), 3.2f);
            _keyPrompt.Hide();
        }

        private void Update()
        {
            if (_animator != null && _agent != null)
            {
                _animator.SetFloat(SpeedHash, _agent.velocity.magnitude, 0.1f, Time.deltaTime);
            }

            // Arahkan UI kepala pelanggan agar selalu menghadap kamera
            if (_headUIPoint != null && _mainCamera != null)
            {
                _headUIPoint.rotation = _mainCamera.transform.rotation;
            }

            switch (_currentState)
            {
                case CustomerState.InQueue:
                    DrainPatience();
                    UpdateOrderLabel("Antre");
                    if (_keyPrompt != null)
                    {
                        if (WaiterInput.Instance != null && WaiterInput.Instance.HasSelectedCustomer)
                        {
                            _keyPrompt.Hide();
                        }
                        else
                        {
                            _keyPrompt.Show("[Q] Antre", new Color(1f, 0.92f, 0.25f));
                        }
                    }
                    break;

                case CustomerState.WalkingToTable:
                    if (!_agent.pathPending && _agent.remainingDistance <= 0.4f)
                    {
                        _currentState = CustomerState.WaitingWaiter;
                        ResetPatience();
                        // Matikan NavMeshAgent selama duduk agar benar-benar tidak menghalangi pelayan
                        _agent.enabled = false;
                        if (_assignedTable != null)
                        {
                            // Hadapkan pelanggan ke arah tengah meja
                            Vector3 lookDir = _assignedTable.transform.position - transform.position;
                            lookDir.y = 0f;
                            if (lookDir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(lookDir);
                        }
                        if (_orderBubbleVisual != null) _orderBubbleVisual.SetActive(true);
                        UpdateOrderLabel($"[{_assignedTable.TableNumber}] Pesan: {GetMenuLabel(_orderedMenu)}");
                    }
                    break;

                case CustomerState.WaitingWaiter:
                    DrainPatience();
                    if (_assignedTable != null && _assignedTable.State == TableState.WaitingFood)
                    {
                        _currentState = CustomerState.WaitingFood;
                        ResetPatience();
                        UpdateOrderLabel($"Menunggu {GetMenuLabel(_orderedMenu)}");
                    }
                    break;

                case CustomerState.WaitingFood:
                    DrainPatience();
                    if (_assignedTable != null && _assignedTable.State == TableState.Eating)
                    {
                        StartEating();
                    }
                    break;

                case CustomerState.Eating:
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f)
                    {
                        FinishEatingAndPay();
                    }
                    break;

                case CustomerState.LeavingHappy:
                case CustomerState.LeavingAngry:
                    if (!_agent.pathPending && _agent.remainingDistance <= 0.7f)
                    {
                        Destroy(gameObject);
                    }
                    break;
            }

            UpdatePatienceVisual();
        }

        public void SetupCustomer(MenuItemType order, float patienceDuration, Vector3 exitPoint)
        {
            _orderedMenu = order;
            _patienceDuration = Mathf.Max(8f, patienceDuration);
            _exitPoint = exitPoint;
            _currentPatience = 1.0f;
            _currentState = CustomerState.InQueue;
            _hasPaid = false;

            if (_orderBubbleVisual != null) _orderBubbleVisual.SetActive(false);
            UpdateOrderLabel("Antre");
            UpdatePatienceVisual();
        }

        public void SetupCustomer(MenuItemType order)
        {
            SetupCustomer(order, _patienceDuration, transform.position);
        }

        public void AssignToTable(DiningTable table)
        {
            if (_keyPrompt != null) _keyPrompt.Hide();
            _assignedTable = table;
            _currentState = CustomerState.WalkingToTable;
            ResetPatience();
            UpdateOrderLabel("Menuju Meja");
            MoveToTarget(table.GetAvailableSeat().position);
        }

        public void MoveToTarget(Vector3 destination)
        {
            if (_agent != null)
            {
                if (!_agent.enabled) _agent.enabled = true;
                if (_agent.isOnNavMesh)
                {
                    _agent.SetDestination(destination);
                }
            }
        }

        public void SetAudioClips(AudioClip coinClip, AudioClip angryClip)
        {
            _coinEarnClip = coinClip;
            _angryLeaveClip = angryClip;
        }

        private void ResetPatience()
        {
            _currentPatience = 1.0f;
            UpdatePatienceVisual();
        }

        private void DrainPatience()
        {
            _currentPatience -= Time.deltaTime / _patienceDuration;
            if (_currentPatience <= 0f)
            {
                _currentPatience = 0f;
                LeaveAngry();
            }
        }

        private void StartEating()
        {
            _currentState = CustomerState.Eating;
            _stateTimer = _eatDuration;
            if (_orderBubbleVisual != null) _orderBubbleVisual.SetActive(false);
            UpdateOrderLabel("Makan...");
        }

        private void FinishEatingAndPay()
        {
            if (_hasPaid) return;
            _hasPaid = true;

            int tip = _currentPatience >= 0.6f ? _maxTip : (_currentPatience >= 0.3f ? _maxTip / 2 : 0);
            int totalEarned = _basePrice + tip;

            if (_coinEarnClip != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX(_coinEarnClip, 0.9f);
            }

            if (_assignedTable != null)
            {
                _assignedTable.SetTableState(TableState.Dirty);
            }

            OnCustomerPaid?.Invoke(this, totalEarned);

            UpdateOrderLabel("Puas!");
            _currentState = CustomerState.LeavingHappy;
            MoveToTarget(_exitPoint);
        }

        private void LeaveAngry()
        {
            if (_keyPrompt != null) _keyPrompt.Hide();
            if (_angryLeaveClip != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX(_angryLeaveClip, 0.9f);
            }

            if (_assignedTable != null)
            {
                _assignedTable.SetTableState(TableState.Empty);
                
            }

            OnCustomerLeftAngry?.Invoke(this);
            _assignedTable = null;

            UpdateOrderLabel("Marah!");
            _currentState = CustomerState.LeavingAngry;
            MoveToTarget(_exitPoint);
        }

        private void UpdatePatienceVisual()
        {
            if (_patienceFillImage == null) return;

            _patienceFillImage.fillAmount = Mathf.Clamp01(_currentPatience);
            if (_currentPatience >= 0.6f)
            {
                _patienceFillImage.color = new Color(0.22f, 0.80f, 0.32f); // Hijau
            }
            else if (_currentPatience >= 0.3f)
            {
                _patienceFillImage.color = new Color(0.96f, 0.76f, 0.16f); // Kuning
            }
            else
            {
                _patienceFillImage.color = new Color(0.92f, 0.24f, 0.22f); // Merah
            }
        }

        private void UpdateOrderLabel(string text)
        {
            if (_orderText != null)
            {
                _orderText.text = text;
            }
        }

        private string GetMenuLabel(MenuItemType menu)
        {
            switch (menu)
            {
                case MenuItemType.Burger: return "Burger";
                case MenuItemType.Pizza: return "Pizza";
                case MenuItemType.Drink: return "Minuman";
                case MenuItemType.IceCream: return "Es Krim";
                default: return "Menu";
            }
        }
    }
}
