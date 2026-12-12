using System;
using UnityEngine;
using TMPro;

namespace PackTheBoxes
{
    [DisallowMultipleComponent]
    public sealed class ShiftFixtures : MonoBehaviour
    {
        private const string DefaultQuotaFormat = "Day {0}   {1}\n${2} / ${3}";
        [SerializeField] private Transform receivingDrop;
        [SerializeField] private ShiftStation[] stations;
        [SerializeField] private DispatchSensor[] dispatchLanes;
        [SerializeField] private ShelfBin[] shelfBins;

        [Header("World displays")]
        [SerializeField] private TMP_Text orderText;
        [SerializeField] private OrderBoard orderBoard;
        [SerializeField] private TMP_Text quota;
        [SerializeField] private QuotaSpriteDisplay quotaSprites;
        [SerializeField] private QuotaSpriteDisplay[] additionalQuotaDisplays = Array.Empty<QuotaSpriteDisplay>();
        [SerializeField] private TMP_Text rerollCountdown;
        [SerializeField, Tooltip("0: day, 1: quota label, 2: earned, 3: target.")]
        private string quotaFormat = DefaultQuotaFormat;
        [SerializeField, Tooltip("0: seconds until reroll. Hidden while the lever is available.")]
        private string countdownFormat = "{0}s";
        [SerializeField] private WarehouseCelebrations celebrations;
        [SerializeField] private Color quotaHighlight = new Color32(226, 245, 100, 255);

        private ShiftController bound;
        private float nextUpdate;
        private string idleOrders;
        private string idleQuota;
        private Color quotaColor;

        internal Transform ReceivingDrop => receivingDrop;
        internal ShelfBin[] ShelfBins => shelfBins ?? Array.Empty<ShelfBin>();

        private void Awake()
        {
            WarehouseText.ApplyFont(quota);
            quotaSprites?.ShowIdle();
            foreach (QuotaSpriteDisplay display in additionalQuotaDisplays)
                display?.ShowIdle();
            idleOrders = orderText?.text;
            idleQuota = quota?.text;
            quotaColor = quota != null ? quota.color : Color.white;
            foreach (TMP_Text label in GetComponentsInChildren<TMP_Text>(true))
                WarehouseText.ApplyFont(label);
            Write(rerollCountdown, string.Empty);
        }

        internal bool HasLayout(int cartonTypes, int routes)
        {
            if (receivingDrop == null || (quota == null && quotaSprites == null) || (orderText == null && orderBoard == null) || stations?.Length != 3 ||
                dispatchLanes?.Length != routes || ShelfBins.Length != cartonTypes)
                return false;

            for (int i = 0; i < ShelfBins.Length; i++)
                if (ShelfBins[i] == null || ShelfBins[i].Index != i || !ShelfBins[i].HasView)
                    return false;

            for (int i = 0; i < stations.Length; i++)
                if (stations[i] == null || (int)stations[i].Kind != i)
                    return false;

            for (int i = 0; i < dispatchLanes.Length; i++)
                if (dispatchLanes[i] == null || dispatchLanes[i].Route != i)
                    return false;

            return true;
        }

        internal void Bind(ShiftController shift)
        {
            bound = shift;
            nextUpdate = 0f;
            foreach (ShiftStation station in stations)
                station.Bind(shift);
            foreach (DispatchSensor lane in dispatchLanes)
            {
                lane.Shift = shift;
                lane.SetRouteColor(DestinationColor(lane.Route));
            }
        }

        internal void Unbind(ShiftController shift)
        {
            if (bound != shift)
                return;

            Bind(null);
            if (celebrations != null)
                celebrations.Clear();
            Write(orderText, idleOrders);
            if (orderBoard != null)
                orderBoard.ShowIdle();
            quotaSprites?.ShowIdle();
            foreach (QuotaSpriteDisplay display in additionalQuotaDisplays)
                display?.ShowIdle();
            Write(quota, idleQuota);
            if (quota != null)
                quota.color = quotaColor;
            Write(rerollCountdown, string.Empty);
        }

        internal void AnimateStation(StationKind kind) => stations[(int)kind].Pull();

        internal Vector3 StationPosition(StationKind kind) => stations[(int)kind].transform.position;

        internal string StationTitle(StationKind kind) => stations[(int)kind].Title;
        internal Color DestinationColor(int route) => orderBoard != null ? orderBoard.RouteColor(route) : OrderDisplay.RouteColor(route);
        internal string DestinationTitle(int route) => dispatchLanes[route].Destination;

        internal void ShowQuotaCelebration()
        {
            if (celebrations != null)
                celebrations.PlayQuotaReached();
        }

        internal void ShowDispatchReward(int route, int amount)
        {
            if (route >= 0 && route < dispatchLanes.Length && dispatchLanes[route] != null)
                dispatchLanes[route].ShowReward(amount);
        }

        internal void Render(ShiftController shift)
        {
            if (bound != shift || Time.unscaledTime < nextUpdate)
                return;

            nextUpdate = Time.unscaledTime + .2f;
            ShiftSnapshot state = shift.Current;
            int cooldown = Mathf.Max(0, (int)Math.Ceiling(state.RerollAt - shift.Now));
            if (orderBoard != null)
                orderBoard.Render(shift, cooldown);
            else
                Write(orderText, shift.FormatOrders());
            bool flash = shift.Now < state.QuotaUntil && (int)(Time.unscaledTime * 6f) % 2 == 0;
            if (quotaSprites != null)
                quotaSprites.Render(shift.Plan.day, state.Revenue, shift.Quota, flash, quotaHighlight);
            else if (quota != null)
            {
                string goal = state.Revenue >= shift.Quota ? shift.SettingsText.quotaReached : shift.SettingsText.quotaTitle;
                Write(quota, WarehouseText.Format(quotaFormat, DefaultQuotaFormat,
                    shift.Plan.day, goal, state.Revenue, shift.Quota));
                quota.color = flash ? quotaHighlight : quotaColor;
            }
            foreach (QuotaSpriteDisplay display in additionalQuotaDisplays)
                display?.Render(shift.Plan.day, state.Revenue, shift.Quota, flash, quotaHighlight);
            Write(rerollCountdown, cooldown > 0 ? WarehouseText.Format(countdownFormat, "{0}s", cooldown) : string.Empty);
        }

        private static void Write(TMP_Text label, string value)
        {
            if (label != null && label.text != value)
                label.text = value;
        }
    }
}
