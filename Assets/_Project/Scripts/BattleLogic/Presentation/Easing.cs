using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>Each takes and returns 0 to 1, except InOutElastic and OutBack, which overshoot on the way.</summary>
    internal static class Easing
    {
        private const float ELASTIC_PERIOD = 2f * Mathf.PI / 4.5f;
        private const float BACK_OVERSHOOT = 1.70158f;

        public static float InCubic(float t)
        {
            return t * t * t;
        }

        public static float OutCubic(float t)
        {
            return 1f - InCubic(1f - t);
        }

        public static float InOutCubic(float t)
        {
            return t < 0.5f ? 4f * InCubic(t) : 1f - InCubic(2f - 2f * t) * 0.5f;
        }

        /// <summary>Overshoots a little past 1 before settling.</summary>
        public static float OutBack(float t)
        {
            var u = t - 1f;
            return 1f + (BACK_OVERSHOOT + 1f) * u * u * u + BACK_OVERSHOOT * u * u;
        }

        public static float OutExpo(float t)
        {
            return t >= 1f ? 1f : 1f - Mathf.Pow(2f, -10f * t);
        }

        public static float InOutElastic(float t)
        {
            if (t <= 0f || t >= 1f)
            {
                return Mathf.Clamp01(t);
            }

            var wave = Mathf.Sin((20f * t - 11.125f) * ELASTIC_PERIOD);

            return t < 0.5f ? -Mathf.Pow(2f, 20f * t - 10f) * wave * 0.5f : Mathf.Pow(2f, 10f - 20f * t) * wave * 0.5f + 1f;
        }
    }
}
