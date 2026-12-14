using System.Collections.Generic;
using UnityEngine;

namespace MultiverseArcade.Nexus.Meta
{
    /// <summary>Kategori kosmetik. Satu item per kategori yang bisa dipakai bersamaan.</summary>
    public enum CosmeticCategory { BodyColor, Trail, Headgear }

    /// <summary>Bentuk headgear greybox; diganti model asli saat art pass M5.</summary>
    public enum HeadgearShape { None, Crown, Antenna, Halo, Horns }

    /// <summary>
    /// Satu item Prize Counter (GDD v3.0 bagian 4.5). Hanya visual, tidak memengaruhi gameplay game anggota.
    /// </summary>
    [CreateAssetMenu(fileName = "SO_Cosmetic_", menuName = "Multiverse Arcade/Cosmetic", order = 10)]
    public class SO_Cosmetic : ScriptableObject
    {
        [Tooltip("ID unik dan stabil; disimpan di save. Jangan diganti setelah rilis.")]
        public string id;
        public string displayName;
        public CosmeticCategory category;
        [Min(0)] public int price;

        [Tooltip("Tidak dijual; dibuka lewat pencapaian (mis. 15 Sigil untuk Nexus Warden).")]
        public bool exclusive;

        [Tooltip("BodyColor: warna badan. Trail: warna jejak. Headgear: warna aksesori.")]
        public Color color = Color.white;
        public HeadgearShape headgear;
    }
}
