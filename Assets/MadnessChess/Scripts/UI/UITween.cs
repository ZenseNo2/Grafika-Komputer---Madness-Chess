using System.Collections;
using UnityEngine;

namespace MadnessChess
{
    /// <summary>Tiny tween helpers for UI (coroutines, unscaled time). No extra packages needed.</summary>
    public static class UITween
    {
        public static float EaseOutCubic(float t) { t = Mathf.Clamp01(t); float u = 1f - t; return 1f - u * u * u; }
        public static float EaseInOut(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        public static float EaseOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        public static IEnumerator Fade(CanvasGroup g, float to, float seconds)
        {
            if (g == null) yield break;
            float from = g.alpha;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.01f, seconds))
            {
                if (g == null) yield break;
                g.alpha = Mathf.Lerp(from, to, EaseOutCubic(t));
                yield return null;
            }
            if (g != null) g.alpha = to;
        }

        /// <summary>Fade + slide in from an offset + slight scale settle.</summary>
        public static IEnumerator PopIn(CanvasGroup g, RectTransform rt, Vector2 home, Vector2 offset, float seconds)
        {
            if (g == null || rt == null) yield break;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.01f, seconds))
            {
                if (g == null || rt == null) yield break;
                float e = EaseOutCubic(t);
                g.alpha = e;
                rt.anchoredPosition = Vector2.Lerp(home + offset, home, e);
                rt.localScale = Vector3.one * Mathf.Lerp(1.04f, 1f, EaseOutBack(t));
                yield return null;
            }
            g.alpha = 1f;
            rt.anchoredPosition = home;
            rt.localScale = Vector3.one;
        }

        /// <summary>Quick scale "pop" to draw the eye.</summary>
        public static IEnumerator Punch(RectTransform rt, float amount, float seconds)
        {
            if (rt == null) yield break;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.01f, seconds))
            {
                if (rt == null) yield break;
                float s = 1f + Mathf.Sin(t * Mathf.PI) * amount * (1f - t);
                rt.localScale = Vector3.one * s;
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
        }
    }
}
