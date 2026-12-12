using UnityEngine;

namespace KDMonteal.RewardFX
{
    /// <summary>
    /// Returns a one-shot effect to the pool (or destroys it if it was not pooled)
    /// once all of its particles, including children, are dead.
    /// </summary>
    [DisallowMultipleComponent]
    public class FXAutoReturn : MonoBehaviour
    {
        [HideInInspector] public GameObject SourcePrefab;
        [Tooltip("If true, the effect is destroyed when finished when it was not spawned through RewardFX.Play.")]
        public bool destroyIfNotPooled = false;

        ParticleSystem m_System;
        float m_StartTime;

        void OnEnable()
        {
            m_System = GetComponent<ParticleSystem>();
            m_StartTime = Time.time;
        }

        void LateUpdate()
        {
            if (m_System == null) return;
            if (Time.time - m_StartTime < 0.1f) return;
            if (m_System.IsAlive(true)) return;

            if (SourcePrefab != null) RewardFX.Return(gameObject);
            else if (destroyIfNotPooled) Destroy(gameObject);
        }
    }
}
