using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PackTheBoxes
{
    [DisallowMultipleComponent]
    public sealed class OrderCardsHud : MonoBehaviour
    {
        [Serializable]
        private sealed class Line
        {
            public RectTransform root;
            public Image icon;
            public TMP_Text label;
            [NonSerialized] public int Id;
        }

        [Serializable]
        private sealed class Card
        {
            public RectTransform rect;
            public CanvasGroup group;
            public Image tab;
            public TMP_Text destination;
            public TMP_Text fresh;
            public TMP_Text packed;
            public List<Line> lines = new();

            [NonSerialized] public float OpenX;
            [NonSerialized] public float Progress;
            [NonSerialized] public int Recipe = -1;
            [NonSerialized] public int Route = -1;
            [NonSerialized] public int VisibleLines;
            [NonSerialized] public OrderCargo Cargo;
        }

        [SerializeField] private Card[] cards = Array.Empty<Card>();
        [SerializeField] private TMP_Text noMatch;
        [SerializeField] private string boxMatchLabel = "포장 일치";
        [Header("Card motion")]
        [SerializeField, Min(1f)] private float tabWidth = 19f;
        [SerializeField, Range(0f, 1f)] private float idleAlpha = .45f;
        [SerializeField, Range(0f, 1f)] private float expandedAlpha = 1f;
        [SerializeField, Min(0f)] private float openSeconds = .18f;
        [SerializeField, Min(0f)] private float closeSeconds = .23f;
        [SerializeField, Min(0f)] private float aimDelay;
        [SerializeField, Min(0f)] private float aimGrace;
        [Header("Item text")]
        [SerializeField] private Color lineColor = new Color32(226, 242, 235, 255);
        [SerializeField] private Color focusColor = new Color32(244, 233, 151, 255);

        private readonly List<OrderItemCount> itemLines = new();
        private ShiftDefinition plan;
        private int pendingAim;
        private int stableAim;
        private float pendingSince;
        private float aimUntil;

        private void Awake()
        {
            foreach (Card card in cards)
            {
                card.OpenX = card.rect.anchoredPosition.x;
                ApplyMotion(card);
                card.rect.gameObject.SetActive(false);
            }
            if (noMatch != null)
                noMatch.gameObject.SetActive(false);
        }

        internal void Render(ShiftController shift, in OrderFocus focus, int aimedItem, bool showAll, float now, float dt)
        {
            UpdateAim(aimedItem, now);
            ShiftDefinition current = shift != null && (shift.Phase == ShiftPhase.Ready || shift.Phase == ShiftPhase.Working)
                ? shift.Plan : null;
            bool dayChanged = plan != current;
            plan = current;
            int heldItem = focus.ItemId;
            bool matchedBox = false;
            for (int index = 0; index < cards.Length; index++)
            {
                Card card = cards[index];
                DeliveryOrder order = plan != null && index < DeliveryOrders.Limit ? shift.OrderAt(index)
                    : new DeliveryOrder { Recipe = -1, Route = -1 };
                bool valid = order.Recipe >= 0 && order.Recipe < plan.recipes.Length &&
                    order.Route >= 0 && order.Route < plan.destinations.Length;
                SetActive(card.rect.gameObject, valid);
                if (!valid)
                {
                    card.Recipe = -1;
                    card.Route = -1;
                    if (card.Progress != 0f)
                    {
                        card.Progress = 0f;
                        ApplyMotion(card);
                    }
                    continue;
                }

                if (dayChanged || card.Recipe != order.Recipe)
                    BindItems(card, order.Recipe);
                if (dayChanged || card.Route != order.Route)
                {
                    card.Route = order.Route;
                    card.destination.text = shift.DestinationName(order.Route);
                    card.tab.color = card.destination.color = shift.DestinationColor(order.Route);
                }

                bool exact = focus.Sealed && card.Cargo.Matches(focus.Cargo);
                matchedBox |= exact;
                bool open = showAll || (focus.Sealed ? exact : card.Cargo.Contains(heldItem) || card.Cargo.Contains(stableAim));
                card.fresh.enabled = shift.Now < order.NewUntil;
                if (card.fresh.enabled && card.fresh.text != shift.SettingsText.newOrderTag)
                    card.fresh.text = shift.SettingsText.newOrderTag;
                card.packed.enabled = exact;
                if (exact && card.packed.text != boxMatchLabel)
                    card.packed.text = boxMatchLabel;

                if (open || card.Progress > 0f)
                    for (int i = 0; i < card.VisibleLines; i++)
                    {
                        Line line = card.lines[i];
                        Color color = !focus.Sealed && (line.Id == heldItem || line.Id == stableAim) ? focusColor : lineColor;
                        if (line.label.color != color)
                            line.label.color = color;
                    }

                float previous = card.Progress;
                float duration = open ? openSeconds : closeSeconds;
                float target = open ? 1f : 0f;
                card.Progress = duration <= 0f ? target : Mathf.MoveTowards(previous, target, dt / duration);
                if (card.Progress != previous)
                    ApplyMotion(card);
            }

            if (noMatch != null)
                SetActive(noMatch.gameObject, plan != null && focus.Sealed && !matchedBox && !showAll);
        }

        private void UpdateAim(int candidate, float now)
        {
            if (pendingAim != candidate)
            {
                pendingAim = candidate;
                pendingSince = now;
            }

            if (candidate > 0 && now - pendingSince >= aimDelay)
            {
                stableAim = candidate;
                aimUntil = now + aimGrace;
            }
            else if (now >= aimUntil)
                stableAim = 0;
        }

        private void BindItems(Card card, int index)
        {
            card.Recipe = index;
            DeliveryRecipe recipe = plan.recipes[index];
            card.Cargo = OrderCargo.FromRecipe(recipe);
            OrderDisplay.FillLines(recipe, itemLines);
            card.VisibleLines = itemLines.Count;
            if (card.lines.Count == 0)
            {
                card.VisibleLines = 0;
                return;
            }
            while (card.lines.Count < itemLines.Count)
            {
                RectTransform template = card.lines[0].root;
                RectTransform copy = Instantiate(template, template.parent, false);
                card.lines.Add(new Line { root = copy, icon = copy.GetComponentInChildren<Image>(true),
                    label = copy.GetComponentInChildren<TMP_Text>(true) });
            }

            float height = 1f / Mathf.Max(3, itemLines.Count);
            for (int i = 0; i < card.lines.Count; i++)
            {
                Line line = card.lines[i];
                SetActive(line.root.gameObject, i < itemLines.Count);
                if (i >= itemLines.Count)
                    continue;

                line.root.anchorMin = new Vector2(0f, 1f - (i + 1) * height);
                line.root.anchorMax = new Vector2(1f, 1f - i * height);
                OrderItemCount count = itemLines[i];
                float rowHeight = ((RectTransform)line.root.parent).rect.height * height;
                float iconSize = Mathf.Clamp(rowHeight - 2f, 1f, 26f);
                line.icon.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, iconSize);
                line.icon.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, iconSize);
                line.label.fontSize = Mathf.Min(21f, rowHeight * .85f);
                line.Id = count.Item.id;
                line.label.text = $"{count.Item.displayName} ×{count.Count}";
                line.icon.sprite = count.Item.orderIcon;
                line.icon.enabled = count.Item.orderIcon != null;
            }
        }

        private void ApplyMotion(Card card)
        {
            float t = Mathf.SmoothStep(0f, 1f, card.Progress);
            Vector2 position = card.rect.anchoredPosition;
            position.x = card.OpenX - Mathf.Max(0f, card.rect.rect.width - tabWidth) * (1f - t);
            card.rect.anchoredPosition = position;
            card.group.alpha = Mathf.Lerp(idleAlpha, expandedAlpha, t);
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target.activeSelf != active)
                target.SetActive(active);
        }
    }
}
