using UnityEngine;
using TMPro;
using Text = TMPro.TMP_Text;
using UnityEngine.UI;

namespace PackTheBoxes
{
    [DisallowMultipleComponent]
    public sealed class WarehouseHud : MonoBehaviour
    {
        private static readonly Color Paper = new Color32(235, 244, 238, 255);
        private const string DefaultSlot = "{0}";
        private const string DefaultFilledSlot = "{0}   {1}\n×{2}";
        private const string DefaultWeight = "{0}   {1:0.0} / {2:0} kg";

        [Header("Prefab bindings")]
        [SerializeField] private ShiftHud shiftHud;
        [SerializeField] private OrderCardsHud orderCards;
        [SerializeField] private Text[] slotLabels;
        [SerializeField] private Image[] slotBackgrounds;
        [SerializeField] private GameObject detailPanel;
        [SerializeField] private Text targetText;
        [SerializeField] private Text weightText;
        [SerializeField] private GameObject feedbackPanel;
        [SerializeField] private Text feedbackText;
        [SerializeField] private Image stamina;
        [SerializeField] private GameObject chargePanel;
        [SerializeField] private Image charge;

        [Header("Action hints and item icons")]
        [SerializeField] private GameObject punchHint;
        [SerializeField] private GameObject throwHint;
        [SerializeField] private Image[] slotItemIcons;
        [SerializeField] private Text[] slotCounts;
        [SerializeField] private Image targetIcon;
        [SerializeField] private GameObject pickupHint;
        [SerializeField] private Text pickupHintText;
        [SerializeField] private GameObject packHint;
        [SerializeField] private Image packKeyIcon;
        [SerializeField] private Text packHintText;
        [SerializeField] private Sprite cartonIcon;

        [Header("Appearance and text")]
        [SerializeField] private Color activeSlotBackground = new Color32(226, 245, 100, 255);
        [SerializeField] private Color activeSlotText = new Color32(13, 22, 25, 228);
        [SerializeField] private Color overloadText = new Color32(226, 245, 100, 255);
        [SerializeField, Tooltip("0: slot key.")] private string slotEmptyFormat = DefaultSlot;
        [SerializeField, Tooltip("0: slot key, 1: item, 2: stack size.")] private string slotFilledFormat = DefaultFilledSlot;
        [SerializeField, Tooltip("0: weight label, 1: weight, 2: reference weight.")] private string weightFormat = DefaultWeight;

        private readonly WarehouseSlot[] slotValues = new WarehouseSlot[WorkerInventory.MaxCapacity];
        private readonly Color[] normalSlotBackground = new Color[WorkerInventory.MaxCapacity];
        private readonly Color[] normalSlotText = new Color[WorkerInventory.MaxCapacity];
        private Color normalWeightColor;
        private WarehouseSettings settings;
        private AimOutlineFocus outline;
        private WarehouseItem target;
        private ShelfBin shelfTarget;
        private Carton cartonTarget;
        private ShiftStation stationTarget;
        private SupplyShopStation shopTarget;
        private int shownCapacity;
        private uint cartonRevision;
        private int displayedStock = -1;
        private WorkshopFeedback shownFeedback;
        private int targetCondition = -1;
        private int selected = -1;
        private int displayedWeight = -1;
        private int displayedStamina = -1;

        internal void Initialize(WarehouseSettings settings, Camera camera)
        {
            this.settings = settings;
            if (!camera.TryGetComponent(out outline))
                outline = camera.gameObject.AddComponent<AimOutlineFocus>();
            foreach (Text text in GetComponentsInChildren<Text>(true))
                WarehouseText.ApplyFont(text);

            shiftHud.Initialize(settings);
            chargePanel.SetActive(false);
            detailPanel.SetActive(false);
            feedbackPanel.SetActive(false);
            normalWeightColor = weightText.color;
            for (int i = 0; i < slotLabels.Length; i++)
            {
                normalSlotBackground[i] = slotBackgrounds[i].color;
                normalSlotText[i] = slotLabels[i].color;
                slotLabels[i].text = WarehouseText.Format(slotEmptyFormat, DefaultSlot, i + 1);
                slotItemIcons[i].enabled = false;
                slotCounts[i].enabled = false;
            }
        }

        public void SetVisible(bool visible) => gameObject.SetActive(visible);

        public void Dispose() => Destroy(gameObject);

        private void OnDisable()
        {
            if (outline != null)
                outline.Show(null);
        }

        public void Render(WorkerActions worker, bool showAllOrders)
        {
            ShiftController shift = worker.Shift;
            shiftHud.Render(shift);
            int capacity = worker.BagSlots;
            for (int index = 0; index < slotLabels.Length; index++)
            {
                if (capacity != shownCapacity)
                    slotBackgrounds[index].gameObject.SetActive(index < capacity);
                if (index >= capacity) continue;
                if (selected != worker.Selected || capacity != shownCapacity)
                {
                    bool active = index == worker.Selected;
                    slotBackgrounds[index].color = active ? activeSlotBackground : normalSlotBackground[index];
                    slotLabels[index].color = active ? activeSlotText : normalSlotText[index];
                    slotCounts[index].color = slotLabels[index].color;
                }

                WarehouseSlot slot = worker.ReadSlot(index);
                if (slotValues[index].Equals(slot))
                    continue;

                slotValues[index] = slot;
                var item = settings.FindItem(slot.ItemId);
                bool illustrated = SetIcon(slotItemIcons[index], item);
                slotCounts[index].enabled = illustrated;
                if (illustrated)
                    slotCounts[index].text = item.carton != null ? $"{item.displayName}  ×{slot.Count}" : $"×{slot.Count}";
                slotLabels[index].text = item == null || illustrated
                    ? WarehouseText.Format(slotEmptyFormat, DefaultSlot, index + 1)
                    : WarehouseText.Format(slotFilledFormat, DefaultFilledSlot, index + 1, item.displayName, slot.Count);
            }
            selected = worker.Selected;
            bool capacityChanged = shownCapacity != capacity;
            shownCapacity = capacity;
            bool holding = selected >= 0 && selected < capacity && slotValues[selected].Count > 0;
            SetActive(punchHint, !holding);
            SetActive(throwHint, holding && !worker.Charging);

            int grams = Mathf.RoundToInt(worker.Weight * 10f);
            if (grams != displayedWeight || capacityChanged)
            {
                displayedWeight = grams;
                weightText.text = WarehouseText.Format(weightFormat, DefaultWeight,
                    settings.weightLabel, grams * 0.1f, settings.CarryReference(capacity));
                weightText.color = worker.MovementScale < 1f ? overloadText : normalWeightColor;
            }

            int percent = Mathf.RoundToInt(100f * worker.Stamina / settings.staminaCapacity);
            if (percent != displayedStamina)
            {
                displayedStamina = percent;
                stamina.fillAmount = percent * 0.01f;
            }

            if (chargePanel.activeSelf != worker.Charging)
                chargePanel.SetActive(worker.Charging);
            if (worker.Charging)
                charge.fillAmount = worker.Charge;

            worker.ReadAim(out WarehouseItem next, out Carton carton, out ShelfBin bin);
            worker.ReadPackingHighlight(out WarehouseItem culprit, out WarehouseItem blocker);
            outline.Show(culprit != null ? culprit : blocker != null ? blocker : next, blocker);
            if (orderCards != null)
            {
                int aimedItem = next != null && next.Carton == null ? next.Definition.id : 0;
                orderCards.Render(shift, worker.ReadOrderFocus(), aimedItem, showAllOrders, Time.unscaledTime, Time.unscaledDeltaTime);
            }
            ShiftStation station = next == null && bin == null ? worker.ReadStation() : null;
            SupplyShopStation shop = next == null && bin == null && station == null ? worker.ReadShop() : null;
            int condition = next == null ? -1 : Mathf.RoundToInt(next.Condition);
            int stock = bin != null && bin.Shelf != null ? bin.Shelf.StockAt(bin.Index) : -1;
            if (stock <= 0)
                bin = null;
            uint revision = carton != null ? carton.Status.Revision : 0;
            if (target != next || targetCondition != condition || shelfTarget != bin || displayedStock != stock ||
                cartonTarget != carton || cartonRevision != revision || stationTarget != station || shopTarget != shop)
            {
                target = next;
                targetCondition = condition;
                shelfTarget = bin;
                displayedStock = stock;
                cartonTarget = carton;
                stationTarget = station;
                shopTarget = shop;
                cartonRevision = revision;
                RenderTarget(next, carton, bin, station, shop, condition, stock);
            }

            WorkshopFeedback feedback = worker.Feedback;
            if (shownFeedback != feedback)
            {
                shownFeedback = feedback;
                feedbackText.text = feedback == WorkshopFeedback.SaveFailed
                    ? worker.Shift?.SaveProblemText ?? string.Empty : settings.Feedback(feedback);
                feedbackPanel.SetActive(feedback != WorkshopFeedback.None);
            }
        }

        private void RenderTarget(WarehouseItem item, Carton carton, ShelfBin bin, ShiftStation station,
            SupplyShopStation shop, int condition, int stock)
        {
            SetActive(detailPanel, item != null || bin != null || station != null || shop != null);
            SetIcon(targetIcon, item != null ? item.Definition : bin?.Definition);
            string pickup = null;
            if (station != null)
            {
                targetText.text = station.Shift.NameOf(station.Kind);
                pickup = settings.stationPrompt;
            }
            else if (shop != null)
            {
                targetText.text = string.IsNullOrEmpty(shop.Title) ? settings.shopTitle : shop.Title;
                pickup = settings.shopOpenPrompt;
            }
            else if (bin != null)
            {
                targetText.text = $"{bin.DisplayName}  ·  {stock}{settings.stockSuffix}";
                pickup = settings.shelfTakePrompt;
            }
            else if (item != null)
            {
                targetText.text = $"{item.Definition.displayName}  ·  {item.CarryWeight:0.0} kg\n{settings.conditionLabel} {condition}%";
                if (item.Carton == null || item.Carton.Phase != CartonPhase.Sealing)
                    pickup = settings.pickupPrompt;
            }

            SetActive(pickupHint, !string.IsNullOrEmpty(pickup));
            if (!string.IsNullOrEmpty(pickup))
                pickupHintText.text = ActionText(pickup, 'E');

            SetActive(packHint, carton != null);
            if (carton != null)
            {
                packKeyIcon.enabled = carton.Phase != CartonPhase.Sealing;
                packHintText.text = carton.Phase switch
                {
                    CartonPhase.Sealed => $"{ActionText(settings.openPrompt, 'F')}  ·  {carton.Status.Count}{settings.stockSuffix}",
                    CartonPhase.Sealing => settings.packInProgress,
                    _ => ActionText(settings.packPrompt, 'F')
                };
            }
        }

        private bool SetIcon(Image image, ItemDefinition item)
        {
            Sprite sprite = item == null ? null : item.orderIcon;
            if (sprite == null && item != null && item.carton != null)
                sprite = cartonIcon;
            image.sprite = sprite;
            image.enabled = sprite != null;
            return image.enabled;
        }

        private static string ActionText(string text, char key) =>
            text.Length > 1 && text[0] == key && char.IsWhiteSpace(text[1]) ? text.Substring(2).TrimStart() : text;

        private static void SetActive(GameObject node, bool value)
        {
            if (node.activeSelf != value)
                node.SetActive(value);
        }

        internal static Image MakePanel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
        {
            Image panel = WarehouseMenu.Panel(parent, name, color);
            panel.raycastTarget = false;
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = anchor;
            panel.rectTransform.anchoredPosition = pos;
            panel.rectTransform.sizeDelta = size;
            return panel;
        }

        internal static Text MakeText(Transform parent, TMP_FontAsset font, string value, int size, TextAlignmentOptions align)
        {
            Text label = WarehouseMenu.Label(parent, font, value, size, 0f, 0f, Paper);
            label.alignment = align;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            return label;
        }
    }
}
