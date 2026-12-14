using UnityEngine;

namespace MultiverseArcade.Syafiq.SkyJump
{
    // Varian awan pijakan: ada 4 jenis, didaftar di enum PlatformKind di bawah.
    //   Normal    (putih) : diam, aman diinjak berkali-kali.                   Muncul sejak 0 m.
    //   Moving    (biru)  : berayun kiri-kanan terus-menerus.                  Muncul sejak 50 m.
    //   Spring    (kuning): ada pegas, melontarkan Nimbo 10 m (bukan 4 m).    Muncul sejak 50 m.
    //   Vanishing (pink)  : hancur dan hilang 0,28 detik setelah diinjak.      Muncul sejak 150 m.
    // Keempatnya memakai SATU skrip yang sama (Platform.cs). Bedanya diatur dari nilai Kind:
    //   - warna      : Platform.Setup memilih material ke-(int)Kind dari daftar material,
    //   - pegas      : objek pegas hanya dinyalakan kalau Kind == Spring,
    //   - lontaran   : JumperController.Land memakai SpringHeight kalau Kind == Spring,
    //   - bergerak   : PlatformSpawner memberi ayunan (amplitude) hanya kalau Kind == Moving,
    //   - hancur     : Platform.Step mulai menghitung waktu hancur hanya kalau Kind == Vanishing.
    // Jenis mana yang keluar ditentukan PickKind (lihat di bawah) secara acak menurut ketinggian.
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

        // Rumus gravitasi: bagian pertama dari jaminan "setiap lompatan tepat 4 meter".
        // Dari fisika gerak lurus berubah beraturan (GLBB). Benda yang dilempar ke atas lalu berhenti
        // di puncak setelah t detik, menempuh tinggi h = 1/2 * g * t^2. Dibalik: g = 2 * h / t^2.
        // Jadi kita TIDAK memakai gravitasi bumi (9,8). Kita tentukan dulu yang kita mau:
        //   h = 4 m (BounceHeight) dan t = waktu ke puncak (ApexTime), lalu g dihitung dari keduanya.
        // Contoh angka:
        //   Di 0 - 50 m : t = 0,60 s  ->  g = 2 * 4 / (0,60 * 0,60) = 8 / 0,36  = 22,22 m/s^2
        //   Di 500 m    : t = 0,42 s  ->  g = 2 * 4 / (0,42 * 0,42) = 8 / 0,1764 = 45,35 m/s^2
        // Gravitasi makin besar di atas, tapi tingginya tetap 4 m karena kecepatan lompat ikut disesuaikan
        // (lanjutannya di JumperController.Jump). Yang berubah hanya cepatnya: lompatan terasa makin gesit.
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
        // Cara berpikirnya: selama di udara Nimbo bisa lari ke samping. Waktu di udara = waktu naik ke puncak
        // (1 satuan waktu) + waktu turun dari puncak sampai ketinggian pijakan tujuan.
        //   - Waktu naik selalu 1 satuan, Nimbo bisa bergeser 5,4 m (RunPerApex).
        //   - Sisa tinggi yang harus diturunkan = 4 - rise. Waktu turunnya sebanding akar((4 - rise) / 4),
        //     karena jatuh bebas: jarak sebanding kuadrat waktu.
        //   Jadi jangkauan = 5,4 * (1 + akar(1 - rise/4)), lalu dikali 0,75 sebagai cadangan
        //   supaya pemain tidak harus bermain sempurna.
        // Contoh: rise 1,8 m -> 7,05 m.  rise 2,4 m -> 6,61 m.  rise 3,2 m -> 5,86 m.
        // Hasil ini masih dibatasi lagi MaxStepX 5,6 m di PlatformSpawner, jadi jarak kiri-kanan antar
        // pijakan berurutan tidak pernah lebih dari 5,6 m. Selalu lebih kecil dari kemampuan Nimbo.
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
        // Contoh di ketinggian 200 m:
        //   pegas = 0,08.  bergerak = Lerp(0,22 ; 0,38 ; 0,33) = 0,273.  rapuh = Lerp(0,18 ; 0,34 ; 0,14) = 0,203.
        //   Garisnya: 0 ... 0,08 pegas | 0,08 ... 0,353 bergerak | 0,353 ... 0,556 rapuh | 0,556 ... 1 biasa.
        //   Kalau roll = 0,30 -> bergerak.  roll = 0,50 -> rapuh.  roll = 0,90 -> biasa.
        //   Artinya di 200 m kira-kira 8% pegas, 27% bergerak, 20% rapuh, 44% biasa.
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
