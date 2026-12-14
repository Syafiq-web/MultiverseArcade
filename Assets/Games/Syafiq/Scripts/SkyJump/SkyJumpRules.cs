using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    public enum PlatformKind { Normal, Moving, Spring, Vanishing }

    // SkyJumpRules: buku aturan game.
    // Semua angka penting ada di sini: tinggi lompat, nilai kristal, ketinggian zona, jarak pijakan.
    // Kelas static = tidak perlu dibuat objeknya, cukup dipanggil SkyJumpRules.NamaFungsi(...).
    // Mau mengubah tingkat kesulitan? Cukup ubah angka di file ini, logika lain tidak perlu disentuh.
    /// <summary>
    /// Angka dan rumus Lompat Awan. Murni tanpa state, supaya mudah disetel dan diuji.
    /// Tingkat kesulitan memakai ketinggian, bukan skor: pemain yang rajin mengambil kristal tidak dihukum.
    /// </summary>
    public static class SkyJumpRules
    {
        // Angka utama aturan permainan.
        // BounceHeight 4 m    : tinggi lompatan biasa.      SpringHeight 10 m : tinggi lompatan dari pegas.
        // RocketHeight 100 m  : roket membawa naik 100 m dalam RocketDuration 3,2 detik.
        // CrystalPoints 25    : nilai satu kristal.
        // HalfWidth 7,6 m     : pijakan tidak boleh lebih jauh dari ini ke kiri/kanan (awan latar di luarnya).
        // MaxStepX 5,6 m      : jarak kiri-kanan terjauh antara dua pijakan berurutan.
        // WrapX 8,6 m         : lewat batas ini Nimbo pindah ke sisi seberang layar.
        // MovingFrom 50 m, VanishingFrom 150 m, RocketFrom 150 m, SpaceFrom 500 m: ketinggian mulai zona.
        public const float BounceHeight = 4f;
        public const float SpringHeight = 10f;
        public const float RocketHeight = 100f;
        public const float RocketDuration = 3.2f;
        public const int CrystalPoints = 25;

        /// <summary>Batas tepi pijakan. Di luar ini ada dinding awan yang menutupi perpindahan sisi.</summary>
        // Tepi luar pijakan; awan latar mulai sekitar 1 m di luarnya, jadi pijakan tidak pernah menempel ke sana.
        public const float HalfWidth = 7.6f;
        /// <summary>Jarak mendatar terjauh antar pijakan berurutan: sebaran lebar, tapi satu lompatan tidak ikut jauh.</summary>
        public const float MaxStepX = 5.6f;
        public const float WrapX = 8.6f;

        public const float MovingFrom = 50f;
        public const float VanishingFrom = 150f;
        public const float RocketFrom = 150f;
        public const float SpaceFrom = 500f;

        private const float SlowApex = 0.6f;
        private const float FastApex = 0.42f;
        // Jarak mendatar per satu waktu-ke-puncak: tetap sama di semua kecepatan, jadi jangkauan tidak berubah.
        private const float RunPerApex = 5.4f;
        private const float ReachSafety = 0.75f;

        // Kesulitan: tempo makin cepat seiring ketinggian.
        // ApexTime = waktu Nimbo naik dari pijakan sampai puncak lompatan.
        // Di bawah 50 m: 0,60 detik (santai). Di 500 m ke atas: 0,42 detik (cepat). Di antaranya bergeser halus.
        // InverseLerp(50, 500, tinggi) menghasilkan 0..1, lalu Lerp(0,6 ; 0,42 ; hasil itu) memberi waktunya.
        public static float ApexTime(float altitude) =>
            Mathf.Lerp(SlowApex, FastApex, Mathf.InverseLerp(MovingFrom, SpaceFrom, altitude));

        // Rumus gravitasi.
        // Dari fisika gerak lurus berubah beraturan: tinggi = 1/2 * g * t^2, jadi g = 2 * tinggi / t^2.
        // Gravitasi dihitung dari waktu ke puncak, bukan diset langsung. Hasilnya: tinggi lompatan SELALU 4 m,
        // yang berubah hanya cepatnya. Makin tinggi zona, gravitasi makin besar, lompatan terasa makin cepat.
        public static float Gravity(float altitude)
        {
            float t = ApexTime(altitude);
            return 2f * BounceHeight / (t * t);
        }

        // Kecepatan lari kiri-kanan (kontrol).
        // Kecepatan lari ikut tempo: 5,4 m dibagi waktu ke puncak. Jadi dalam satu lompatan Nimbo selalu
        // bisa bergeser sejauh yang sama, walau tempo makin cepat. Jarak yang bisa dicapai tidak berubah.
        public static float RunSpeed(float altitude) => RunPerApex / ApexTime(altitude);

        // Jangkauan lompat aman (kunci level selalu bisa dilewati).
        // Seberapa jauh ke kiri/kanan pijakan berikutnya boleh ditaruh, kalau letaknya lebih tinggi sejauh rise.
        // Makin tinggi pijakan berikutnya, makin sedikit waktu di udara saat turun, jadi makin pendek jangkauannya.
        // Dikali 0,75 (ReachSafety) sebagai cadangan, supaya pemain tidak harus bermain sempurna.
        /// <summary>Jarak mendatar aman untuk mencapai pijakan yang lebih tinggi sejauh rise.</summary>
        public static float SafeReach(float rise)
        {
            float left = Mathf.Clamp01(1f - rise / BounceHeight);
            return ReachSafety * RunPerApex * (1f + Mathf.Sqrt(left));
        }

        // Jarak tegak dan lebar pijakan (kesulitan).
        // MinGap / MaxGap: jarak tegak antar pijakan. Di 0 m: 1,8 - 2,4 m. Di 500 m: 2,6 - 3,2 m.
        //   Paling jauh 3,2 m, selalu di bawah tinggi lompatan 4 m, jadi pasti terjangkau ke atas.
        // PlatformWidth  : lebar pijakan menyempit dari 2,8 m (di 0 m) ke 2,0 m (di 500 m).
        public static float MinGap(float altitude) => Mathf.Lerp(1.8f, 2.6f, Mathf.InverseLerp(0f, SpaceFrom, altitude));
        public static float MaxGap(float altitude) => Mathf.Lerp(2.4f, 3.2f, Mathf.InverseLerp(0f, SpaceFrom, altitude));
        public static float PlatformWidth(float altitude) => Mathf.Lerp(2.8f, 2f, Mathf.InverseLerp(0f, SpaceFrom, altitude));

        // Memilih jenis pijakan (kesulitan naik).
        // roll adalah angka acak 0..1. Peluang tiap jenis ditumpuk berurutan seperti potongan garis:
        //   [ pegas 8% ][ bergerak 22-38% ][ rapuh 18-34% ][ sisanya biasa ]
        // Di mana roll jatuh, itulah jenisnya. Di bawah 50 m semua peluang 0, jadi hanya pijakan biasa.
        // Peluang pijakan bergerak dan rapuh naik pelan seiring ketinggian: game makin sulit.
        /// <param name="roll">Angka acak 0..1.</param>
        public static PlatformKind PickKind(float altitude, float roll)
        {
            float spring = altitude >= MovingFrom ? 0.08f : 0f;
            float moving = altitude >= MovingFrom ? Mathf.Lerp(0.22f, 0.38f, Mathf.InverseLerp(MovingFrom, SpaceFrom, altitude)) : 0f;
            float vanishing = altitude >= VanishingFrom ? Mathf.Lerp(0.18f, 0.34f, Mathf.InverseLerp(VanishingFrom, SpaceFrom, altitude)) : 0f;

            if (roll < spring) return PlatformKind.Spring;
            if (roll < spring + moving) return PlatformKind.Moving;
            if (roll < spring + moving + vanishing) return PlatformKind.Vanishing;
            return PlatformKind.Normal;
        }

        // Rumus skor.
        // Skor = tinggi tertinggi dalam meter (dibulatkan ke bawah) + jumlah kristal * 25.
        // Contoh: 128,9 m dan 3 kristal -> 128 + 75 = 203.
        public static int Score(float bestAltitude, int crystals) =>
            Mathf.FloorToInt(Mathf.Max(0f, bestAltitude)) + crystals * CrystalPoints;

        public static string ZoneName(float altitude)
        {
            if (altitude >= SpaceFrom) return "Luar Angkasa";
            if (altitude >= 300f) return "Atmosfer Atas";
            if (altitude >= VanishingFrom) return "Malam";
            return altitude >= MovingFrom ? "Petang" : "Senja";
        }
    }
}
