using UnityEngine;
using UnityEngine.EventSystems;

namespace MultiverseArcade.Brili
{
    public class BuildSpot : MonoBehaviour
    {
        private bool _isOccupied;

        private void OnMouseDown()
        {
            if (_isOccupied) return;
            if (CastleDefenseManager.Instance == null || CastleDefenseManager.Instance.IsGameOver) return;

            // Abaikan klik jika kursor sedang di atas tombol UI
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            GameObject towerPrefab = CastleDefenseManager.Instance.GetSelectedTowerPrefab(out int cost);
            if (towerPrefab == null) return;

            if (!CastleDefenseManager.Instance.TrySpendCoins(cost))
            {
                Debug.Log("Koin tidak cukup untuk membangun menara!");
                return;
            }

            Instantiate(towerPrefab, transform.position, Quaternion.identity);
            _isOccupied = true;
        }

        public void ResetSpot()
        {
            _isOccupied = false;
        }
    }
}