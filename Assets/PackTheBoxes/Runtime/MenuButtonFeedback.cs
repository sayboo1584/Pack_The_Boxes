using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PackTheBoxes
{
    [RequireComponent(typeof(Button))]
    public sealed class MenuButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler
    {
        [SerializeField] private CanvasGroup highlight;
        [SerializeField, Min(.01f)] private float fadeSeconds = .10f;
        private Button button;
        private bool hovered;
        private bool selected;

        private void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(Click);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            if (button.IsInteractable())
                WarehouseAudio.Active?.Menu(WarehouseSound.Hover);
        }

        public void OnPointerExit(PointerEventData eventData) => hovered = false;
        public void OnSelect(BaseEventData eventData) => selected = eventData is not PointerEventData;
        public void OnDeselect(BaseEventData eventData) => selected = false;

        private void Update()
        {
            if (highlight == null)
                return;
            bool keyboard = selected && EventSystem.current != null &&
                EventSystem.current.currentSelectedGameObject == gameObject;
            float alpha = button.IsInteractable() && (hovered || keyboard) ? 1f : 0f;
            highlight.alpha = Mathf.MoveTowards(highlight.alpha, alpha, Time.unscaledDeltaTime / fadeSeconds);
        }

        private void OnDisable()
        {
            hovered = selected = false;
            if (highlight != null)
                highlight.alpha = 0f;
        }

        private static void Click() => WarehouseAudio.Active?.Menu(WarehouseSound.Click);
    }
}
