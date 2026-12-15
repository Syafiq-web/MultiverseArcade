using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // Jenis awan: Normal (putih), Moving (biru, bergerak), Spring (kuning, pegas), Vanishing (pink, hilang)
    public enum PlatformKind { Normal, Moving, Spring, Vanishing }

    // Semua angka dan rumus aturan game. Mau mengubah tingkat kesulitan, cukup ubah angka di sini.
    public static class SkyJumpRules
    {
        // Tinggi lompatan dari awan biasa: 4 m
        public const float BounceHeight = 4f;
        // Tinggi lompatan dari awan pegas: 10 m
        public const float SpringHeight = 10f;

        // Roket membawa Nimbo naik sejauh 100 m
        public const float RocketHeight = 100f;
        // Lama roket terbang: 3,2 detik
        public const float RocketDuration = 3.2f;

        // Nilai satu kristal: 25 poin
        public const int CrystalPoints = 25;

        // Batas awan ke kiri dan kanan: 7,6 m dari tengah layar
        public const float HalfWidth = 7.6f;
        // Jarak kiri-kanan terjauh antara dua awan berurutan: 5,6 m
        public const float MaxStepX = 5.6f;
        // Lewat 8,6 m dari tengah, Nimbo pindah ke sisi seberang layar
        public const float WrapX = 8.6f;

        // Awan bergerak dan awan pegas mulai muncul di 50 m
        public const float MovingFrom = 50f;
        // Awan pink (hilang) mulai muncul di 150 m
        public const float VanishingFrom = 150f;
        // Roket mulai muncul setelah 150 m
        public const float RocketFrom = 150f;
        // Luar angkasa mulai di 500 m, sekaligus titik kesulitan paling tinggi
        public const float SpaceFrom = 500f;

        // Waktu naik ke puncak lompatan di bawah 50 m: 0,6 detik (santai)
        private const float SlowApex = 0.6f;
        // Waktu naik ke puncak lompatan di 500 m ke atas: 0,42 detik (cepat)
        private const float FastApex = 0.42f;

        // Jarak geser Nimbo selama naik ke puncak: 5,4 m, sama di semua kecepatan
        private const float RunPerApex = 5.4f;
        // Jangkauan hanya dipakai 75%, supaya pemain tidak harus bermain sempurna
        private const float ReachSafety = 0.75f;

        // Logika game makin cepat: waktu ke puncak memendek dari ketinggian 50 m sampai 500 m
        public static float ApexTime(float altitude) =>
            Mathf.Lerp(SlowApex, FastApex, Mathf.InverseLerp(MovingFrom, SpaceFrom, altitude));

        // Rumus gravitasi: g = 2h / t^2, supaya lompatan selalu tepat 4 m di kecepatan berapa pun
        public static float Gravity(float altitude)
        {
            // Ambil waktu naik ke puncak di ketinggian ini
            float t = ApexTime(altitude);
            // Hitung gravitasi dari tinggi lompatan dan waktu ke puncak
            return 2f * BounceHeight / (t * t);
        }

        // Logika kecepatan geser kiri-kanan: ikut makin cepat saat lompatan makin cepat
        public static float RunSpeed(float altitude) => RunPerApex / ApexTime(altitude);

        // Rumus jangkauan aman: seberapa jauh awan berikutnya boleh ditaruh supaya pasti bisa dicapai
        public static float SafeReach(float rise)
        {
            // Sisa tinggi lompatan setelah mencapai awan berikutnya
            float left = Mathf.Clamp01(1f - rise / BounceHeight);
            // Jarak geser selama naik dan turun, dikurangi cadangan aman
            return ReachSafety * RunPerApex * (1f + Mathf.Sqrt(left));
        }

        // Jarak naik paling dekat antara dua awan
        public static float MinGap(float altitude) => Mathf.Lerp(1.8f, 2.6f, Mathf.InverseLerp(0f, SpaceFrom, altitude));
        // Jarak naik paling jauh antara dua awan
        public static float MaxGap(float altitude) => Mathf.Lerp(2.4f, 3.2f, Mathf.InverseLerp(0f, SpaceFrom, altitude));
        // Lebar awan, makin tinggi makin sempit
        public static float PlatformWidth(float altitude) => Mathf.Lerp(2.8f, 2f, Mathf.InverseLerp(0f, SpaceFrom, altitude));

        // Logika memilih jenis awan secara acak
        public static PlatformKind PickKind(float altitude, float roll)
        {
            // Peluang awan kuning: 8%, mulai 50 m
            float spring = altitude >= MovingFrom ? 0.08f : 0f;
            // Peluang awan biru: 22% sampai 38%, mulai 50 m
            float moving = altitude >= MovingFrom ? Mathf.Lerp(0.22f, 0.38f, Mathf.InverseLerp(MovingFrom, SpaceFrom, altitude)) : 0f;
            // Peluang awan pink: 18% sampai 34%, mulai 150 m
            float vanishing = altitude >= VanishingFrom ? Mathf.Lerp(0.18f, 0.34f, Mathf.InverseLerp(VanishingFrom, SpaceFrom, altitude)) : 0f;

            // Angka acak masuk bagian kuning: pilih awan pegas
            if (roll < spring) return PlatformKind.Spring;
            // Masuk bagian biru: pilih awan bergerak
            if (roll < spring + moving) return PlatformKind.Moving;
            // Masuk bagian pink: pilih awan hilang
            if (roll < spring + moving + vanishing) return PlatformKind.Vanishing;
            // Selain itu: pilih awan putih biasa
            return PlatformKind.Normal;
        }

        // Rumus skor: ketinggian tertinggi + jumlah kristal x 25
        public static int Score(float bestAltitude, int crystals) =>
            Mathf.FloorToInt(Mathf.Max(0f, bestAltitude)) + crystals * CrystalPoints;

        // Logika nama area menurut ketinggian
        public static string ZoneName(float altitude)
        {
            // 500 m ke atas: Luar Angkasa
            if (altitude >= SpaceFrom) return "Luar Angkasa";
            // 300 m ke atas: Atmosfer Atas
            if (altitude >= 300f) return "Atmosfer Atas";
            // 150 m ke atas: Malam
            if (altitude >= VanishingFrom) return "Malam";
            // 50 m ke atas: Petang, di bawahnya: Senja
            return altitude >= MovingFrom ? "Petang" : "Senja";
        }
    }
}
