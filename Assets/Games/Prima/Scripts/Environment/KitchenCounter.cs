using UnityEngine;

namespace MultiverseArcade.Prima
{
    public class KitchenCounter : MonoBehaviour
    {
        [Header("Kitchen Stations")]
        [SerializeField] private Transform _orderDropSpot;
        [SerializeField] private Transform _foodPickSpot;
        [SerializeField] private Transform _waiterStandSpot;
        [SerializeField] private GameObject _cookingEffect;
        [SerializeField] private GameObject[] _readyFoodSlots;

        public Transform WaiterStandSpot => _waiterStandSpot != null ? _waiterStandSpot : transform;
        public Transform FoodPickSpot => _foodPickSpot != null ? _foodPickSpot : transform;
        public Transform OrderDropSpot => _orderDropSpot != null ? _orderDropSpot : transform;

        public void SetupCounter(Transform dropSpot, Transform pickSpot, Transform waiterSpot)
        {
            _orderDropSpot = dropSpot;
            _foodPickSpot = pickSpot;
            _waiterStandSpot = waiterSpot;
        }

        public void SetCookingActive(bool isCooking)
        {
            if (_cookingEffect != null)
            {
                _cookingEffect.SetActive(isCooking);
            }
        }

                private WorldKeyPrompt _prompt;

        private void Start()
        {
            _prompt = WorldKeyPrompt.Attach(transform, new Vector3(0f, 2.4f, -1.2f), 5.8f);
            _prompt.Hide();
        }

        private void Update()
        {
            if (_prompt == null || WaiterInput.Instance == null) return;

            if (WaiterInput.Instance.IsCarryingOrder)
            {
                _prompt.Show("[E] Ambil Makanan", new Color(0.35f, 1f, 0.45f));
            }
            else
            {
                _prompt.Hide();
            }
        }
    }
}
