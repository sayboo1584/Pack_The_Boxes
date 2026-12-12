using UnityEngine;
using Text = TMPro.TMP_Text;

namespace PackTheBoxes
{
    [DisallowMultipleComponent]
    public sealed class ShiftHud : MonoBehaviour
    {
        private const string DefaultDay = "Day {0}";
        private const string DefaultWallet = "{0}   ${1}\n{2}   ${3} / ${4}";
        private const string DefaultOutcome = "{0}\n${1} / ${2}";

        [SerializeField] private Text day;
        [SerializeField] private Text clock;
        [SerializeField] private Text instruction;
        [SerializeField] private Text wallet;
        [SerializeField] private GameObject receiptPanel;
        [SerializeField] private Text receipt;
        [SerializeField] private GameObject outcomePanel;
        [SerializeField] private Text outcome;

        [Header("Text formats")]
        [SerializeField, Tooltip("0: shift day.")]
        private string dayFormat = DefaultDay;
        [SerializeField, Tooltip("0: wallet label, 1: balance, 2: quota label, 3: earned, 4: target.")]
        private string walletFormat = DefaultWallet;
        [SerializeField, Tooltip("0: result, 1: earned, 2: target.")]
        private string outcomeFormat = DefaultOutcome;
        [SerializeField] private Color successColor = new Color32(226, 245, 100, 255);

        [Header("Clock warning")]
        [SerializeField] private Color clockWarningColor = new Color32(255, 66, 66, 255);
        [SerializeField, Min(.1f)] private float clockPulsePeriod = 1.2f;
        [SerializeField, Min(.01f)] private float clockWarningShakeDuration = .4f;
        [SerializeField, Min(0f)] private float clockShakePixels = 3f;

        private const float WarningSeconds = 60f;
        private const float CriticalSeconds = 10f;

        private Color normalClock;
        private Vector2 clockRestPosition;
        private bool clockWarningActive;

        private WarehouseSettings settings;
        private Color normalWallet;
        private Color normalReceipt;
        private Color normalOutcome;
        private float refresh;

        internal void Initialize(WarehouseSettings settings)
        {
            this.settings = settings;
            normalClock = clock.color;
            clockRestPosition = clock.rectTransform.anchoredPosition;
            normalWallet = wallet.color;
            normalReceipt = receipt.color;
            normalOutcome = outcome.color;
            receiptPanel.SetActive(false);
            outcomePanel.SetActive(false);
        }

        internal void Render(ShiftController shift)
        {
            UpdateClockWarning(shift);
            if (shift == null || Time.unscaledTime < refresh)
                return;

            refresh = Time.unscaledTime + .16f;
            ShiftSnapshot state = shift.Current;
            Write(day, WarehouseText.Format(dayFormat, DefaultDay, shift.Plan.day));
            Write(clock, shift.FormatClock());
            Write(instruction, state.SaveProblem ? shift.SaveProblemText : shift.Instruction);
            Write(wallet, WarehouseText.Format(walletFormat, DefaultWallet, settings.walletLabel, state.Wallet,
                settings.quotaTitle, state.Revenue, shift.Quota));
            wallet.color = shift.Now < state.QuotaUntil ? successColor : normalWallet;

            string currentReceipt = shift.ReceiptText;
            Toggle(receiptPanel, currentReceipt.Length != 0);
            Write(receipt, currentReceipt);
            receipt.color = (DispatchResult)state.ReceiptResult == DispatchResult.Paid ? successColor : normalReceipt;

            bool finished = shift.Phase == ShiftPhase.Passed || shift.Phase == ShiftPhase.Failed;
            bool previousShift = shift.Phase == ShiftPhase.Ready && shift.Now < state.ReportUntil;
            bool milestone = !finished && shift.Now < state.QuotaUntil;
            Toggle(outcomePanel, finished || previousShift || milestone);
            if (finished || previousShift || milestone)
            {
                outcome.color = shift.Phase != ShiftPhase.Failed ? successColor : normalOutcome;
                string result = previousShift ? settings.shiftReportPassed : finished ? shift.Instruction : settings.quotaReached;
                string summary = WarehouseText.Format(outcomeFormat, DefaultOutcome, result,
                    previousShift ? state.ReportRevenue : state.Revenue, previousShift ? state.ReportTarget : shift.Quota);
                if (finished || previousShift)
                    summary += "\n" + WarehouseText.Format(settings.shiftReportBreakdown,
                        "정상 {0}건   오배송 {1}건   손상 -${2}", state.Delivered, state.Misrouted, state.DamageDeduction);
                Write(outcome, summary);
            }
        }

        private void UpdateClockWarning(ShiftController shift)
        {
            float remaining = shift != null && shift.Phase == ShiftPhase.Working
                ? (float)(shift.Current.Deadline - shift.Now)
                : float.PositiveInfinity;
            if (remaining > WarningSeconds || remaining <= 0f)
            {
                if (clockWarningActive)
                {
                    clock.color = normalClock;
                    clock.rectTransform.anchoredPosition = clockRestPosition;
                    clockWarningActive = false;
                }
                return;
            }

            clockWarningActive = true;
            float elapsed = WarningSeconds - remaining;
            float pulse = .5f - .5f * Mathf.Cos(elapsed * 2f * Mathf.PI / clockPulsePeriod);
            clock.color = Color.Lerp(normalClock, clockWarningColor, pulse);

            float strength = remaining <= CriticalSeconds
                ? 1f : 1f - Mathf.Clamp01(elapsed / clockWarningShakeDuration);
            Vector2 shake = new(Mathf.Sin(elapsed * 78f), .55f * Mathf.Sin(elapsed * 101f));
            clock.rectTransform.anchoredPosition = clockRestPosition + shake * (clockShakePixels * strength);
        }

        private static void Toggle(GameObject panel, bool visible)
        {
            if (panel.activeSelf != visible) panel.SetActive(visible);
        }

        private static void Write(Text text, string value)
        {
            if (text != null && text.text != value)
                text.text = value;
        }
    }
}
