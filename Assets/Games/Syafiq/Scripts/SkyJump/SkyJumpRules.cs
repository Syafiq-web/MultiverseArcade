using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    public enum PlatformKind { Normal, Moving, Spring, Vanishing }

    /// <summary>
    /// Angka dan rumus Lompat Awan. Murni tanpa state, supaya mudah disetel dan diuji.
    /// Tingkat kesulitan memakai ketinggian, bukan skor: pemain yang rajin mengambil kristal tidak dihukum.
    /// </summary>
    public static class SkyJumpRules
    {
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

        public static float ApexTime(float altitude) =>
            Mathf.Lerp(SlowApex, FastApex, Mathf.InverseLerp(MovingFrom, SpaceFrom, altitude));

        public static float Gravity(float altitude)
        {
            float t = ApexTime(altitude);
            return 2f * BounceHeight / (t * t);
        }

        public static float RunSpeed(float altitude) => RunPerApex / ApexTime(altitude);

        /// <summary>Jarak mendatar aman untuk mencapai pijakan yang lebih tinggi sejauh rise.</summary>
        public static float SafeReach(float rise)
        {
            float left = Mathf.Clamp01(1f - rise / BounceHeight);
            return ReachSafety * RunPerApex * (1f + Mathf.Sqrt(left));
        }

        public static float MinGap(float altitude) => Mathf.Lerp(1.8f, 2.6f, Mathf.InverseLerp(0f, SpaceFrom, altitude));
        public static float MaxGap(float altitude) => Mathf.Lerp(2.4f, 3.2f, Mathf.InverseLerp(0f, SpaceFrom, altitude));
        public static float PlatformWidth(float altitude) => Mathf.Lerp(2.8f, 2f, Mathf.InverseLerp(0f, SpaceFrom, altitude));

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
