using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace PackTheBoxes
{
    [DisallowMultipleComponent]
    public sealed class QuotaSpriteDisplay : MonoBehaviour
    {
        private const string DefaultHeading = "DAY {0}   할당량";
        private const string DefaultMoney = "${0} / ${1}";

        [SerializeField] private RectTransform heading;
        [SerializeField] private RectTransform amounts;
        [SerializeField] private Sprite dayLabel;
        [SerializeField] private Sprite quotaLabel;
        [SerializeField] private Sprite[] digits = new Sprite[10];
        [SerializeField] private Sprite dollar;
        [SerializeField] private Sprite slash;
        [SerializeField] private Sprite comma;
        [SerializeField] private Sprite check;
        [SerializeField] private Sprite exclamation;

        [SerializeField, Tooltip("0 = day. Supports DAY, 할당량, numbers, and the supplied symbols.")]
        private string headingFormat = DefaultHeading;
        [SerializeField, Tooltip("0 = earned, 1 = target.")]
        private string amountFormat = DefaultMoney;
        [SerializeField] private Color headingColor = new Color32(201, 226, 240, 255);
        [SerializeField] private Color amountColor = Color.white;
        [SerializeField, Min(0)] private int idleTarget = 240;

        private readonly List<Image> headingSlots = new();
        private readonly List<Image> amountSlots = new();
        private int lastDay = -1;
        private int lastEarned = -1;
        private int lastTarget = -1;
        private bool lastFlash;
        private Color lastHighlight;

        internal void ShowIdle() => Render(1, 0, idleTarget, false, Color.white);

        internal void Render(int day, int earned, int target, bool flash, Color highlight)
        {
            if (day == lastDay && earned == lastEarned && target == lastTarget && flash == lastFlash && highlight == lastHighlight)
                return;

            lastDay = day;
            lastEarned = earned;
            lastTarget = target;
            lastFlash = flash;
            lastHighlight = highlight;

            bool complete = earned >= target && target > 0;
            string header = WarehouseText.Format(headingFormat, DefaultHeading, day)
                .Replace("DAY", "\uE000", System.StringComparison.OrdinalIgnoreCase)
                .Replace("할당량", "\uE001");
            if (complete)
                header += "  ✓!";

            string values = WarehouseText.Format(amountFormat, DefaultMoney,
                earned.ToString("N0", CultureInfo.InvariantCulture), target.ToString("N0", CultureInfo.InvariantCulture));
            DrawRow(heading, headingSlots, header, headingColor, highlight);
            DrawRow(amounts, amountSlots, values, flash ? highlight : amountColor, highlight);
        }

        private void DrawRow(RectTransform row, List<Image> slots, string text, Color tint, Color highlight)
        {
            if (row == null)
                return;

            if (slots.Count == 0)
                row.GetComponentsInChildren(true, slots);

            float height = row.rect.height;
            float width = 0f;
            foreach (char glyph in text)
                width += GlyphWidth(glyph, height);

            float scale = width > row.rect.width ? row.rect.width / width : 1f;
            height *= scale;
            float x = -width * scale * .5f;
            int index = 0;
            foreach (char glyph in text)
            {
                Sprite sprite = FindGlyph(glyph);
                float advance = GlyphWidth(glyph, height);
                if (sprite != null)
                {
                    if (index == slots.Count)
                        slots.Add(CreateSlot(row, index));

                    Image image = slots[index++];
                    var rect = image.rectTransform;
                    rect.anchoredPosition = new Vector2(x + advance * .5f, 0f);
                    rect.sizeDelta = new Vector2(advance, height);
                    image.sprite = sprite;
                    image.color = glyph == '✓' || glyph == '!' ? highlight : tint;
                    image.enabled = true;
                }
                x += advance;
            }

            for (; index < slots.Count; index++)
                slots[index].enabled = false;
        }

        private static Image CreateSlot(RectTransform row, int index)
        {
            var slot = new GameObject($"Glyph {index + 1:00}", typeof(RectTransform), typeof(Image));
            slot.transform.SetParent(row, false);
            Image image = slot.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private float GlyphWidth(char glyph, float height)
        {
            if (glyph == ' ')
                return height * .24f;

            Sprite sprite = FindGlyph(glyph);
            return sprite == null ? 0f : height * sprite.rect.width / sprite.rect.height;
        }

        private Sprite FindGlyph(char glyph)
        {
            if (glyph >= '0' && glyph <= '9')
            {
                int index = glyph - '0';
                return index < digits.Length ? digits[index] : null;
            }

            return glyph switch
            {
                '\uE000' => dayLabel,
                '\uE001' => quotaLabel,
                '$' => dollar,
                '/' => slash,
                ',' => comma,
                '✓' => check,
                '!' => exclamation,
                _ => null
            };
        }
    }
}
