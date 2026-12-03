using System.Collections.Generic;
using UnityEngine;

namespace MultiverseArcade.Nexus.Meta
{
    /// <summary>Katalog Prize Counter; urutan list = urutan tampil.</summary>
    [CreateAssetMenu(fileName = "CosmeticCatalog", menuName = "Multiverse Arcade/Cosmetic Catalog", order = 11)]
    public class CosmeticCatalog : ScriptableObject
    {
        public List<SO_Cosmetic> items = new List<SO_Cosmetic>();

        public SO_Cosmetic Get(string id) =>
            string.IsNullOrEmpty(id) ? null : items.Find(i => i != null && i.id == id);
    }
}
