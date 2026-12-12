using System.Collections;
using UnityEngine;

namespace KDMonteal.RewardFX
{
    /// <summary>Elastic "punch" scale. Call Punch() from code or from a UnityEvent (e.g. Button.onClick).</summary>
    [DisallowMultipleComponent]
    public class UIPunchScale : MonoBehaviour
    {
        [Tooltip("Extra scale added at the peak of the punch (0.25 = +25%).")]
        public float strength = 0.25f;
        public float duration = 0.35f;
        [Range(1, 6)] public int vibrato = 2;
        public bool useUnscaledTime = true;

        Vector3 m_BaseScale;
        Coroutine m_Routine;
        bool m_HasBase;

        void Awake() { CacheBase(); }

        void CacheBase()
        {
            if (m_HasBase) return;
            m_BaseScale = transform.localScale;
            m_HasBase = true;
        }

        void OnDisable()
        {
            if (m_HasBase) transform.localScale = m_BaseScale;
            m_Routine = null;
        }

        public void Punch() => Punch(strength);

        public void Punch(float customStrength)
        {
            CacheBase();
            if (!isActiveAndEnabled) return;
            if (m_Routine != null) StopCoroutine(m_Routine);
            m_Routine = StartCoroutine(Run(customStrength));
        }

        IEnumerator Run(float s)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Ease.Delta(useUnscaledTime);
                float k = Ease.Punch(Mathf.Clamp01(t / duration), vibrato);
                transform.localScale = m_BaseScale * (1f + k * s);
                yield return null;
            }
            transform.localScale = m_BaseScale;
            m_Routine = null;
        }

        /// <summary>Adds (if needed) and triggers a punch on any transform.</summary>
        public static void PunchTarget(Transform target, float strength = 0.25f)
        {
            if (target == null) return;
            var p = target.GetComponent<UIPunchScale>();
            if (p == null) p = target.gameObject.AddComponent<UIPunchScale>();
            p.Punch(strength);
        }
    }
}
