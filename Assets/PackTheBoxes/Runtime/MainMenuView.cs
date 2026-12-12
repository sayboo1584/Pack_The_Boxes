using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PackTheBoxes
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class MainMenuView : MonoBehaviour
    {
        [SerializeField] private RectTransform title;
        [SerializeField] private TMP_Text status;
        [SerializeField] private Button soloNew;
        [SerializeField] private Button soloContinue;
        [SerializeField] private Button hostNew;
        [SerializeField] private Button hostContinue;
        [SerializeField] private Button join;
        [SerializeField] private Button quit;

        [Header("Title rhythm")]
        [SerializeField] private RectTransform[] titleLetters;
        [SerializeField, Range(0f, .3f)] private float pulseScale = .12f;

        private void Update()
        {
            float beat = 0f;
            bool playing = WarehouseAudio.Active != null && WarehouseAudio.Active.TryGetMenuBeat(out beat);
            if (titleLetters == null)
                return;
            for (int i = 0; i < titleLetters.Length; i++)
            {
                float elapsed = Mathf.Repeat(beat - i * .25f, 4f);
                float amount = playing && elapsed < .62f
                    ? Mathf.Sin(Mathf.PI * elapsed / .62f) * pulseScale : 0f;
                titleLetters[i].localScale = Vector3.one * (1f + amount);
            }
        }

        internal TMP_Text Status => status;
        internal Button SoloContinue => soloContinue;
        internal Button HostContinue => hostContinue;

        internal void Bind(WarehouseSettings copy, Action<bool> startSolo, Action<bool> host, Action showJoin)
        {
            foreach (TMP_Text text in GetComponentsInChildren<TMP_Text>(true))
                WarehouseText.ApplyFont(text);

            BindButton(soloNew, copy.newSoloLabel, () => startSolo(false));
            soloContinue.onClick.AddListener(() => startSolo(true));
            BindButton(hostNew, copy.newHostLabel, () => host(false));
            hostContinue.onClick.AddListener(() => host(true));
            BindButton(join, copy.joinLabel, showJoin);
            BindButton(quit, copy.quitGameLabel, () => Application.Quit());
        }

        private static void BindButton(Button button, string label, Action action)
        {
            button.GetComponentInChildren<TMP_Text>().text = label;
            button.onClick.AddListener(() => action());
        }
    }
}
