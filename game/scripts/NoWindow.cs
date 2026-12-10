using Godot;

namespace Kardashev.Client;

/// <summary>
/// Runs without a window (Godot --headless, as tools/verify.sh quick launches the self-test): no display server and
/// nothing drawn. The two things that need one, the keyboard layout and the pictures, go through here, so the logic,
/// interface, save and network checks still run, and only the captures are skipped.
/// </summary>
public static class NoWindow
{
    public static bool Active { get; } = DisplayServer.GetName() == "headless";

    /// <summary>The key of the player's layout at this physical position; without a window, the physical key itself (QWERTY).</summary>
    public static Key Logical(Key physical) => Active ? physical : DisplayServer.KeyboardGetKeycodeFromPhysical(physical);

    /// <summary>The picture drawn in the viewport, to save at <paramref name="path"/>; null without a window, which the log says.</summary>
    public static Image? Capture(Viewport viewport, string path) => Skips(path) ? null : viewport.GetTexture().GetImage();

    /// <summary>True without a window: the capture at <paramref name="path"/> cannot be taken, and the log says so.</summary>
    public static bool Skips(string path)
    {
        if (Active) GD.Print($"capture sautée (sans fenêtre) : {path}");
        return Active;
    }
}
