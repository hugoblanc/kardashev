using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kardashev.Client.Game;

/// <summary>
/// Shields the self-test from the computer it runs on: only the test's own events, marked with
/// <see cref="SyntheticDevice"/>, reach the game's nodes and interface. Dropped: the real pointer and trackpad of the
/// person working beside it, and the motion Godot replays at the real pointer whenever the interface changes under it
/// (a message appears, a grid is rebuilt), which used to move the test's pointer between two checks. So, unlike the
/// real game, the hovered control is only recomputed when the test moves its pointer.
/// A real key press is released at once, so that no key stays held. Not covered: IsMouseButtonPressed and real
/// modifier releases (global state of Input), the window's mouse enter and exit
/// notifications, and popup windows (tooltips, menus), which get their input before the root.
/// Also marks the end of each frame, after every other _Process, for <see cref="SelfTest"/>.
/// </summary>
public sealed partial class SelfTestIsolation : Node
{
    public const int SyntheticDevice = 0x5E1F;

    [Signal] public delegate void FrameEndedEventHandler();

    private readonly SortedDictionary<string, int> _dropped = new();

    public override void _Ready()
    {
        ProcessPriority = int.MaxValue;
        ProcessMode = ProcessModeEnum.Always;
        // Godot merges consecutive mouse motions without looking at their device: a real one would carry a test one away.
        Input.UseAccumulatedInput = false;
    }

    /// <summary>The last child of the root reads input before any other node, and before the interface.</summary>
    public override void _Input(InputEvent e)
    {
        if (e.Device == SyntheticDevice || e is not (InputEventMouse or InputEventKey or InputEventGesture or InputEventScreenTouch or InputEventScreenDrag)) return;
        string kind = $"{e.GetClass()} {e.Device}";
        _dropped[kind] = _dropped.GetValueOrDefault(kind) + 1;
        GetViewport().SetInputAsHandled();
        // Input has already recorded the key as held, and the camera pans on held keys: release it in this same
        // flush (Godot reads events queued during the flush before the frame's _Process).
        if (e is InputEventKey { Pressed: true } key)
        {
            var release = (InputEventKey)key.Duplicate();
            release.Pressed = false;
            release.Echo = false;
            release.Device = SyntheticDevice;
            Input.ParseInputEvent(release);
        }
    }

    public override void _Process(double delta)
    {
        var parent = GetParent();
        if (GetIndex() != parent.GetChildCount() - 1) parent.MoveChild(this, -1);
        EmitSignal(SignalName.FrameEnded);
    }

    public string Report() =>
        _dropped.Count == 0 ? "aucune" : string.Join(", ", _dropped.Select(d => $"{d.Value} {d.Key}"));
}
