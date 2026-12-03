using System;
using System.Reflection;
using UnityEngine;

namespace Deadfire.DialogOverhaul
{
    internal static class DialoguePointer
    {
        private static readonly Type mouseType = Type.GetType("GripDigital.VirtualMouse.VirtualMouse, Assembly-CSharp");
        private static readonly PropertyInfo instance = Find("Instance");
        private static readonly PropertyInfo position = Find("CurrentPosition");
        private static readonly PropertyInfo visible = Find("IsVisible");

        private static PropertyInfo Find(string name)
        {
            return mouseType == null ? null : mouseType.GetProperty(name, BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance);
        }
        private static Component Mouse { get { return instance == null ? null : instance.GetValue(null, null) as Component; } }

        internal static bool TryPosition(out Vector3 screenPoint)
        {
            screenPoint = Vector3.zero;
            if (!NativeChoiceNavigation.UsingGamepad) { screenPoint = Input.mousePosition; return true; }
            Component mouse = Mouse;
            // A hidden controller cursor must not hover the last physical-mouse
            // position while the player is navigating answers with the stick.
            if (mouse == null || visible == null || position == null || !System.Object.Equals(visible.GetValue(mouse, null), true)) return false;
            object value = position.GetValue(mouse, null);
            if (!(value is Vector3)) return false;
            screenPoint = (Vector3)value;
            return true;
        }

        internal static Canvas CursorCanvas
        {
            get
            {
                Vector3 point;
                if (!NativeChoiceNavigation.UsingGamepad || !TryPosition(out point)) return null;
                Component mouse = Mouse;
                return mouse == null ? null : mouse.GetComponent<Canvas>();
            }
        }
    }

    // Keep the native cursor artwork, hotspot and movement. Only its drawing
    // order changes while the overhaul canvas is active.
    public sealed class DialogueCursorLayer : MonoBehaviour
    {
        private Canvas cursor;
        private int originalOrder;

        private void LateUpdate()
        {
            Canvas next = DialoguePointer.CursorCanvas;
            if (next != cursor) { Restore(); cursor = next; if (cursor != null) originalOrder = cursor.sortingOrder; }
            Canvas dialogue = GetComponent<Canvas>();
            if (cursor != null && dialogue != null) cursor.sortingOrder = Mathf.Max(originalOrder, dialogue.sortingOrder + 1);
        }
        private void Restore()
        {
            if (cursor != null) cursor.sortingOrder = originalOrder;
            cursor = null;
        }
        private void OnDisable() { Restore(); }
        private void OnDestroy() { Restore(); }
    }
}
