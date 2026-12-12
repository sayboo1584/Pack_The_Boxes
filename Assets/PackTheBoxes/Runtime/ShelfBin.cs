using UnityEngine;
using TMPro;

namespace PackTheBoxes
{
    [DisallowMultipleComponent]
    public sealed class ShelfBin : MonoBehaviour
    {
        private const string DefaultFormat = "{0}  {1}{2}";
        [SerializeField, Min(0)] private int index;
        [SerializeField] private GameObject sample;
        [SerializeField] private Collider interactionTarget;
        [SerializeField] private TMP_Text sign;
        [SerializeField] private string customName;
        [SerializeField, Tooltip("0: carton name, 1: stock count, 2: unit suffix.")]
        private string stockFormat = DefaultFormat;

        internal CartonShelf Shelf { get; private set; }
        internal ItemDefinition Definition { get; private set; }
        internal int Index => index;
        internal string DisplayName => string.IsNullOrEmpty(customName) ? Definition?.displayName : customName;
        internal bool HasView => sample != null && interactionTarget != null && sign != null;
        private string idleLabel;
        private bool idleSample;

        private void Awake()
        {
            idleLabel = sign?.text;
            idleSample = sample != null && sample.activeSelf;
            if (interactionTarget != null)
                interactionTarget.enabled = false;
        }

        internal void Bind(CartonShelf shelf, ItemDefinition definition)
        {
            Shelf = shelf;
            Definition = definition;
        }

        internal void Unbind(CartonShelf shelf)
        {
            if (Shelf != shelf)
                return;

            Shelf = null;
            Definition = null;
            interactionTarget.enabled = false;
            sample.SetActive(idleSample);
            sign.text = idleLabel;
        }

        internal void UpdateStock(int count, string suffix)
        {
            sample.SetActive(count > 0);
            interactionTarget.enabled = Shelf != null && count > 0;
            sign.text = WarehouseText.Format(stockFormat, DefaultFormat, DisplayName, count, suffix);
        }
    }
}
