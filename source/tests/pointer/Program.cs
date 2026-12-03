using System.Reflection;
using Deadfire.DialogOverhaul;
using UnityEngine;
using GripDigital.VirtualMouse;

try
{
    int checks = 0;
    void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }
    void Tick(DialogueCursorLayer layer, string method = "LateUpdate")
    {
        typeof(DialogueCursorLayer).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(layer, null);
    }
    Input.mousePosition = new Vector3(100, 200, 0);
    Game.GameInput.UsingGamepad = false;
    Check(DialoguePointer.TryPosition(out var point) && point.x == 100 && point.y == 200, "Mouse input retains the physical screen position");
    Game.GameInput.UsingGamepad = true;
    Check(!DialoguePointer.TryPosition(out point), "Missing controller cursor cannot use stale mouse coordinates");
    var mouse = new VirtualMouse { TestCanvas = new Canvas { sortingOrder = 0 }, CurrentPosition = new Vector3(800, 600, 0) };
    VirtualMouse.Instance = mouse;
    Check(!DialoguePointer.TryPosition(out point), "Hidden inspection cursor does not hover text");
    mouse.IsVisible = true;
    Check(DialoguePointer.TryPosition(out point) && point.x == 800 && point.y == 600, "Controller inspection uses virtual screen coordinates");
    var layer = new DialogueCursorLayer { TestCanvas = new Canvas { sortingOrder = 200 } };
    Tick(layer);
    Check(mouse.TestCanvas.sortingOrder == 201, "Native cursor draws above dialogue and its tooltips");
    Tick(layer);
    Check(mouse.TestCanvas.sortingOrder == 201, "Repeated updates do not increase the drawing order");
    mouse.IsVisible = false; Tick(layer);
    Check(mouse.TestCanvas.sortingOrder == 0, "Leaving inspection mode restores original cursor order");
    mouse.IsVisible = true; mouse.TestCanvas.sortingOrder = 300; Tick(layer);
    Check(mouse.TestCanvas.sortingOrder == 300, "An already higher cursor canvas stays higher");
    Tick(layer, "OnDisable");
    Check(mouse.TestCanvas.sortingOrder == 300, "Closing dialogue restores the saved high order");
    mouse.TestCanvas.sortingOrder = 0; Tick(layer);
    Game.GameInput.UsingGamepad = false; Tick(layer);
    Check(mouse.TestCanvas.sortingOrder == 0 && DialoguePointer.TryPosition(out point) && point.x == 100, "Switching to mouse restores cursor order and mouse hit testing");
    Game.GameInput.UsingGamepad = true; Tick(layer);
    var replacement = new VirtualMouse { TestCanvas = new Canvas { sortingOrder = 5 }, IsVisible = true };
    VirtualMouse.Instance = replacement; Tick(layer);
    Check(mouse.TestCanvas.sortingOrder == 0 && replacement.TestCanvas.sortingOrder == 201, "Recreated native cursor releases the old canvas");
    Tick(layer, "OnDestroy");
    Check(replacement.TestCanvas.sortingOrder == 5, "Destroying the overlay restores native rendering");
    Console.WriteLine(checks + " controller inspection cursor checks passed.");
    return 0;
}
catch (Exception error) { Console.Error.WriteLine(error); return 1; }

// Test-only substitutes. The adapter runs unchanged, including reflection into
// the same assembly/type/property names exposed by the shipped game.
namespace UnityEngine
{
    public class Component
    {
        public Canvas TestCanvas;
        public T GetComponent<T>() where T : class { return TestCanvas as T; }
    }
    public class MonoBehaviour : Component { }
    public class Canvas : Component { public int sortingOrder; }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero { get { return new Vector3(); } }
    }
    public static class Input { public static Vector3 mousePosition; }
    public static class Mathf { public static int Max(int a, int b) { return Math.Max(a, b); } }
}
namespace Game { public static class GameInput { public static bool UsingGamepad { get; set; } } }
namespace GripDigital.Poe2 { public static class GamepadInputController { public static Component CurrentSelected { get; set; } } }
namespace GripDigital.VirtualMouse
{
    public class VirtualMouse : Component
    {
        public static VirtualMouse Instance { get; set; }
        public Vector3 CurrentPosition { get; set; }
        public bool IsVisible { get; set; }
    }
}
