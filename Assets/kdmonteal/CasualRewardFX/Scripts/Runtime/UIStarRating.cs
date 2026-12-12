using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace KDMonteal.RewardFX
{
    /// <summary>
    /// "Level complete" star reveal: stars pop in one by one with a slam, punch and particle burst.
    /// Assign star Images (they are tinted between emptyColor and filledColor).
    /// </summary>
    public class UIStarRating : MonoBehaviour
    {
        public Image[] stars;
        public Color emptyColor = new Color(0.25f, 0.2f, 0.4f, 1f);
        public Color filledColor = new Color(1f, 0.82f, 0.2f, 1f);
        public float delayBetween = 0.32f;
        public float popDuration = 0.35f;
        [Tooltip("Optional particle effect per star (Screen Space - Camera canvas).")]
        public GameObject starFX;
        public float starFXScale = 0.6f;
        public UnityEvent onStarFilled = new UnityEvent();
        public UnityEvent onComplete = new UnityEvent();

        public void ResetStars()
        {
            StopAllCoroutines();
            if (stars == null) return;
            foreach (var s in stars)
            {
                if (s == null) continue;
                s.color = emptyColor;
                s.transform.localScale = Vector3.one;
            }
        }

        public void Show(int filled)
        {
            ResetStars();
            if (isActiveAndEnabled) StartCoroutine(Run(Mathf.Clamp(filled, 0, stars.Length)));
        }

        IEnumerator Run(int filled)
        {
            yield return Ease.Wait(0.15f);
            for (int i = 0; i < filled; i++)
            {
                var s = stars[i];
                if (s == null) continue;
                float t = 0f;
                while (t < popDuration)
                {
                    t += Ease.Delta(true);
                    float k = Mathf.Clamp01(t / popDuration);
                    float scale = Mathf.Lerp(2.2f, 1f, Ease.OutBack(k, 2.5f));
                    s.transform.localScale = Vector3.one * scale;
                    s.color = Color.Lerp(emptyColor, filledColor, Mathf.Clamp01(k * 3f));
                    yield return null;
                }
                s.transform.localScale = Vector3.one;
                UIPunchScale.PunchTarget(transform, 0.06f);
                if (starFX != null) RewardFX.PlayAtUI(starFX, (RectTransform)s.transform, null, starFXScale);
                onStarFilled.Invoke();
                yield return Ease.Wait(delayBetween);
            }
            onComplete.Invoke();
        }
    }
}
