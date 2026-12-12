using System.Collections.Generic;
using UnityEngine;

namespace KDMonteal.RewardFX
{
    /// <summary>
    /// Entry point of the pack. Plays any effect prefab with automatic pooling.
    /// Example: RewardFX.Play(coinBurstPrefab, transform.position);
    /// </summary>
    public static class RewardFX
    {
        static readonly Dictionary<GameObject, Stack<GameObject>> s_Pool = new Dictionary<GameObject, Stack<GameObject>>();
        static Transform s_Root;

        // Resets static state when Domain Reload is disabled (Enter Play Mode Options).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Pool.Clear();
            s_Root = null;
            Ease.ForceScaledTime = false;
        }

        static Transform Root
        {
            get
            {
                if (s_Root == null)
                {
                    var go = new GameObject("[RewardFX Pool]");
                    Object.DontDestroyOnLoad(go);
                    s_Root = go.transform;
                }
                return s_Root;
            }
        }

        /// <summary>Plays an effect at a world position. Returns the root ParticleSystem.</summary>
        public static ParticleSystem Play(GameObject prefab, Vector3 position, float scale = 1f, Transform parent = null)
        {
            if (prefab == null) return null;
            GameObject instance = null;
            if (s_Pool.TryGetValue(prefab, out var stack))
            {
                while (stack.Count > 0 && instance == null) instance = stack.Pop();
            }
            if (instance == null)
            {
                instance = Object.Instantiate(prefab, Root);
                var auto = instance.GetComponent<FXAutoReturn>();
                if (auto == null) auto = instance.AddComponent<FXAutoReturn>();
                auto.SourcePrefab = prefab;
            }

            var t = instance.transform;
            t.SetParent(parent != null ? parent : Root, false);
            t.position = position;
            t.localScale = prefab.transform.localScale * scale;
            instance.SetActive(true);

            var ps = instance.GetComponent<ParticleSystem>();
            if (ps != null)
            {
                ps.Clear(true);
                ps.Play(true);
            }
            return ps;
        }

        /// <summary>Plays an effect on top of a UI element (Canvas in Screen Space - Camera or World Space).</summary>
        public static ParticleSystem PlayAtUI(GameObject prefab, RectTransform target, Camera worldCamera = null, float scale = 1f)
        {
            if (target == null) return null;
            return Play(prefab, UIToWorld(target, worldCamera), scale);
        }

        /// <summary>Converts the position of a UI element into a world position in front of the camera.</summary>
        public static Vector3 UIToWorld(RectTransform target, Camera worldCamera = null, float depth = 5f)
        {
            if (worldCamera == null) worldCamera = Camera.main;
            var canvas = target.GetComponentInParent<Canvas>();
            Camera uiCam = null;
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) uiCam = canvas.worldCamera;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCam, target.position);
            if (worldCamera == null) return target.position;
            if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceCamera && canvas.worldCamera == worldCamera)
                depth = canvas.planeDistance - 0.5f;
            var world = worldCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
            return world;
        }

        /// <summary>Stops a looping effect and returns it to the pool when its particles die.</summary>
        public static void Stop(ParticleSystem ps)
        {
            if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>Pre-instantiates effects to avoid hiccups the first time they play.</summary>
        public static void Prewarm(GameObject prefab, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var ps = Play(prefab, new Vector3(0, -9999, 0));
                if (ps != null) Return(ps.gameObject);
            }
        }

        internal static void Return(GameObject instance)
        {
            if (instance == null) return;
            var auto = instance.GetComponent<FXAutoReturn>();
            if (auto == null || auto.SourcePrefab == null)
            {
                Object.Destroy(instance);
                return;
            }
            instance.SetActive(false);
            instance.transform.SetParent(Root, false);
            if (!s_Pool.TryGetValue(auto.SourcePrefab, out var stack))
            {
                stack = new Stack<GameObject>();
                s_Pool[auto.SourcePrefab] = stack;
            }
            stack.Push(instance);
        }

        /// <summary>Destroys every pooled instance (call when changing scenes if you want to free memory).</summary>
        public static void ClearPool()
        {
            foreach (var kv in s_Pool)
                foreach (var go in kv.Value)
                    if (go != null) Object.Destroy(go);
            s_Pool.Clear();
        }
    }
}
