using System;
using UnityEngine;
using UnityEngine.EventSystems;
using MultiverseArcade.Core;

namespace MultiverseArcade.Prima
{
    /// <summary>
    /// Menangani kontrol keyboard (Q, 1-6, E, F) dan klik kiri mouse
    /// untuk menggerakkan pelayan dan menjalankan alur pelayanan restoran.
    /// </summary>
    [RequireComponent(typeof(WaiterController))]
    public class WaiterInput : MonoBehaviour
    {
        public static event Action<string> OnStatusHintChanged;

        public static WaiterInput Instance { get; private set; }
        public bool HasSelectedCustomer => _selectedCustomer != null && _selectedCustomer.CurrentState == CustomerState.InQueue;
        public bool IsCarryingOrder => _isCarryingOrder;
        public bool IsCarryingFood => _isCarryingFood;
        public bool IsCarryingDirtyDishes => _isCarryingDirtyDishes;
        public int OrderedTableNumber => _orderedTableNumber;

        [Header("Interaction Settings")]
        [SerializeField] private float _interactDistance = 2.2f;

        [Header("Audio")]
        [SerializeField] private AudioClip _orderTakeClip;
        [SerializeField] private AudioClip _foodReadyClip;
        [SerializeField] private AudioClip _dishCleanClip;

        private WaiterController _waiter;
        private Camera _mainCamera;

        private CustomerController _selectedCustomer;
        private DiningTable _targetTable;
        private KitchenCounter _targetKitchen;
        private DishStation _targetDishStation;

        private bool _isCarryingOrder;
        private bool _isCarryingFood;
        private bool _isCarryingDirtyDishes;
        private int _orderedTableNumber = -1;
        private bool _inputEnabled = true;

        private void Awake()
        {
            _waiter = GetComponent<WaiterController>();
            _mainCamera = Camera.main;
            Instance = this;
        }

        private void OnEnable()
        {
            CustomerController.OnCustomerLeftAngry += HandleCustomerLeftAngry;
        }

        private void OnDisable()
        {
            CustomerController.OnCustomerLeftAngry -= HandleCustomerLeftAngry;
        }

        private void Start()
        {
            PublishHint("[Q] Hampiri Pelanggan | [1-6] Meja | [E] Dapur | [F] Cuci Piring");
        }

        private void Update()
        {
            if (!_inputEnabled) return;

            HandleKeyboardInput();

            if (Input.GetMouseButtonDown(0))
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                {
                    return;
                }
                HandleMouseClick();
            }

            CheckArrivalAndInteract();
        }

        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
        }

        public void ResetState()
        {
            _selectedCustomer = null;
            _isCarryingOrder = false;
            _isCarryingFood = false;
            _isCarryingDirtyDishes = false;
            _orderedTableNumber = -1;
            ClearPendingTargets();

            if (_waiter != null)
            {
                _waiter.SetCarryingFood(false);
                _waiter.SetCarryingDishes(false);
            }

            PublishHint("[Q] Hampiri Pelanggan | [1-6] Meja | [E] Dapur | [F] Cuci Piring");
        }

        private void HandleCustomerLeftAngry(CustomerController customer)
        {
            // Jika pelanggan yang pergi tadi sedang dipilih dari antrean, batalkan pilihannya
            if (_selectedCustomer == customer)
            {
                _selectedCustomer = null;
            }

            // Jika pelayan sedang membawa pesanan/makanan untuk meja yang ditinggal pergi,
            // otomatis buang makanan di tangan agar pelayan tidak macet
            if ((_isCarryingOrder || _isCarryingFood) && customer.AssignedTableNumber == _orderedTableNumber)
            {
                _isCarryingOrder = false;
                _isCarryingFood = false;
                _orderedTableNumber = -1;

                if (_waiter != null)
                {
                    _waiter.SetCarryingFood(false);
                }

                PublishHint("Pelanggan pergi! Pesanan dibatalkan. [Q] Pelanggan | [1-6] Meja");
            }
        }

        public void SetAudioClips(AudioClip orderClip, AudioClip foodReadyClip, AudioClip dishCleanClip)
        {
            _orderTakeClip = orderClip;
            _foodReadyClip = foodReadyClip;
            _dishCleanClip = dishCleanClip;
        }

        private void HandleKeyboardInput()
        {
            // Q = Hampiri & pilih pelanggan di antrean yang paling lama menunggu
            if (Input.GetKeyDown(KeyCode.Q))
            {
                SelectNextQueuedCustomer();
                return;
            }

            // E = Pergi ke Counter Dapur
            if (Input.GetKeyDown(KeyCode.E))
            {
                KitchenCounter kitchen = FindObjectOfType<KitchenCounter>();
                if (kitchen != null)
                {
                    ClearPendingTargets();
                    _targetKitchen = kitchen;
                    _waiter.MoveToDestination(kitchen.WaiterStandSpot.position);
                }
                return;
            }

            // F = Pergi ke Tempat Cuci Piring
            if (Input.GetKeyDown(KeyCode.F))
            {
                DishStation dishStation = FindObjectOfType<DishStation>();
                if (dishStation != null)
                {
                    ClearPendingTargets();
                    _targetDishStation = dishStation;
                    _waiter.MoveToDestination(dishStation.WaiterStandSpot.position);
                }
                return;
            }

            // Angka 1-6 = Pergi & berinteraksi dengan Meja 1..6
            for (int i = 1; i <= 6; i++)
            {
                KeyCode alphaKey = KeyCode.Alpha0 + i;
                KeyCode padKey = KeyCode.Keypad0 + i;
                if (Input.GetKeyDown(alphaKey) || Input.GetKeyDown(padKey))
                {
                    GoToTableNumber(i);
                    return;
                }
            }
        }

        private void SelectNextQueuedCustomer()
        {
            CustomerController[] allCustomers = FindObjectsOfType<CustomerController>();
            CustomerController bestCustomer = null;
            float lowestPatience = float.MaxValue;

            foreach (CustomerController c in allCustomers)
            {
                if (c.CurrentState == CustomerState.InQueue && c.CurrentPatience < lowestPatience)
                {
                    lowestPatience = c.CurrentPatience;
                    bestCustomer = c;
                }
            }

            if (bestCustomer != null)
            {
                _selectedCustomer = bestCustomer;
                ClearPendingTargets();
                _waiter.MoveToDestination(bestCustomer.transform.position);
                PublishHint("Pelanggan dipilih! Tekan angka Meja kosong [1-6] untuk mendudukkannya.");
            }
            else
            {
                PublishHint("Belum ada pelanggan yang menunggu di antrean.");
            }
        }

        private void GoToTableNumber(int tableNumber)
        {
            DiningTable[] tables = FindObjectsOfType<DiningTable>();
            foreach (DiningTable t in tables)
            {
                if (t.gameObject.activeInHierarchy && t.TableNumber == tableNumber)
                {
                    ClearPendingTargets();
                    _targetTable = t;
                    _waiter.MoveToDestination(t.WaiterStandSpot.position);
                    return;
                }
            }

            PublishHint($"Meja {tableNumber} belum aktif di level ini.");
        }

        private void HandleMouseClick()
        {
            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera == null) return;

            Ray ray = _mainCamera.ScreenPointToRay(Input.mousePosition);
            if (!Physics.Raycast(ray, out RaycastHit hit, 100f)) return;

            CustomerController customer = hit.collider.GetComponentInParent<CustomerController>();
            if (customer != null && customer.CurrentState == CustomerState.InQueue)
            {
                _selectedCustomer = customer;
                ClearPendingTargets();
                _waiter.MoveToDestination(customer.transform.position);
                PublishHint("Pelanggan dipilih! Tekan angka Meja kosong [1-6] untuk mendudukkannya.");
                return;
            }

            DiningTable table = hit.collider.GetComponentInParent<DiningTable>();
            if (table != null)
            {
                ClearPendingTargets();
                _targetTable = table;
                _waiter.MoveToDestination(table.WaiterStandSpot.position);
                return;
            }

            KitchenCounter kitchen = hit.collider.GetComponentInParent<KitchenCounter>();
            if (kitchen != null)
            {
                ClearPendingTargets();
                _targetKitchen = kitchen;
                _waiter.MoveToDestination(kitchen.WaiterStandSpot.position);
                return;
            }

            DishStation dishStation = hit.collider.GetComponentInParent<DishStation>();
            if (dishStation != null)
            {
                ClearPendingTargets();
                _targetDishStation = dishStation;
                _waiter.MoveToDestination(dishStation.WaiterStandSpot.position);
                return;
            }

            ClearPendingTargets();
            _waiter.MoveToDestination(hit.point);
        }

        private void CheckArrivalAndInteract()
        {
            if (_targetTable != null && IsNear(_targetTable.WaiterStandSpot.position))
            {
                InteractWithTable(_targetTable);
                _targetTable = null;
            }
            else if (_targetKitchen != null && IsNear(_targetKitchen.WaiterStandSpot.position))
            {
                InteractWithKitchen();
                _targetKitchen = null;
            }
            else if (_targetDishStation != null && IsNear(_targetDishStation.WaiterStandSpot.position))
            {
                InteractWithDishStation();
                _targetDishStation = null;
            }
        }

        private void InteractWithTable(DiningTable table)
        {
            if (table.State == TableState.Empty && _selectedCustomer != null)
            {
                if (_selectedCustomer.CurrentState == CustomerState.InQueue)
                {
                    _selectedCustomer.AssignToTable(table);
                    table.SetTableState(TableState.CustomerSeated);
                    PlaySFX(_orderTakeClip);
                    PublishHint($"Pelanggan menuju Meja {table.TableNumber}. Tekan [{table.TableNumber}] lagi untuk ambil pesanan.");
                }
                _selectedCustomer = null;
            }
            else if (table.State == TableState.CustomerSeated && !_isCarryingOrder && !_isCarryingFood && !_isCarryingDirtyDishes)
            {
                _isCarryingOrder = true;
                _orderedTableNumber = table.TableNumber;
                table.SetTableState(TableState.WaitingFood);
                PlaySFX(_orderTakeClip);
                PublishHint($"Pesanan Meja {table.TableNumber} dicatat! Tekan [E] ke Counter Dapur.");
            }
            else if (table.State == TableState.WaitingFood && _isCarryingFood && _orderedTableNumber == table.TableNumber)
            {
                _isCarryingFood = false;
                _orderedTableNumber = -1;
                _waiter.SetCarryingFood(false);
                table.SetTableState(TableState.Eating);
                PlaySFX(_orderTakeClip);
                PublishHint($"Makanan disajikan ke Meja {table.TableNumber}! Tekan [Q] untuk pelanggan berikutnya.");
            }
            else if (table.State == TableState.Dirty && !_isCarryingFood && !_isCarryingDirtyDishes)
            {
                _isCarryingDirtyDishes = true;
                _waiter.SetCarryingDishes(true);
                table.SetTableState(TableState.Empty);
                PlaySFX(_orderTakeClip);
                PublishHint("Membawa piring kotor! Tekan [F] untuk buang ke Tempat Cuci Piring.");
            }
        }

        private void InteractWithKitchen()
        {
            if (_isCarryingOrder && !_isCarryingFood && !_isCarryingDirtyDishes)
            {
                _isCarryingOrder = false;
                _isCarryingFood = true;
                _waiter.SetCarryingFood(true);
                PlaySFX(_foodReadyClip);
                PublishHint($"Makanan siap! Tekan [{_orderedTableNumber}] untuk antar ke Meja {_orderedTableNumber}.");
            }
        }

        private void InteractWithDishStation()
        {
            if (_isCarryingDirtyDishes)
            {
                _isCarryingDirtyDishes = false;
                _waiter.SetCarryingDishes(false);

                if (_targetDishStation != null)
                {
                    _targetDishStation.AddDirtyDishes();
                }

                PlaySFX(_dishCleanClip);
                PublishHint("Piring bersih! [Q] Pelanggan | [1-6] Meja | [E] Dapur | [F] Cuci Piring");
            }
        }

        private void PlaySFX(AudioClip clip)
        {
            // Dinonaktifkan agar suara hanya berbunyi saat koin bertambah dan menang level
        }

        private void PublishHint(string hint)
        {
            OnStatusHintChanged?.Invoke(hint);
        }

        private bool IsNear(Vector3 targetPos)
        {
            Vector3 flatSelf = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 flatTarget = new Vector3(targetPos.x, 0f, targetPos.z);
            return Vector3.Distance(flatSelf, flatTarget) <= _interactDistance;
        }

        private void ClearPendingTargets()
        {
            _targetTable = null;
            _targetKitchen = null;
            _targetDishStation = null;
        }
    }
}