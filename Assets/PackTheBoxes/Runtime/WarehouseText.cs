using System;
using TMPro;

namespace PackTheBoxes
{
    internal static class WarehouseText
    {
        internal static void ApplyFont(TMP_Text label)
        {
            if (label != null && label.font == null)
                label.font = TMP_Settings.defaultFontAsset;
        }

        internal static string Format(string template, string fallback, params object[] values)
        {
            try
            {
                return string.Format(string.IsNullOrEmpty(template) ? fallback : template, values);
            }
            catch (FormatException)
            {
                return string.Format(fallback, values);
            }
        }
    }
}
