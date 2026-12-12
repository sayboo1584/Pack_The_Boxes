using System.Collections;
using UnityEngine;

namespace KDMonteal.RewardFX
{
    /// <summary>Small set of easing functions used by the UI Juice components (no tween library required).</summary>
    public static class Ease
    {
        public static float OutQuad(float t) => 1f - (1f - t) * (1f - t);
        public static float InQuad(float t) => t * t;
        public static float InOutQuad(float t) => t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float InCubic(float t) => t * t * t;

        public static float OutBack(float t, float overshoot = 1.70158f)
        {
            float c3 = overshoot + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + overshoot * Mathf.Pow(t - 1f, 2f);
        }

        public static float OutElastic(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            const float c4 = (2f * Mathf.PI) / 3f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }

        /// <summary>Decaying sine used for "punch" effects. Returns 0 at t=0 and t=1.</summary>
        public static float Punch(float t, int vibrato = 2)
        {
            if (t <= 0f || t >= 1f) return 0f;
            return Mathf.Sin(t * Mathf.PI * (vibrato * 2f - 1f)) * (1f - t);
        }

        public static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        /// <summary>When true, every UI Juice component uses scaled time (useful for video capture or slow-motion).</summary>
        public static bool ForceScaledTime = false;

        public static float Delta(bool unscaled) => (unscaled && !ForceScaledTime) ? Time.unscaledDeltaTime : Time.deltaTime;

        public static IEnumerator Wait(float seconds, bool unscaled = true)
        {
            float t = 0f;
            while (t < seconds) { t += Delta(unscaled); yield return null; }
        }
    }
}
