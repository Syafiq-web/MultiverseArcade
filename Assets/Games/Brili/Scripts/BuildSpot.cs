using UnityEngine;
using UnityEngine.EventSystems;

namespace MultiverseArcade.Brili
{
    // FLOW: Mengatur klik pemain pada petak BuildSpot untuk membangun menara.
    // 1. Pemain klik petak -> cek apakah spot masih kosong (_isOccupied) dan game belum selesai.
    // 2. READ prefab & harga menara terpilih dari CastleDefenseManager, lalu UPDATE koin (TrySpendCoins).
    // 3. CREATE menara di scene dengan Instantiate(), lalu tandai spot terisi (_isOccupied = true).
    public class BuildSpot : MonoBehaviour
    {
        private bool _isOccupied;

        // Dipanggil otomatis saat pemain mengklik collider BuildSpot untuk membangun menara terpilih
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

        // Mengosongkan kembali status spot saat permainan di-restart mandiri
        public void ResetSpot()
        {
            _isOccupied = false;
        }
    }
}