using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

namespace PackTheBoxes
{
    [DisallowMultipleComponent]
    public sealed class WarehouseCelebrations : MonoBehaviour
    {
        [SerializeField] private GameObject quotaBurst;
        [FormerlySerializedAs("shiftBursts")]
        [SerializeField] private GameObject[] warehouseBursts = System.Array.Empty<GameObject>();
        [SerializeField, Min(.05f)] private float quotaParticleSize = 2.1f;
        [FormerlySerializedAs("shiftParticleSize")]
        [SerializeField, Min(.05f)] private float warehouseParticleSize = 1.35f;
        [SerializeField, Min(.1f)] private float quotaEmission = 2.25f;
        [FormerlySerializedAs("shiftEmission")]
        [SerializeField, Min(.1f)] private float warehouseEmission = 1.45f;
        [SerializeField, Min(.1f)] private float burstSpacing = .57f;
        [SerializeField, Min(1)] private int waves = 2;
        private ParticleSystem[] quotaSystems;
        private ParticleSystem[][] warehouseSystems;
        private Coroutine activeCelebration;

        private void Awake()
        {
            quotaSystems = ConfettiPlayback.Prepare(quotaBurst, quotaEmission, quotaParticleSize);
            warehouseSystems = new ParticleSystem[warehouseBursts.Length][];
            for (int i = 0; i < warehouseBursts.Length; i++)
                warehouseSystems[i] = ConfettiPlayback.Prepare(warehouseBursts[i], warehouseEmission, warehouseParticleSize);
        }

        internal void PlayQuotaReached()
        {
            if (!isActiveAndEnabled)
                return;

            ConfettiPlayback.Play(quotaBurst, quotaSystems);
            if (warehouseBursts.Length == 0)
                return;

            if (activeCelebration != null)
                StopCoroutine(activeCelebration);
            activeCelebration = StartCoroutine(PlayWaves());
        }

        private IEnumerator PlayWaves()
        {
            var delay = new WaitForSeconds(burstSpacing);
            int burstCount = waves * warehouseBursts.Length;
            for (int i = 0; i < burstCount; i++)
            {
                int point = i % warehouseBursts.Length;
                ConfettiPlayback.Play(warehouseBursts[point], warehouseSystems[point]);
                if (i + 1 < burstCount)
                    yield return delay;
            }
            activeCelebration = null;
        }

        internal void Clear()
        {
            if (activeCelebration != null)
            {
                StopCoroutine(activeCelebration);
                activeCelebration = null;
            }
            ConfettiPlayback.Stop(quotaSystems);
            if (warehouseSystems != null)
                foreach (ParticleSystem[] systems in warehouseSystems)
                    ConfettiPlayback.Stop(systems);
        }
    }

    internal static class ConfettiPlayback
    {
        internal static ParticleSystem[] Prepare(GameObject effect, float emission, float size)
        {
            if (effect == null)
                return System.Array.Empty<ParticleSystem>();
            var systems = effect.GetComponentsInChildren<ParticleSystem>(true);
            Stop(systems);
            foreach (ParticleSystem system in systems)
            {
                var main = system.main;
                main.playOnAwake = false;
                main.loop = false;
                main.stopAction = ParticleSystemStopAction.None;
                main.duration = Mathf.Min(main.duration, emission);
                if (main.startSize3D)
                {
                    main.startSizeXMultiplier *= size;
                    main.startSizeYMultiplier *= size;
                    main.startSizeZMultiplier *= size;
                }
                else
                    main.startSizeMultiplier *= size;
            }
            return systems;
        }

        internal static void Play(GameObject effect, ParticleSystem[] systems)
        {
            if (effect == null || systems == null)
                return;
            effect.SetActive(true);
            Stop(systems);
            foreach (ParticleSystem system in systems)
                if (system != null && system.gameObject.activeInHierarchy)
                    system.Play(false);
        }

        internal static void Stop(ParticleSystem[] systems)
        {
            if (systems == null)
                return;
            foreach (ParticleSystem system in systems)
                if (system != null)
                    system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
