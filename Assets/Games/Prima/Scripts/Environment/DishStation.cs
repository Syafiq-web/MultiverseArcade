using UnityEngine;

namespace MultiverseArcade.Prima
{
    public class DishStation : MonoBehaviour
    {
        [Header("Dish Station Setup")]
        [SerializeField] private Transform _waiterStandSpot;
        [SerializeField] private GameObject _dirtyDishesStack;

        public Transform WaiterStandSpot => _waiterStandSpot != null ? _waiterStandSpot : transform;

        private WorldKeyPrompt _prompt;

        public void SetupStation(Transform waiterSpot, GameObject dirtyDishes)
        {
            _waiterStandSpot = waiterSpot;
            _dirtyDishesStack = dirtyDishes;
        }

        private void Start()
        {
            _prompt = WorldKeyPrompt.Attach(transform, new Vector3(0f, 2.0f, -0.8f), 5.5f);
            _prompt.Hide();

            // Mulai dengan bak cuci piring yang bersih (piring disembunyikan dulu)
            if (_dirtyDishesStack != null)
            {
                _dirtyDishesStack.SetActive(false);
            }
        }

        private void Update()
        {
            if (_prompt == null || WaiterInput.Instance == null) return;

            if (WaiterInput.Instance.IsCarryingDirtyDishes)
            {
                _prompt.Show("[F] Cuci Piring", new Color(0.3f, 0.95f, 1f));
            }
            else
            {
                _prompt.Hide();
            }
        }

        public void AddDirtyDishes()
        {
            // Tampilkan tumpukan piring kotor di bak cuci piring saat pelayan menaruhnya
            if (_dirtyDishesStack != null)
            {
                _dirtyDishesStack.SetActive(true);
            }
        }
    }
}
