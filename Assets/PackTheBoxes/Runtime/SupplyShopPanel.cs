using UnityEngine;
using TMPro;
using Text = TMPro.TMP_Text;
using UnityEngine.UI;

namespace PackTheBoxes
{
    internal sealed class SupplyShopPanel
    {
        private static readonly Color Paper = new Color32(235, 244, 238, 255);
        private readonly GameObject canvas;
        private readonly WarehouseSettings settings;
        private readonly SupplyRow[] rows;
        private readonly Text wallet;
        private readonly Text note;
        private CartonShelf shelf;
        private WorkerActions worker;

        internal bool IsOpen => canvas.activeSelf;

        internal SupplyShopPanel(Transform owner, WarehouseSettings settings, System.Action close)
        {
            this.settings = settings;
            canvas = WarehouseMenu.CreateCanvas(owner, "Supply Shop", 25);
            var shade = WarehouseMenu.Panel(canvas.transform, "Backdrop", new Color32(10, 19, 22, 160)).rectTransform;
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            shade.offsetMin = shade.offsetMax = Vector2.zero;

            int products = settings.cartonPrefabs.Length;
            float height = 240f + (products + 2) * 60f;
            var card = WarehouseHud.MakePanel(shade, settings.shopTitle, new Vector2(.5f, .5f), Vector2.zero,
                new Vector2(700f, height), new Color32(13, 22, 25, 248));
            TMP_FontAsset font = WarehouseMenu.CreateFont();
            WarehouseMenu.Label(card.transform, font, settings.shopTitle, 36, 32, 16, Paper);
            wallet = WarehouseMenu.Label(card.transform, font, string.Empty, 23, 417, 16, Paper);
            WarehouseMenu.Place(wallet.rectTransform, 417, 16, 250, 56);
            wallet.alignment = TextAlignmentOptions.MidlineRight;
            WarehouseMenu.Label(card.transform, font, settings.shopStockHint, 19, 32, 73, Paper);

            rows = new SupplyRow[products + 2];
            for (int i = 0; i < rows.Length; i++)
            {
                int product = i < products ? i : i == products ? ShiftCampaign.SixSlots : ShiftCampaign.EightSlots;
                float y = 127f + i * 60f;
                var name = WarehouseMenu.Label(card.transform, font, string.Empty, 23, 32, y - 4, Paper);
                Button button = WarehouseMenu.MakeButton(card.transform, font, settings.shopBuyFormat, y,
                    () => worker?.RequestSupply(product));
                ResizeButton(button, 455, y, 210, 46);
                rows[i] = new SupplyRow { name = name, buy = button, caption = button.GetComponentInChildren<Text>() };
            }

            note = WarehouseMenu.Label(card.transform, font, string.Empty, 19, 32, height - 102, Paper);
            WarehouseMenu.Place(note.rectTransform, 32, height - 102, 636, 42);
            Button exit = WarehouseMenu.MakeButton(card.transform, font, settings.shopCloseLabel, height - 56, close);
            ResizeButton(exit, 455, height - 56, 210, 40);
            canvas.SetActive(false);
        }

        internal void Show(WorkerActions worker, CartonShelf shelf)
        {
            this.worker = worker;
            this.shelf = shelf;
            canvas.SetActive(true);
            Refresh();
        }

        internal void Hide()
        {
            canvas.SetActive(false);
            worker = null;
            shelf = null;
        }

        internal bool Refresh()
        {
            if (worker == null || shelf == null || worker.Shift == null || worker.Shift.Phase != ShiftPhase.Ready)
                return false;

            ShiftSnapshot state = worker.Shift.Current;
            Write(wallet, $"{settings.walletLabel}  ${state.Wallet}");
            for (int i = 0; i < rows.Length - 2; i++)
            {
                int remaining = shelf.StockAt(i);
                int price = settings.RefillPrice(i);
                var definition = settings.cartonPrefabs[i].GetComponent<WarehouseItem>().Definition;
                SetRow(rows[i], string.Format(settings.shopCartonFormat, definition.displayName, remaining),
                    remaining != 0 ? settings.shopInStock : string.Format(settings.shopBuyFormat, price),
                    remaining == 0 && state.Wallet >= price);
            }

            RenderBag(rows[rows.Length - 2], 6, WorkerInventory.BaseCapacity, settings.sixSlotPrice, state.Wallet);
            RenderBag(rows[rows.Length - 1], 8, 6, settings.eightSlotPrice, state.Wallet);
            string message = state.SaveProblem ? worker.Shift.SaveProblemText : settings.Feedback(worker.Feedback);
            Write(note, message);
            return true;
        }

        private void RenderBag(SupplyRow row, int size, int previous, int price, int balance)
        {
            int capacity = worker.BagSlots;
            string caption = capacity >= size ? settings.shopCurrentBag : capacity < previous ? settings.shopLockedBag :
                string.Format(settings.shopBuyFormat, Mathf.Max(0, price));
            SetRow(row, $"{string.Format(settings.shopBagFormat, size)} · {settings.CarryReference(size):0.#} kg", caption,
                capacity == previous && balance >= Mathf.Max(0, price));
        }

        private static void SetRow(SupplyRow row, string title, string caption, bool available)
        {
            Write(row.name, title);
            Write(row.caption, caption);
            row.buy.interactable = available;
        }

        private static void ResizeButton(Button button, float x, float y, float width, float height)
        {
            WarehouseMenu.Place(button.GetComponent<RectTransform>(), x, y, width, height);
            Text text = button.GetComponentInChildren<Text>();
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            text.alignment = TextAlignmentOptions.Midline;
            text.fontSize = 21;
        }

        private static void Write(Text target, string value)
        {
            if (target.text != value)
                target.text = value;
        }

        private struct SupplyRow
        {
            internal Text name;
            internal Text caption;
            internal Button buy;
        }
    }
}
