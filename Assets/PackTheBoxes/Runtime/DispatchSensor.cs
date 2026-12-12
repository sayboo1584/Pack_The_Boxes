using UnityEngine;
using TMPro;

namespace PackTheBoxes
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class DispatchSensor : MonoBehaviour
    {
        [SerializeField, Min(0)] private int route;
        [SerializeField] private TMP_Text destinationSign;
        [SerializeField] private Renderer floorMarker;
        private MaterialPropertyBlock routeProperties;
        [SerializeField] private DispatchRewardView reward;
        internal ShiftController Shift { get; set; }
        internal int Route => route;
        internal string Destination => destinationSign != null ? destinationSign.text : string.Empty;

        private void Awake() => WarehouseText.ApplyFont(destinationSign);

        internal void SetRouteColor(Color color)
        {
            if (destinationSign != null)
                destinationSign.color = color;
            if (floorMarker != null)
            {
                routeProperties ??= new MaterialPropertyBlock();
                floorMarker.GetPropertyBlock(routeProperties);
                routeProperties.SetColor("_BaseColor", color);
                floorMarker.SetPropertyBlock(routeProperties);
            }
        }
        internal void ShowReward(int amount)
        {
            if (reward != null)
                reward.Play(amount);
        }

        private void OnTriggerEnter(Collider hit) => TryContact(hit);
        private void OnTriggerStay(Collider hit) => TryContact(hit);

        private void TryContact(Collider hit)
        {
            if (Shift != null && hit.attachedRigidbody != null && hit.attachedRigidbody.TryGetComponent(out Carton carton))
                Shift.Contact(carton, Route);
        }
    }
}
