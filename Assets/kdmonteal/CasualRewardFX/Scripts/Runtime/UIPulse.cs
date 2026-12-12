using UnityEngine;

namespace KDMonteal.RewardFX
{
    /// <summary>Idle "breathing" scale and optional wobble to attract attention to a button or reward.</summary>
    public class UIPulse : MonoBehaviour
    {
        public float scaleAmount = 0.06f;
        public float speed = 2.2f;
        [Tooltip("Degrees of rotation wobble (0 = none).")]
        public float wobble = 0f;
        public bool useUnscaledTime = true;

        Vector3 m_BaseScale;
        Quaternion m_BaseRot;
        float m_Time;

        void OnEnable()
        {
            m_BaseScale = transform.localScale;
            m_BaseRot = transform.localRotation;
            m_Time = Random.value * 10f;
        }

        void OnDisable()
        {
            transform.localScale = m_BaseScale;
            transform.localRotation = m_BaseRot;
        }

        void Update()
        {
            m_Time += Ease.Delta(useUnscaledTime) * speed;
            float s = 1f + Mathf.Sin(m_Time) * scaleAmount;
            transform.localScale = m_BaseScale * s;
            if (wobble > 0f)
                transform.localRotation = m_BaseRot * Quaternion.Euler(0, 0, Mathf.Sin(m_Time * 1.3f) * wobble);
        }
    }
}
