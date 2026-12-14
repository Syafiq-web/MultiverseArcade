using UnityEngine;
using TMPro;

namespace MultiverseArcade.Prima
{
    public class DiningTable : MonoBehaviour
    {
        [Header("Table Configuration")]
        [SerializeField] private int _tableNumber = 1;
        [SerializeField] private TableState _state = TableState.Empty;

        [Header("Spots & Anchors")]
        [SerializeField] private Transform[] _seatPoints;
        [SerializeField] private Transform _foodAnchor;
        [SerializeField] private Transform _waiterStandSpot;
        [SerializeField] private TextMeshPro _tableNumberText;

        [Header("Visual Items")]
        [SerializeField] private GameObject _dirtyPlatesVisual;
        [SerializeField] private GameObject _servedFoodVisual;

        public int TableNumber => _tableNumber;
        public TableState State => _state;
        public Transform WaiterStandSpot => _waiterStandSpot != null ? _waiterStandSpot : transform;
        public Transform FoodAnchor => _foodAnchor != null ? _foodAnchor : transform;

        public void SetupTable(int number, Transform[] seats, Transform foodPoint, Transform waiterSpot, TextMeshPro numberLabel)
        {
            _tableNumber = number;
            _seatPoints = seats;
            _foodAnchor = foodPoint;
            _waiterStandSpot = waiterSpot;
            _tableNumberText = numberLabel;
            if (_tableNumberText != null)
            {
                _tableNumberText.text = $"Meja {_tableNumber}";
            }
            SetTableState(TableState.Empty);
        }

        public void SetTableState(TableState newState)
        {
            _state = newState;
            if (_dirtyPlatesVisual != null)
            {
                _dirtyPlatesVisual.SetActive(_state == TableState.Dirty);
            }
            if (_servedFoodVisual != null)
            {
                _servedFoodVisual.SetActive(_state == TableState.WaitingFood || _state == TableState.Eating);
            }
        }

        public Transform GetAvailableSeat()
        {
            if (_seatPoints != null && _seatPoints.Length > 0)
            {
                return _seatPoints[0];
            }
            return transform;
        }

        private WorldKeyPrompt _prompt;

        private void Start()
        {
            _prompt = WorldKeyPrompt.Attach(transform, new Vector3(0f, 2.1f, 0f), 3.4f);
            _prompt.Hide();
        }

        private void Update()
        {
            if (_prompt == null || WaiterInput.Instance == null) return;

            WaiterInput w = WaiterInput.Instance;

            if (_state == TableState.Empty && w.HasSelectedCustomer)
            {
                _prompt.Show($"[{_tableNumber}] Duduk", new Color(0.35f, 1f, 0.45f));
            }
            else if (_state == TableState.CustomerSeated && !w.IsCarryingOrder && !w.IsCarryingFood && !w.IsCarryingDirtyDishes)
            {
                _prompt.Show($"[{_tableNumber}] Ambil Pesan", new Color(1f, 0.9f, 0.25f));
            }
            else if (_state == TableState.WaitingFood && w.IsCarryingFood && w.OrderedTableNumber == _tableNumber)
            {
                _prompt.Show($"[{_tableNumber}] Antar!", new Color(0.3f, 0.95f, 1f));
            }
            else if (_state == TableState.Dirty && !w.IsCarryingFood && !w.IsCarryingDirtyDishes)
            {
                _prompt.Show($"[{_tableNumber}] Bersihkan", new Color(1f, 0.55f, 0.25f));
            }
            else
            {
                _prompt.Hide();
            }
        }
    }
}
