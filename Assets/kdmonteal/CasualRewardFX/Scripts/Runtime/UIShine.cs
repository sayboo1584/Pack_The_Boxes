using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace KDMonteal.RewardFX
{
    /// <summary>
    /// Diagonal light sweep over a button or panel. No custom shader needed:
    /// it adds a RectMask2D and moves a soft band across the element.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class UIShine : MonoBehaviour
    {
        public Sprite shineSprite;
        public Color shineColor = new Color(1f, 1f, 1f, 0.55f);
        [Tooltip("Width of the band relative to the element height.")]
        public float bandWidth = 0.6f;
        public float angle = 20f;
        public float sweepDuration = 0.6f;
        [Tooltip("Seconds between sweeps. 0 = only when Play() is called.")]
        public float interval = 2.5f;
        public bool useUnscaledTime = true;

        RectTransform m_Band;
        Image m_BandImage;
        RectTransform m_Rect;
        Coroutine m_Loop;

        void Awake()
        {
            m_Rect = (RectTransform)transform;
            if (GetComponent<RectMask2D>() == null) gameObject.AddComponent<RectMask2D>();
            var go = new GameObject("Shine", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            m_Band = (RectTransform)go.transform;
            var img = go.GetComponent<Image>();
            m_BandImage = img;
            img.sprite = shineSprite;
            img.color = shineColor;
            img.raycastTarget = false;
            m_Band.anchorMin = m_Band.anchorMax = new Vector2(0f, 0.5f);
            m_Band.pivot = new Vector2(0.5f, 0.5f);
            m_Band.localRotation = Quaternion.Euler(0, 0, -angle);
            go.SetActive(false);
        }

        void OnEnable()
        {
            if (interval > 0f) m_Loop = StartCoroutine(Loop());
        }

        void OnDisable()
        {
            m_Loop = null;
            if (m_Band != null) m_Band.gameObject.SetActive(false);
        }

        IEnumerator Loop()
        {
            while (true)
            {
                yield return Sweep();
                float t = 0f;
                while (t < interval) { t += Ease.Delta(useUnscaledTime); yield return null; }
            }
        }

        public void Play()
        {
            if (isActiveAndEnabled) StartCoroutine(Sweep());
        }

        IEnumerator Sweep()
        {
            var size = m_Rect.rect.size;
            float h = size.y * 2.2f;
            float w = Mathf.Max(8f, size.y * bandWidth);
            m_Band.sizeDelta = new Vector2(w, h);
            m_BandImage.sprite = shineSprite;
            m_BandImage.color = shineColor;
            m_Band.SetAsLastSibling();
            m_Band.gameObject.SetActive(true);
            float from = -w, to = size.x + w;
            float t = 0f;
            while (t < sweepDuration)
            {
                t += Ease.Delta(useUnscaledTime);
                float k = Ease.InOutQuad(Mathf.Clamp01(t / sweepDuration));
                m_Band.anchoredPosition = new Vector2(Mathf.Lerp(from, to, k), 0f);
                yield return null;
            }
            m_Band.gameObject.SetActive(false);
        }
    }
}
