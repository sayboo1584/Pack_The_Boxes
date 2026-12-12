using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace KDMonteal.RewardFX
{
    /// <summary>"+100" style floating text that pops, rises and fades. Use UIFloatingText.Spawn(...).</summary>
    public static class UIFloatingText
    {
        public static Text Spawn(RectTransform at, string message, Color color, Font font = null,
            int fontSize = 64, float rise = 140f, float duration = 0.9f)
        {
            if (at == null) return null;
            var canvas = at.GetComponentInParent<Canvas>();
            if (canvas == null) return null;
            var parent = (RectTransform)canvas.rootCanvas.transform;

            var go = new GameObject("FloatingText", typeof(RectTransform), typeof(Text), typeof(Outline));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(600, fontSize * 1.6f);
            rt.position = at.position;
            var txt = go.GetComponent<Text>();
            txt.text = message;
            txt.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.raycastTarget = false;
            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, 0.45f);
            outline.effectDistance = new Vector2(3, -3);

            var runner = go.AddComponent<FloatingTextRunner>();
            runner.Begin(rise, duration);
            return txt;
        }

        class FloatingTextRunner : MonoBehaviour
        {
            public void Begin(float rise, float duration) => StartCoroutine(Run(rise, duration));

            IEnumerator Run(float rise, float duration)
            {
                var rt = (RectTransform)transform;
                var txt = GetComponent<Text>();
                var outline = GetComponent<Outline>();
                Vector2 start = rt.anchoredPosition;
                Color c = txt.color;
                Color oc = outline.effectColor;
                float t = 0f;
                while (t < duration)
                {
                    t += Ease.Delta(true);
                    float k = Mathf.Clamp01(t / duration);
                    rt.anchoredPosition = start + Vector2.up * rise * Ease.OutCubic(k);
                    rt.localScale = Vector3.one * (k < 0.25f ? Ease.OutBack(k / 0.25f) : 1f);
                    float a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
                    txt.color = new Color(c.r, c.g, c.b, c.a * a);
                    outline.effectColor = new Color(oc.r, oc.g, oc.b, oc.a * a);
                    yield return null;
                }
                Destroy(gameObject);
            }
        }
    }
}
