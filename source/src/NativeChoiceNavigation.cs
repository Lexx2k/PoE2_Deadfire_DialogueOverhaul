using System;
using System.Reflection;
using UnityEngine;

namespace Deadfire.DialogOverhaul
{
    // Observe the game's existing navigation; do not introduce a second input
    // handler or change which native answer the controller will activate.
    internal static class NativeChoiceNavigation
    {
        private static readonly PropertyInfo gamepad = Find("Game.GameInput", "UsingGamepad");
        private static readonly PropertyInfo selected = Find("GripDigital.Poe2.GamepadInputController", "CurrentSelected");

        private static PropertyInfo Find(string typeName, string property)
        {
            Type type = Type.GetType(typeName + ", Assembly-CSharp");
            return type == null ? null : type.GetProperty(property, BindingFlags.Public | BindingFlags.Static);
        }

        internal static bool UsingGamepad { get { return gamepad != null && System.Object.Equals(gamepad.GetValue(null, null), true); } }
        internal static Component Selected { get { return selected == null ? null : selected.GetValue(null, null) as Component; } }
    }
}
