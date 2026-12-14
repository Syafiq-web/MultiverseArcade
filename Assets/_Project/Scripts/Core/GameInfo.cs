using UnityEngine;

namespace MultiverseArcade.Core
{
    /// <summary>
    /// Metadata sebuah game di dalam Multiverse Arcade.
    /// Sesuai GDD Bagian 2.5.
    /// </summary>
    [CreateAssetMenu(fileName = "GameInfo_", menuName = "Multiverse Arcade/Game Info", order = 1)]
    public class GameInfo : ScriptableObject
    {
        [Tooltip("ID unik game (contoh: syafiq, jaya, prima, brili, risa)")]
        public string id;

        [Tooltip("Nama tampilan judul game pada kartu")]
        public string displayName;

        [Tooltip("Nama scene gameplay yang dipanggil")]
        public string sceneName;

        [Tooltip("Ikon / gambar thumbnail kartu")]
        public Sprite thumbnail;

        [Tooltip("Genre game")]
        public string genre;

        [TextArea(2, 5)]
        [Tooltip("Deskripsi singkat tentang game")]
        public string description;

        [TextArea(2, 4)]
        [Tooltip("Panduan kontrol dasar")]
        public string controlsHint;

        [Tooltip("Status ketersediaan game. Jika false, portal tampil Sealed")]
        public bool isEnabled;

        [Header("Nexus (GDD v3.0)")]
        [Tooltip("Nama pemilik/pembuat game, tampil di portal Sealed")]
        public string ownerName;

        [Tooltip("Warna identitas dimensi: portal, flash Portal Dive, aksen preview")]
        public Color themeColor = new Color(0.55f, 0.75f, 1f);

        [Tooltip("Skor minimum untuk Sigil Bronze, Silver, Gold (urut naik)")]
        public int[] sigilThresholds = new int[3];

        [Tooltip("Label skor di preview, mis. \"Eliminations\" atau \"Points\"")]
        public string scoreLabel = "Score";

        [Tooltip("Opsional: preview gameplay 10-15 detik, diputar loop di portal")]
        public UnityEngine.Video.VideoClip previewClip;

        [Tooltip("Opsional: musik yang diputar spasial di portal")]
        public AudioClip musicStem;
    }
}
