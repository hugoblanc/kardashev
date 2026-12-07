using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Ui;

/// <summary>
/// The 5 x 3 command panel, keyed by physical position like the keyboard under the left hand:
/// row 1 = Q W E R T, row 2 = A S D F G, row 3 = Z X C V B on QWERTY (A Z E R T / Q S D F G / W X C V B on AZERTY).
/// Every button sits at the slot of its key, and the label shows the key of the player's own layout.
/// </summary>
public static class CommandGrid
{
    public const int Columns = 5;
    public const int Slots = 15;

    public static readonly Key[] PhysicalKeys =
    [
        Key.Q, Key.W, Key.E, Key.R, Key.T,
        Key.A, Key.S, Key.D, Key.F, Key.G,
        Key.Z, Key.X, Key.C, Key.V, Key.B,
    ];

    // Unit commands live on the bottom row: it holds no camera pan key, so an army never steals the pan keys.
    public const int AttackMoveSlot = 10;
    public const int StopSlot = 11;
    public const int PatrolSlot = 12;
    public const int CancelTrainSlot = 14;

    /// <summary>Building or unit key -> slot. Buildings fill rows 1 and 2; trained units start at the first slot.</summary>
    public static readonly Dictionary<string, int> SlotOf = new()
    {
        ["housing"] = 0, ["farm"] = 1, ["mine"] = 2, ["thermal"] = 3, ["solar"] = 4,
        ["business"] = 5, ["barracks"] = 6, ["factory"] = 7, ["spaceport"] = 8, ["hq"] = 9,
        ["worker"] = 0, ["infantry"] = 0, ["tank"] = 0, ["drone"] = 1, ["artillery"] = 2,
    };

    /// <summary>The key printed on the slot, in the player's keyboard layout.</summary>
    public static string Label(int slot)
    {
        if (slot < 0 || slot >= Slots) return "";
        var logical = DisplayServer.KeyboardGetKeycodeFromPhysical(PhysicalKeys[slot]);
        return OS.GetKeycodeString(logical == Key.None ? PhysicalKeys[slot] : logical);
    }

    /// <summary>Slot of a key press, or -1.</summary>
    public static int SlotOfEvent(InputEventKey key)
    {
        var phys = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        return System.Array.IndexOf(PhysicalKeys, phys);
    }

    public static bool IsSlotKey(Key physical) => System.Array.IndexOf(PhysicalKeys, physical) >= 0;
}
