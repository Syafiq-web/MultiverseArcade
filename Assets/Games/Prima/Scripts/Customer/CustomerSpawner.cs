using UnityEngine;
using MultiverseArcade.Core;

namespace MultiverseArcade.Prima
{
    /// <summary>
    /// Memunculkan pelanggan secara berkala ke slot kosong di area antrean.
    /// </summary>
    public class CustomerSpawner : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SO_RestaurantLevel _levelData;
        [SerializeField] private CustomerController _customerPrefab;
        [SerializeField] private QueueArea _queueArea;
        [SerializeField] private Transform _doorPoint;

        [Header("Audio")]
        [SerializeField] private AudioClip _doorBellClip;

        private CustomerController[] _queueOccupants;
        private float _spawnTimer = 1.0f;
        private bool _isSpawning = true;

        private void Start()
        {
            int slotCount = (_queueArea != null && _queueArea.QueueSpots != null)
                ? _queueArea.QueueSpots.Length
                : 4;
            _queueOccupants = new CustomerController[slotCount];

            // Daftarkan pelanggan awal yang sudah ada di scene (jika ada)
            CustomerController[] existing = FindObjectsOfType<CustomerController>();
            Vector3 exitPos = _doorPoint != null ? _doorPoint.position : (_queueArea != null ? _queueArea.transform.position : Vector3.zero);
            int idx = 0;
            foreach (CustomerController c in existing)
            {
                if (c.CurrentState == CustomerState.InQueue && idx < _queueOccupants.Length)
                {
                    c.SetupCustomer(PickRandomMenu(), GetPatienceDuration(), exitPos);
                    _queueOccupants[idx] = c;
                    idx++;
                }
            }
        }

        private void Update()
        {
            if (!_isSpawning || _customerPrefab == null || _queueArea == null) return;

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f)
            {
                TrySpawnCustomer();

                float minDelay = _levelData != null ? _levelData.customerSpawnIntervalMin : 5f;
                float maxDelay = _levelData != null ? _levelData.customerSpawnIntervalMax : 8f;
                _spawnTimer = Random.Range(minDelay, maxDelay);
            }
        }

        public void SetLevelData(SO_RestaurantLevel levelData)
        {
            _levelData = levelData;
        }

        public void SetupSpawner(SO_RestaurantLevel levelData, CustomerController prefab, QueueArea queueArea, Transform doorPoint, AudioClip doorBell)
        {
            _levelData = levelData;
            _customerPrefab = prefab;
            _queueArea = queueArea;
            _doorPoint = doorPoint;
            _doorBellClip = doorBell;
        }

        private void TrySpawnCustomer()
        {
            int emptySlot = -1;
            for (int i = 0; i < _queueOccupants.Length; i++)
            {
                if (_queueOccupants[i] == null || _queueOccupants[i].CurrentState != CustomerState.InQueue)
                {
                    emptySlot = i;
                    break;
                }
            }

            if (emptySlot == -1) return;

            Vector3 spawnPos = _doorPoint != null ? _doorPoint.position : _queueArea.transform.position;
            CustomerController customer = Instantiate(_customerPrefab, spawnPos, Quaternion.identity);

            customer.SetupCustomer(PickRandomMenu(), GetPatienceDuration(), spawnPos);
            customer.MoveToTarget(_queueArea.GetQueueSpot(emptySlot).position);

            _queueOccupants[emptySlot] = customer;

            if (_doorBellClip != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX(_doorBellClip, 0.8f);
            }
        }

        private MenuItemType PickRandomMenu()
        {
            if (_levelData != null && _levelData.availableMenus != null && _levelData.availableMenus.Length > 0)
            {
                return _levelData.availableMenus[Random.Range(0, _levelData.availableMenus.Length)];
            }
            return MenuItemType.Burger;
        }

        private float GetPatienceDuration()
        {
            return _levelData != null ? _levelData.customerPatienceDuration : 35f;
        }

        public void SetSpawningEnabled(bool enabled)
        {
            _isSpawning = enabled;
        }
    }
}
