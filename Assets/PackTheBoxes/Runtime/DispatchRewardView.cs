using TMPro;
using UnityEngine;

namespace PackTheBoxes
{
    [DisallowMultipleComponent]
    public sealed class DispatchRewardView : MonoBehaviour
    {
        [SerializeField] private GameObject confetti;
        [SerializeField] private TMP_Text[] rewards = System.Array.Empty<TMP_Text>();
        [SerializeField, Min(.1f)] private float duration = 1.45f;
        [SerializeField, Min(0f)] private float rise = .75f;
        [SerializeField, Min(.1f)] private float emissionDuration = 1.25f;
        [SerializeField, Min(.05f)] private float particleSize = .55f;
        [SerializeField] private Color rewardColor = new Color32(237, 246, 145, 255);

        private ParticleSystem[] systems;
        private Vector3[] positions;
        private float[] remaining;
        private Camera cameraView;
        private int nextReward;

        private void Awake()
        {
            positions = new Vector3[rewards.Length];
            remaining = new float[rewards.Length];
            for (int i = 0; i < rewards.Length; i++)
            {
                positions[i] = rewards[i].rectTransform.anchoredPosition3D;
                rewards[i].gameObject.SetActive(false);
            }

            systems = ConfettiPlayback.Prepare(confetti, emissionDuration, particleSize);
        }

        internal void Play(int amount)
        {
            WarehouseAudio.Active?.Spatial(WarehouseSound.Dispatch, transform.position);
            if (rewards.Length != 0)
            {
                int index = nextReward;
                nextReward = (nextReward + 1) % rewards.Length;
                TMP_Text label = rewards[index];
                label.text = $"+${amount:N0}";
                label.color = rewardColor;
                label.rectTransform.anchoredPosition3D = positions[index];
                label.gameObject.SetActive(true);
                remaining[index] = duration;
                FaceCamera(label);
            }

            ConfettiPlayback.Play(confetti, systems);
        }

        private void Update()
        {
            for (int i = 0; i < remaining.Length; i++)
            {
                if (remaining[i] <= 0f)
                    continue;

                remaining[i] -= Time.deltaTime;
                TMP_Text label = rewards[i];
                if (remaining[i] <= 0f)
                {
                    label.gameObject.SetActive(false);
                    continue;
                }

                float progress = 1f - Mathf.Clamp01(remaining[i] / duration);
                label.rectTransform.anchoredPosition3D = positions[i] + Vector3.up * rise * Mathf.SmoothStep(0f, 1f, progress);
                Color tint = rewardColor;
                tint.a *= Mathf.Clamp01((1f - progress) * 3f);
                label.color = tint;
                FaceCamera(label);
            }
        }

        private void FaceCamera(TMP_Text label)
        {
            if (cameraView == null)
                cameraView = Camera.main;
            if (cameraView == null)
                return;

            Vector3 away = label.transform.position - cameraView.transform.position;
            if (away.sqrMagnitude > .001f)
                label.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }
    }
}
