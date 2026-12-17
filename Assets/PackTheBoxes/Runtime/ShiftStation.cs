using System.Collections;
using UnityEngine;
using TMPro;

namespace PackTheBoxes
{
    [DisallowMultipleComponent]
    public sealed class ShiftStation : MonoBehaviour
    {
        [SerializeField] private StationKind kind;
        [SerializeField] private TMP_Text title;
        [SerializeField] private Transform leverHandle;
        [SerializeField] private Vector3 hingeAxis = Vector3.up;
        [SerializeField] private float pullAngle = -52f;
        [SerializeField, Min(.01f)] private float pullSeconds = .18f;
        [SerializeField, Min(0f)] private float holdSeconds = .12f;
        [SerializeField, Min(.01f)] private float returnSeconds = .30f;

        private Quaternion restingRotation;
        private Coroutine pull;

        internal ShiftController Shift { get; private set; }
        internal StationKind Kind => kind;
        internal string Title => title != null ? title.text : string.Empty;

        private void Awake()
        {
            if (title != null)
            {
                title.enableAutoSizing = false;
                title.fontSize *= .85f;
            }

            if (leverHandle != null)
                restingRotation = leverHandle.localRotation;
        }

        internal void Bind(ShiftController shift)
        {
            Shift = shift;
            if (shift == null)
                ResetHandle();
        }

        internal void Pull()
        {
            if (leverHandle == null || !isActiveAndEnabled)
                return;
            if (pull != null)
                StopCoroutine(pull);

            pull = StartCoroutine(PlayPull());
        }

        private IEnumerator PlayPull()
        {
            Quaternion pulled = restingRotation * Quaternion.AngleAxis(pullAngle, hingeAxis.normalized);
            yield return RotateTo(pulled, pullSeconds);
            yield return new WaitForSeconds(holdSeconds);
            yield return RotateTo(restingRotation, returnSeconds);
            pull = null;
        }

        private IEnumerator RotateTo(Quaternion target, float duration)
        {
            Quaternion start = leverHandle.localRotation;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                leverHandle.localRotation = Quaternion.Slerp(start, target, Mathf.SmoothStep(0f, 1f, elapsed / duration));
                yield return null;
            }
            leverHandle.localRotation = target;
        }

        private void OnDisable() => ResetHandle();

        private void ResetHandle()
        {
            if (pull != null)
            {
                StopCoroutine(pull);
                pull = null;
            }

            if (leverHandle != null)
                leverHandle.localRotation = restingRotation;
        }
    }
}
