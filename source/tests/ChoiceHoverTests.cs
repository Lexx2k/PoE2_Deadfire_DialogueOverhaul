using Deadfire.DialogOverhaul;
using UnityEngine;
using UnityEngine.UI;

// Small renderer substitutes let the actual ChoiceHover component run without
// starting Unity. Native selection identity is verified against the game DLL.
namespace UnityEngine
{
    public class Component { }
    public class MonoBehaviour : Component
    {
        public bool enabled = true;
        public Button TestButton = new Button();
        public T GetComponent<T>() where T : class { return TestButton as T; }
    }
    public struct Color
    {
        public int Value;
        public static Color white { get { return new Color { Value = 1 }; } }
    }
}
namespace UnityEngine.UI { public class Button { public bool interactable = true; } }
namespace UnityEngine.EventSystems
{
    public class PointerEventData { }
    public interface IPointerEnterHandler { void OnPointerEnter(PointerEventData data); }
    public interface IPointerExitHandler { void OnPointerExit(PointerEventData data); }
}
namespace Deadfire.DialogOverhaul
{
    public class NativeText
    {
        private string value = "";
        public int Writes;
        public string text { get { return value; } set { this.value = value; Writes++; } }
        public Color color;
    }
}
static class ChoiceHoverTests
{
    public static void Run()
    {
        const string answer = "<color=#747474>2: <i>Ask again.</i></color>";
        var a = new ChoiceHover { Label = new NativeText { text = answer, color = new Color { Value = 7 } } };
        var b = new ChoiceHover { Label = new NativeText { text = "3: Leave." } };
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
        a.SetControllerFocus(true, true);
        Check(a.Label.text == Formatting.Hover(answer), "Controller focus highlights a previously read answer");
        int writes = a.Label.Writes;
        a.SetControllerFocus(true, true);
        Check(a.Label.Writes == writes, "Unchanged focus does not rebuild text every frame");
        a.SetControllerFocus(false, true); b.SetControllerFocus(true, true);
        Check(a.Label.text == answer && a.Label.color.Value == 7 && b.Label.text.Contains("#F3983D"), "Moving focus restores previous styles and highlights only the new answer");
        a.OnPointerEnter(null);
        Check(a.Label.text == answer, "A stationary mouse cannot override controller selection");
        a.SetControllerFocus(false, false); b.SetControllerFocus(false, false);
        Check(a.Label.text == Formatting.Hover(answer) && b.Label.text == "3: Leave.", "Switching to mouse restores pointer hover and clears gamepad focus");
        a.OnPointerExit(null);
        Check(a.Label.text == answer, "Mouse exit restores authored emphasis and read colour");
        a.TestButton.interactable = false; a.SetControllerFocus(true, true);
        Check(a.Label.text == answer, "Unavailable answers are never highlighted as selectable");
        a.TestButton.interactable = true; a.SetControllerFocus(true, true);
        typeof(ChoiceHover).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(a, null);
        Check(a.Label.text == answer, "Hidden or destroyed choices release their highlight");
        Check(Formatting.OptionText("– <i>Ask.</i>", 1) == Formatting.OptionText("- <i>Ask.</i>", 1), "Controller dash changes keep the same response-list key");
        Check(Formatting.OptionText("– Ask.", 1) == "2: Ask." && Formatting.OptionText("2: Ask.", 1) == "2: Ask.", "Controller and mouse labels retain stable numbering");
        Check(Formatting.OptionText("2: Wait – really?", 1) == "2: Wait – really?", "Dashes in actual answer text remain unchanged");
        Console.WriteLine("11 controller choice checks passed.");
    }
}
