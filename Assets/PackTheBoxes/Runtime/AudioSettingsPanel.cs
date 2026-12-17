using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PackTheBoxes
{
    internal sealed class AudioSettingsPanel
    {
        private static readonly Color Ink = new Color32(13, 22, 25, 248);
        private static readonly Color Paper = new Color32(235, 244, 238, 255);
        private static readonly Color Accent = new Color32(226, 245, 100, 255);
        private static readonly Color Track = new Color32(63, 78, 80, 255);

        private readonly WarehouseAudio audio;
        private readonly Button entry;
        private readonly GameObject overlay;
        private readonly Slider music;
        private readonly Slider ambience;
        private readonly Slider effects;

        internal AudioSettingsPanel(Transform canvas, WarehouseAudio audio)
        {
            this.audio = audio;
            TMP_FontAsset font = WarehouseMenu.CreateFont();

            Image entryImage = WarehouseMenu.Panel(canvas, "Audio settings", Accent);
            RectTransform entryRect = entryImage.rectTransform;
            entryRect.anchorMin = entryRect.anchorMax = new Vector2(1f, 0f);
            entryRect.pivot = new Vector2(1f, 0f);
            entryRect.anchoredPosition = new Vector2(-48f, 42f);
            entryRect.sizeDelta = new Vector2(230f, 58f);
            entry = entryImage.gameObject.AddComponent<Button>();
            entry.targetGraphic = entryImage;
            entry.onClick.AddListener(Open);
            entryImage.gameObject.AddComponent<MenuButtonFeedback>();
            MakeLabel(entryRect, font, "오디오 설정", 24, 16f, 0f, 200f, 56f, Ink);

            Image shade = WarehouseMenu.Panel(canvas, "Audio settings overlay", new Color32(0, 0, 0, 170));
            overlay = shade.gameObject;
            RectTransform shadeRect = shade.rectTransform;
            shadeRect.anchorMin = Vector2.zero;
            shadeRect.anchorMax = Vector2.one;
            shadeRect.offsetMin = shadeRect.offsetMax = Vector2.zero;

            Image card = WarehouseMenu.Panel(shadeRect, "Audio settings panel", Ink);
            RectTransform cardRect = card.rectTransform;
            cardRect.anchorMin = cardRect.anchorMax = new Vector2(.5f, .5f);
            cardRect.pivot = new Vector2(.5f, .5f);
            cardRect.anchoredPosition = Vector2.zero;
            cardRect.sizeDelta = new Vector2(590f, 490f);

            MakeLabel(cardRect, font, "오디오 설정", 36, 40f, 20f, 500f, 58f, Paper);
            music = MakeSlider(cardRect, font, "배경 음악", 91f, audio.MusicLevel, audio.SetMusicLevel);
            ambience = MakeSlider(cardRect, font, "배경 환경음", 187f, audio.AmbienceLevel, audio.SetAmbienceLevel);
            effects = MakeSlider(cardRect, font, "효과음", 283f, audio.EffectsLevel, audio.SetEffectsLevel);

            Image closeImage = WarehouseMenu.Panel(cardRect, "Close audio settings", Accent);
            WarehouseMenu.Place(closeImage.rectTransform, 40f, 410f, 510f, 54f);
            Button close = closeImage.gameObject.AddComponent<Button>();
            close.targetGraphic = closeImage;
            close.onClick.AddListener(Close);
            closeImage.gameObject.AddComponent<MenuButtonFeedback>();
            MakeLabel(closeImage.rectTransform, font, "돌아가기", 24, 16f, 0f, 470f, 54f, Ink);
            overlay.SetActive(false);
        }

        internal void SetEntryVisible(bool visible)
        {
            entry.gameObject.SetActive(visible);
            if (!visible)
                Close();
        }

        private void Open()
        {
            overlay.SetActive(true);
            music.SetValueWithoutNotify(audio.MusicLevel);
            ambience.SetValueWithoutNotify(audio.AmbienceLevel);
            effects.SetValueWithoutNotify(audio.EffectsLevel);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(music.gameObject);
        }

        internal void Close()
        {
            if (!overlay.activeSelf)
                return;
            overlay.SetActive(false);
            audio.SaveLevels();
            if (entry.gameObject.activeInHierarchy && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(entry.gameObject);
        }

        internal bool CloseIfOpen()
        {
            if (!overlay.activeSelf)
                return false;
            Close();
            return true;
        }

        private static TextMeshProUGUI MakeLabel(Transform parent, TMP_FontAsset font, string text,
            int size, float x, float y, float width, float height, Color color)
        {
            var label = (TextMeshProUGUI)WarehouseMenu.Label(parent, font, text, size, x, y, color);
            label.rectTransform.sizeDelta = new Vector2(width, height);
            return label;
        }

        private static Slider MakeSlider(Transform parent, TMP_FontAsset font, string title,
            float y, float value, UnityEngine.Events.UnityAction<float> onChange)
        {
            MakeLabel(parent, font, title, 24, 40f, y, 330f, 35f, Paper);
            TextMeshProUGUI percent = MakeLabel(parent, font, "", 22, 420f, y, 130f, 35f, Accent);
            percent.alignment = TextAlignmentOptions.MidlineRight;

            Image hitArea = WarehouseMenu.Panel(parent, title + " slider", Color.clear);
            WarehouseMenu.Place(hitArea.rectTransform, 40f, y + 39f, 510f, 34f);
            Slider slider = hitArea.gameObject.AddComponent<Slider>();
            slider.transition = Selectable.Transition.ColorTint;

            Image track = WarehouseMenu.Panel(hitArea.transform, "Track", Track);
            RectTransform trackRect = track.rectTransform;
            trackRect.anchorMin = new Vector2(0f, .5f);
            trackRect.anchorMax = new Vector2(1f, .5f);
            trackRect.offsetMin = new Vector2(12f, -4f);
            trackRect.offsetMax = new Vector2(-12f, 4f);
            track.raycastTarget = false;

            var fillArea = new GameObject("Fill area", typeof(RectTransform)).GetComponent<RectTransform>();
            fillArea.SetParent(hitArea.transform, false);
            fillArea.anchorMin = new Vector2(0f, .5f);
            fillArea.anchorMax = new Vector2(1f, .5f);
            fillArea.offsetMin = new Vector2(12f, -4f);
            fillArea.offsetMax = new Vector2(-12f, 4f);
            Image fill = WarehouseMenu.Panel(fillArea, "Fill", Accent);
            fill.raycastTarget = false;
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;

            var handleArea = new GameObject("Handle area", typeof(RectTransform)).GetComponent<RectTransform>();
            handleArea.SetParent(hitArea.transform, false);
            handleArea.anchorMin = Vector2.zero;
            handleArea.anchorMax = Vector2.one;
            handleArea.offsetMin = new Vector2(12f, 0f);
            handleArea.offsetMax = new Vector2(-12f, 0f);
            Image handle = WarehouseMenu.Panel(handleArea, "Handle", Paper);
            handle.rectTransform.sizeDelta = new Vector2(20f, 28f);
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.SetValueWithoutNotify(value);
            percent.text = Mathf.RoundToInt(value * 100f) + "%";
            slider.onValueChanged.AddListener(v =>
            {
                percent.text = Mathf.RoundToInt(v * 100f) + "%";
                onChange(v);
            });
            return slider;
        }
    }
}