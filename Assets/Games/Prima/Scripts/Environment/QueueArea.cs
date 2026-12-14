using UnityEngine;

namespace MultiverseArcade.Prima
{
    public class QueueArea : MonoBehaviour
    {
        [Header("Customer Queue Spots")]
        [SerializeField] private Transform[] _queueSpots;

        public Transform[] QueueSpots => _queueSpots;

        public void SetupSpots(Transform[] spots)
        {
            _queueSpots = spots;
        }

        public Transform GetQueueSpot(int index)
        {
            if (_queueSpots != null && index >= 0 && index < _queueSpots.Length)
            {
                return _queueSpots[index];
            }
            return transform;
        }
    }
}
