using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PackTheBoxes
{
    [DisallowMultipleComponent]
    public sealed class OrderBoard : MonoBehaviour
    {
        [Serializable]
        private sealed class ItemRow
        {
            public RectTransform root;
            public Image icon;
            public TMP_Text label;
        }

        [Serializable]
        private sealed class Card
        {
            public TMP_Text route;
            public TMP_Text newTag;
            public Image accent;
            public List<ItemRow> lines = new();

            [NonSerialized] public int recipeIndex = -2;
            [NonSerialized] public int routeIndex = -1;
        }

        private const string DefaultHeading = "DAY {0}  /  {1}";
        private const string DefaultCooldown = "{0}초 후 주문 갱신 가능";

        [SerializeField] private TMP_Text heading;
        [SerializeField] private TMP_Text footer;
        [SerializeField] private Card[] cards = Array.Empty<Card>();
        [SerializeField] private Color[] routeColors = OrderDisplay.DefaultRouteColors();
        [SerializeField] private string headingFormat = DefaultHeading;
        [SerializeField] private string rerollHint = "보라색 레버  E  ·  미출고 주문 갱신";
        [SerializeField] private string cooldownFormat = DefaultCooldown;
        [SerializeField] private string idleTitle = "배송 주문";
        [SerializeField] private string idleOrder = "주문 대기";

        private readonly List<OrderItemCount> lines = new();

        internal Color RouteColor(int route) => route >= 0 && route < routeColors.Length
            ? routeColors[route] : OrderDisplay.RouteColor(route);
        private ShiftDefinition plan;
        private int lastCooldown = -1;

        private void Awake()
        {
            EnlargeBoardText(heading);
            if (footer != null)
            {
                footer.enableAutoSizing = false;
                footer.fontSize *= .9f;
            }
            foreach (Card card in cards)
            {
                EnlargeBoardText(card.route);
                foreach (ItemRow row in card.lines)
                {
                    EnlargeBoardText(row.label);
                    if (row.icon != null)
                    {
                        RectTransform icon = row.icon.rectTransform;
                        icon.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 42f);
                        icon.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 42f);
                    }
                }
            }

            ShowIdle();
        }

        private static void EnlargeBoardText(TMP_Text text)
        {
            if (text == null)
                return;

            float size = text.fontSize;
            text.enableAutoSizing = false;
            text.fontSize = size * 1.12f;
        }

        internal void ShowIdle()
        {
            plan = null;
            lastCooldown = -1;
            if (heading == null || footer == null)
                return;
            heading.text = WarehouseText.Format(headingFormat, DefaultHeading, 1, idleTitle);
            footer.text = rerollHint;
            foreach (Card card in cards)
                if (card.route != null && card.accent != null && card.newTag != null)
                    ShowWaiting(card, idleOrder);
        }

        internal void Render(ShiftController shift, int cooldown)
        {
            bool newPlan = plan != shift.Plan;
            if (newPlan)
            {
                plan = shift.Plan;
                heading.text = WarehouseText.Format(headingFormat, DefaultHeading, plan.day, shift.SettingsText.ordersTitle);
            }
            if (cooldown != lastCooldown)
            {
                lastCooldown = cooldown;
                footer.text = cooldown > 0
                    ? WarehouseText.Format(cooldownFormat, DefaultCooldown, cooldown) : rerollHint;
            }

            double now = shift.Now;
            int count = Mathf.Min(cards.Length, DeliveryOrders.Limit);
            for (int i = 0; i < count; i++)
            {
                DeliveryOrder order = shift.OrderAt(i);
                Card card = cards[i];
                if (order.Recipe < 0 || order.Recipe >= plan.recipes.Length ||
                    order.Route < 0 || order.Route >= plan.destinations.Length)
                {
                    if (card.recipeIndex != -1 || newPlan)
                        ShowWaiting(card, shift.SettingsText.orderWaiting);
                    continue;
                }

                if (card.routeIndex != order.Route || newPlan)
                {
                    card.routeIndex = order.Route;
                    card.route.text = shift.DestinationName(order.Route);
                    Color tint = RouteColor(order.Route);
                    card.route.color = card.accent.color = tint;
                }
                if (card.recipeIndex != order.Recipe || newPlan)
                {
                    card.recipeIndex = order.Recipe;
                    ShowRecipe(card, plan.recipes[order.Recipe]);
                }

                bool fresh = now < order.NewUntil;
                if (card.newTag.enabled != fresh)
                    card.newTag.enabled = fresh;
                if (fresh && card.newTag.text != shift.SettingsText.newOrderTag)
                    card.newTag.text = shift.SettingsText.newOrderTag;
            }
        }

        private static void ShowWaiting(Card card, string message)
        {
            card.recipeIndex = -1;
            card.routeIndex = -1;
            card.route.text = string.Empty;
            card.accent.color = new Color32(54, 75, 80, 255);
            card.newTag.enabled = false;
            for (int i = 0; i < card.lines.Count; i++)
                if (card.lines[i].root != null)
                    card.lines[i].root.gameObject.SetActive(i == 0);
            if (card.lines.Count != 0)
            {
                ItemRow row = card.lines[0];
                if (row.label != null)
                    row.label.text = message;
                if (row.icon != null)
                    row.icon.enabled = false;
            }
        }

        private void ShowRecipe(Card card, DeliveryRecipe recipe)
        {
            OrderDisplay.FillLines(recipe, lines);
            int occupied = lines.Count;
            if (card.lines.Count == 0)
                return;

            while (card.lines.Count < occupied)
            {
                RectTransform source = card.lines[0].root;
                RectTransform row = Instantiate(source, source.parent, false);
                card.lines.Add(new ItemRow { root = row, icon = row.GetComponentInChildren<Image>(true),
                    label = row.GetComponentInChildren<TMP_Text>(true) });
            }

            float lineSpace = 1f / Mathf.Max(3, occupied);
            for (int i = 0; i < card.lines.Count; i++)
            {
                ItemRow row = card.lines[i];
                row.root.gameObject.SetActive(i < occupied);
                if (i >= occupied)
                    continue;

                row.root.anchorMin = new Vector2(0f, 1f - (i + 1) * lineSpace);
                row.root.anchorMax = new Vector2(1f, 1f - i * lineSpace);
                ItemDefinition item = lines[i].Item;
                float rowHeight = ((RectTransform)row.root.parent).rect.height * lineSpace;
                float iconSize = Mathf.Clamp(rowHeight - 2f, 1f, 42f);
                row.icon.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, iconSize);
                row.icon.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, iconSize);
                row.label.fontSize = Mathf.Min(35f, rowHeight * .85f);
                row.label.text = $"{item.displayName} ×{lines[i].Count}";
                row.icon.sprite = item.orderIcon;
                row.icon.enabled = item.orderIcon != null;
            }
        }
    }
}
