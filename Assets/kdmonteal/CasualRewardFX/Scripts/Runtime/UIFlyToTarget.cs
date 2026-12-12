using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace KDMonteal.RewardFX
{
    /// <summary>
    /// The classic "coins fly to the counter" effect. Spawns UI icons at a source,
    /// bursts them out and flies them along curved paths into a target, punching the target on arrival.
    /// Works with every Canvas render mode because it only uses UI Images.
    /// </summary>
    public class UIFlyToTarget : MonoBehaviour
    {
        [Header("Setup")]
        public Sprite iconSprite;
        public Vector2 iconSize = new Vector2(70, 70);
        [Tooltip("Parent for the flying icons. Defaults to the root Canvas.")]
        public RectTransform container;
        public RectTransform defaultTarget;

        [Header("Motion")]
        [Range(1, 60)] public int count = 12;
        public float burstRadius = 160f;
        public float burstDuration = 0.35f;
        public float flyDuration = 0.6f;
        public float stagger = 0.045f;
        [Tooltip("How much the path curves sideways (0 = straight line).")]
        public float curve = 0.35f;
        public float endScale = 0.7f;
        public bool useUnscaledTime = true;

        [Header("On Arrival")]
        public bool punchTarget = true;
        [Tooltip("Optional particle effect played at the target each time an icon arrives (Screen Space - Camera canvas).")]
        public GameObject arrivalFX;
        public float arrivalFXScale = 0.6f;

        [Header("Events")]
        public UnityEvent onEachArrive = new UnityEvent();
        public UnityEvent onComplete = new UnityEvent();

        /// <summary>Fly icons from a source rect to the default target.</summary>
        public void Play(RectTransform source) => Play(source, defaultTarget, count, null);

        public void Play(RectTransform source, RectTransform target, int amount, Action onDone)
        {
            if (source == null || target == null || iconSprite == null) return;
            StartCoroutine(Run(source.position, target, Mathf.Max(1, amount), onDone));
        }

        RectTransform ResolveContainer(RectTransform target)
        {
            if (container != null) return container;
            var canvas = target.GetComponentInParent<Canvas>();
            return canvas != null ? (RectTransform)canvas.rootCanvas.transform : (RectTransform)target.parent;
        }

        IEnumerator Run(Vector3 sourceWorld, RectTransform target, int amount, Action onDone)
        {
            var parent = ResolveContainer(target);
            int arrived = 0;
            for (int i = 0; i < amount; i++)
            {
                StartCoroutine(FlyOne(parent, sourceWorld, target, i * stagger, () =>
                {
                    arrived++;
                    if (punchTarget) UIPunchScale.PunchTarget(target, 0.2f);
                    if (arrivalFX != null) RewardFX.PlayAtUI(arrivalFX, target, null, arrivalFXScale);
                    onEachArrive.Invoke();
                }));
            }
            while (arrived < amount) yield return null;
            onComplete.Invoke();
            onDone?.Invoke();
        }

        IEnumerator FlyOne(RectTransform parent, Vector3 sourceWorld, RectTransform target, float delay, Action arrive)
        {
            var go = new GameObject("FlyIcon", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = iconSize;
            rt.position = sourceWorld;
            rt.localScale = Vector3.zero;
            var img = go.GetComponent<Image>();
            img.sprite = iconSprite;
            img.raycastTarget = false;
            img.preserveAspect = true;

            float scaleFactor = parent.lossyScale.x <= 0f ? 1f : parent.lossyScale.x;
            Vector2 dir = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(0.35f, 1f);
            Vector3 burstPos = sourceWorld + (Vector3)(dir * burstRadius * scaleFactor);
            float spin = UnityEngine.Random.Range(-180f, 180f);

            // Burst out
            float t = 0f;
            while (t < burstDuration)
            {
                t += Ease.Delta(useUnscaledTime);
                float k = Mathf.Clamp01(t / burstDuration);
                rt.position = Vector3.LerpUnclamped(sourceWorld, burstPos, Ease.OutCubic(k));
                rt.localScale = Vector3.one * Ease.OutBack(k);
                rt.localRotation = Quaternion.Euler(0, 0, spin * k * 0.3f);
                yield return null;
            }

            // Wait (stagger)
            t = 0f;
            while (t < delay) { t += Ease.Delta(useUnscaledTime); yield return null; }

            // Fly to target along a curve
            Vector3 start = rt.position;
            t = 0f;
            while (t < flyDuration)
            {
                t += Ease.Delta(useUnscaledTime);
                float k = Mathf.Clamp01(t / flyDuration);
                Vector3 end = target.position;
                Vector3 mid = (start + end) * 0.5f;
                Vector3 perp = Vector3.Cross((end - start).normalized, Vector3.forward);
                Vector3 ctrl = mid + perp * (end - start).magnitude * curve * Mathf.Sign(dir.x == 0 ? 1 : dir.x);
                rt.position = Ease.Bezier(start, ctrl, end, Ease.InCubic(k) * 0.6f + Ease.InOutQuad(k) * 0.4f);
                rt.localScale = Vector3.one * Mathf.Lerp(1f, endScale, k);
                rt.localRotation = Quaternion.Euler(0, 0, spin * (0.3f + k * 0.7f));
                yield return null;
            }
            Destroy(go);
            arrive?.Invoke();
        }
    }
}
