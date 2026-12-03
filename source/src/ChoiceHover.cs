using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Deadfire.DialogOverhaul
{
    public sealed class ChoiceHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public NativeText Label;
        public Component NativeSource;
        private Color original;
        private string originalText;
        private bool pointerInside, controllerFocused, usingGamepad, highlighted;

        public void OnPointerEnter(PointerEventData data) { pointerInside = true; Refresh(); }
        public void OnPointerExit(PointerEventData data) { pointerInside = false; Refresh(); }

        public void SetControllerFocus(bool focused, bool gamepad)
        {
            controllerFocused = focused; usingGamepad = gamepad; Refresh();
        }

        private void Refresh()
        {
            Button button = GetComponent<Button>();
            bool next = enabled && (button == null || button.interactable) &&
                (usingGamepad ? controllerFocused : pointerInside);
            if (Label == null || next == highlighted) return;
            if (next)
            {
                original = Label.color; originalText = Label.text;
                Label.text = Formatting.Hover(originalText); Label.color = Color.white;
            }
            else { Label.text = originalText; Label.color = original; }
            highlighted = next;
        }

        private void OnDisable()
        {
            pointerInside = controllerFocused = false;
            if (Label != null && highlighted) { Label.text = originalText; Label.color = original; }
            highlighted = false;
        }
    }
}
