using UnityEngine;
using TMPro;

namespace PackTheBoxes
{
    [DisallowMultipleComponent]
    public sealed class SupplyShopStation : MonoBehaviour
    {
        [SerializeField] private TMP_Text sign;

        internal string Title => sign != null ? sign.text : string.Empty;
        private void Awake() => WarehouseText.ApplyFont(sign);
    }
}
