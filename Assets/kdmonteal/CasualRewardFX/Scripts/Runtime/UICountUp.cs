using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace KDMonteal.RewardFX
{
    /// <summary>
    /// Animated number counter (coins, score, gems).
    /// Works with legacy Text directly, or with TextMeshPro through the onTextChanged event.
    /// </summary>
    public class UICountUp : MonoBehaviour
    {
        [Serializable] public class StringEvent : UnityEvent<string> { }

        public Text targetText;
        public long value;
        public string format = "N0";
        public string prefix = "";
        public string suffix = "";
        public float duration = 0.8f;
        public bool punchOnChange = true;
        public bool useUnscaledTime = true;
        [Tooltip("Hook TextMeshProUGUI.SetText here if you use TMP.")]
        public StringEvent onTextChanged = new StringEvent();

        Coroutine m_Routine;
        double m_Displayed;

        void Start() { m_Displayed = value; Refresh(value); }

        public void SetInstant(long newValue)
        {
            if (m_Routine != null) StopCoroutine(m_Routine);
            value = newValue; m_Displayed = newValue; Refresh(newValue);
        }

        public void Add(long amount) => AnimateTo(value + amount);
        public void AddInt(int amount) => Add(amount);

        public void AnimateTo(long newValue)
        {
            value = newValue;
            if (!isActiveAndEnabled) { SetInstant(newValue); return; }
            if (m_Routine != null) StopCoroutine(m_Routine);
            m_Routine = StartCoroutine(Run(m_Displayed, newValue));
            if (punchOnChange) UIPunchScale.PunchTarget(targetText != null ? targetText.transform : transform, 0.18f);
        }

        IEnumerator Run(double from, long to)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Ease.Delta(useUnscaledTime);
                m_Displayed = from + (to - from) * Ease.OutCubic(Mathf.Clamp01(t / duration));
                Refresh((long)Math.Round(m_Displayed));
                yield return null;
            }
            m_Displayed = to; Refresh(to);
            m_Routine = null;
        }

        void Refresh(long v)
        {
            string s = prefix + v.ToString(format) + suffix;
            if (targetText != null) targetText.text = s;
            onTextChanged.Invoke(s);
        }
    }
}
