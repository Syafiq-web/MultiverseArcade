using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>Kurva easing untuk sinematik hub. Input dan output 0..1.</summary>
    public static class Ease
    {
        public static float InQuad(float t) => t * t;
        public static float InCubic(float t) => t * t * t;
        public static float OutQuad(float t) => 1f - (1f - t) * (1f - t);
        public static float OutCubic(float t) { float u = 1f - t; return 1f - u * u * u; }

        /// <summary>Melewati target sedikit lalu kembali: terasa "memantul" saat panel muncul.</summary>
        public static float OutBack(float t, float overshoot = 1.6f)
        {
            float u = t - 1f;
            return 1f + u * u * ((overshoot + 1f) * u + overshoot);
        }

        public static float Clamp01Range(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));
    }
}
