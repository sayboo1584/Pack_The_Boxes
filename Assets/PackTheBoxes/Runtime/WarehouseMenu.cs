using System;
using UnityEngine;
using TMPro;
using Text = TMPro.TMP_Text;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PackTheBoxes
{
    internal sealed class WarehouseMenu
    {
        private static readonly Color Ink = new Color32(13, 22, 25, 238);
        private static readonly Color Paper = new Color32(235, 244, 238, 255);
        private static readonly Color Accent = new Color32(226, 245, 100, 255);

        private GameObject canvas;
        private CanvasGroup mainPage;
        private CanvasGroup joinPage;
        private CanvasGroup roomPage;
        private CanvasGroup workPage;
        private CanvasGroup restartPage;
        private GameObject secondaryPanel;
        private Image backdrop;
        private Button restartWork;
        private Text restartNotice;
        private Text mainStatus;
        private Button copyWorkCode;
        private Text workNotice;
        private CanvasGroup activePage;
        private TMP_InputField joinCode;
        private Text status;
        private Text count;
        private Text hostCode;
        private Button copyCode;
        private Button startWork;
        private Button continueSolo;
        private Button continueHost;
        private Text roomHint;
        private WarehouseSettings copy;
        private AudioSettingsPanel audioPanel;
        private string roomCode;
        private int lastCount = -1;

        public static WarehouseMenu Create(Transform owner, WarehouseSettings copy, WarehouseAudio audio, Action<bool> startSolo,
            Action<bool> host, Action<string> join, Action leave, Action startWork, Action resumeWork, Action leaveWork, Action restart)
        {
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var input = new GameObject("Warehouse Menu Events", typeof(EventSystem), typeof(StandaloneInputModule));
                input.transform.SetParent(owner, false);
            }

            var menu = new WarehouseMenu { canvas = CreateCanvas(owner, "Warehouse Menu", 20), copy = copy };
            Image shade = Panel(menu.canvas.transform, "Backdrop", new Color32(10, 19, 22, 165));
            menu.backdrop = shade;
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.offsetMin = Vector2.zero;
            shade.rectTransform.offsetMax = Vector2.zero;

            Image card = Panel(shade.transform, "Menu panel", Ink);
            menu.secondaryPanel = card.gameObject;
            card.rectTransform.anchorMin = card.rectTransform.anchorMax = new Vector2(0.12f, 0.5f);
            card.rectTransform.pivot = new Vector2(0f, 0.5f);
            card.rectTransform.anchoredPosition = Vector2.zero;
            card.rectTransform.sizeDelta = new Vector2(525f, 520f);

            TMP_FontAsset font = CreateFont();

            MainMenuView main = UnityEngine.Object.Instantiate(copy.mainMenuPrefab, shade.transform, false);
            main.Bind(copy, startSolo, host, menu.ShowJoin);
            menu.mainPage = main.GetComponent<CanvasGroup>();
            menu.continueSolo = main.SoloContinue;
            menu.continueHost = main.HostContinue;
            menu.mainStatus = main.Status;

            menu.joinPage = Page(card.transform, "Join");
            Label(menu.joinPage.transform, font, copy.joinLabel, 34, 40, 33, Paper);
            menu.joinCode = MakeInput(menu.joinPage.transform, font, copy.joinCodePlaceholder);
            MakeButton(menu.joinPage.transform, font, copy.connectLabel, 193, () => join(menu.joinCode.text));
            MakeButton(menu.joinPage.transform, font, copy.backLabel, 261, menu.ShowMain);

            menu.roomPage = Page(card.transform, "Room");
            Label(menu.roomPage.transform, font, copy.lobbyTitle, 34, 40, 33, Paper);
            menu.count = Label(menu.roomPage.transform, font, string.Empty, 23, 40, 116, Paper);
            menu.hostCode = Label(menu.roomPage.transform, font, string.Empty, 23, 40, 170, Paper);
            menu.copyCode = MakeButton(menu.roomPage.transform, font, copy.copyCodeLabel, 218, menu.CopyCode);
            menu.startWork = MakeButton(menu.roomPage.transform, font, copy.startWorkLabel, 280, startWork);
            MakeButton(menu.roomPage.transform, font, copy.leaveRoomLabel, 342, leave);
            menu.roomHint = Label(menu.roomPage.transform, font, string.Empty, 19, 40, 402, Paper);
            menu.workPage = Page(card.transform, "Work Menu");
            Label(menu.workPage.transform, font, copy.workMenuTitle, 38, 40, 33, Paper);
            MakeButton(menu.workPage.transform, font, copy.resumeWorkLabel, 102, resumeWork);
            menu.restartWork = MakeButton(menu.workPage.transform, font, copy.restartWorkLabel, 164,
                () => menu.ShowPage(menu.restartPage));
            MakeButton(menu.workPage.transform, font, copy.leaveWorkLabel, 226, leaveWork);
            menu.copyWorkCode = MakeButton(menu.workPage.transform, font, copy.copyCodeLabel, 288, menu.CopyCode);
            menu.workNotice = Label(menu.workPage.transform, font, string.Empty, 18, 40, 358, Paper);

            menu.restartPage = Page(card.transform, "Restart confirmation");
            Label(menu.restartPage.transform, font, copy.restartWorkLabel, 34, 40, 33, Paper);
            menu.restartNotice = Label(menu.restartPage.transform, font, string.Empty, 22, 40, 110, Paper);
            MakeButton(menu.restartPage.transform, font, copy.restartWorkLabel, 204, restart);
            MakeButton(menu.restartPage.transform, font, copy.backLabel, 266, () => menu.CancelRestartConfirmation());
            menu.status = Label(card.transform, font, string.Empty, 19, 40, 460, Paper);
            menu.audioPanel = new AudioSettingsPanel(menu.canvas.transform, audio);
            menu.ShowMain();
            menu.UpdateSaves(null, null);

            return menu;
        }

        public void SetVisible(bool visible)
        {
            if (!visible)
                audioPanel.Close();
            canvas.SetActive(visible);
        }

        public bool CloseAudioSettingsIfOpen() => audioPanel.CloseIfOpen();

        public void SetStatus(string message)
        {
            Text messageLabel = activePage == mainPage ? mainStatus : status;
            messageLabel.text = message;
        }

        public void SetBusy(bool busy, string message = null)
        {
            activePage.interactable = !busy;
            if (message != null)
                SetStatus(message);
        }

        public void ShowMain() => ShowPage(mainPage);

        public void ShowWorkMenu(bool canCopyRoom, bool canRestart, bool working)
        {
            ShowPage(workPage);
            restartWork.gameObject.SetActive(canRestart);
            restartNotice.text = canCopyRoom ? copy.restartTeamConfirmation : copy.restartConfirmation;
            copyWorkCode.gameObject.SetActive(canCopyRoom && !string.IsNullOrEmpty(roomCode));
            workNotice.text = working ? copy.rewindNotice : string.Empty;
        }

        public bool CancelRestartConfirmation()
        {
            if (activePage != restartPage)
                return false;

            ShowPage(workPage);
            return true;
        }

        public void UpdateSaves(CampaignCheckpoint solo, CampaignCheckpoint hosted)
        {
            UpdateContinueButton(continueSolo, solo, copy.continueSoloFormat, copy.soloContinueLabel);
            UpdateContinueButton(continueHost, hosted, copy.continueHostFormat, copy.hostContinueLabel);
        }

        private void UpdateContinueButton(Button button, CampaignCheckpoint checkpoint, string format, string disabledLabel)
        {
            bool available = checkpoint != null && checkpoint.outcome == CampaignOutcome.Open;
            button.interactable = available;
            button.GetComponentInChildren<Text>().text = available
                ? string.Format(format, checkpoint.day) : disabledLabel;
        }

        public void ShowRoom(string code, bool isHost)
        {
            ShowPage(roomPage);
            roomCode = code;
            bool showCode = !string.IsNullOrEmpty(code);
            hostCode.gameObject.SetActive(showCode);
            copyCode.gameObject.SetActive(showCode);
            startWork.gameObject.SetActive(isHost);
            hostCode.text = $"{copy.joinCodeLabel}  {code}";
            lastCount = -1;
            roomHint.text = isHost ? "플레이어가 참가하면 작업 시작을 눌러주세요." : "호스트가 작업을 시작할 때까지 기다려 주세요.";
        }

        public void MarkWorkStarted()
        {
            startWork.gameObject.SetActive(false);
            roomHint.text = copy.rewindNotice;
        }

        internal static TMP_FontAsset CreateFont() => TMP_Settings.defaultFontAsset;

        public void UpdatePlayerCount(int players, int capacity)
        {
            if (players == lastCount)
                return;

            lastCount = players;
            count.text = $"{copy.roomReady}  {players}/{capacity}";
        }

        private void CopyCode()
        {
            GUIUtility.systemCopyBuffer = roomCode;
            SetStatus(copy.codeCopied);
        }

        private void ShowJoin()
        {
            ShowPage(joinPage);
            joinCode.SetTextWithoutNotify(string.Empty);
            joinCode.Select();
            joinCode.ActivateInputField();
        }

        private void ShowPage(CanvasGroup page)
        {
            if (activePage != null)
                activePage.gameObject.SetActive(false);
            audioPanel?.SetEntryVisible(page == mainPage || page == workPage);
            bool main = page == mainPage;
            backdrop.enabled = !main;
            secondaryPanel.SetActive(!main);
            page.gameObject.SetActive(true);
            activePage = page;
            SetStatus(string.Empty);
        }

        private static CanvasGroup Page(Transform parent, string name)
        {
            var page = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            page.transform.SetParent(parent, false);
            var rect = page.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            page.SetActive(false);
            return page.GetComponent<CanvasGroup>();
        }

        private static TMP_InputField MakeInput(Transform parent, TMP_FontAsset font, string placeholderText)
        {
            Image background = Panel(parent, "Join code", Paper);
            Place(background.rectTransform, 40f, 125f, 445f, 56f);
            var field = background.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = background;
            field.textComponent = (TextMeshProUGUI)Label(background.transform, font, string.Empty, 23, 16f, -2f, Ink);
            field.textViewport = background.rectTransform;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.textComponent.textWrappingMode = TextWrappingModes.NoWrap;
            field.placeholder = Label(background.transform, font, placeholderText, 20, 16f, -2f, Ink);
            field.characterLimit = 16;
            return field;
        }

        internal static GameObject CreateCanvas(Transform parent, string name, int order)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            obj.transform.SetParent(parent, false);
            var canvas = obj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = obj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return obj;
        }

        internal static Image Panel(Transform parent, string name, Color color)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            var image = panel.GetComponent<Image>();
            image.color = color;
            return image;
        }

        internal static Text Label(Transform parent, TMP_FontAsset font, string value, int size, float x, float y, Color color)
        {
            var obj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            Place(obj.GetComponent<RectTransform>(), x, y, 450f, 60f);
            var text = obj.GetComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.raycastTarget = false;
            return text;
        }

        internal static Button MakeButton(Transform parent, TMP_FontAsset font, string value, float y, Action action)
        {
            Image background = Panel(parent, value, Accent);
            Place(background.rectTransform, 40f, y, 445f, 56f);
            var button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(() => action());
            background.gameObject.AddComponent<MenuButtonFeedback>();
            Label(background.transform, font, value, 24, 18f, -2f, Ink);
            return button;
        }

        internal static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
