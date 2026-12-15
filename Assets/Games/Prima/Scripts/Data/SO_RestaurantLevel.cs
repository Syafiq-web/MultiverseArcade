using UnityEngine;

namespace MultiverseArcade.Prima
{
    [CreateAssetMenu(fileName = "SO_Level_1", menuName = "Restaurant Rush/Level Data")]
    public class SO_RestaurantLevel : ScriptableObject
    {
        [Header("Level Info")]
        public int levelNumber = 1;
        public string levelTitle = "Tutorial Restoran";
        
        [Header("Objectives & Rules")]
        [Tooltip("Target uang yang harus dicapai untuk menang")]
        public int targetMoney = 100;
        [Tooltip("Durasi waktu level dalam detik")]
        public float levelDuration = 120f;
        [Tooltip("Jumlah meja makan aktif untuk level ini")]
        public int activeTableCount = 2;

        [Header("Customer Timing")]
        public float customerSpawnIntervalMin = 5.0f;
        public float customerSpawnIntervalMax = 8.0f;
        public float customerPatienceDuration = 30.0f;

        [Header("Menu Types Available")]
        public MenuItemType[] availableMenus = new MenuItemType[] { MenuItemType.Burger };
    }
}
