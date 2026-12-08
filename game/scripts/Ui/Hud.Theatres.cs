using System;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The HUD of a match with several maps (lot 5a of plan-technique-age2.md): a provisional button to switch maps,
/// and attacks on a map not shown. The map tabs and clickable alerts of lot 5b will replace both.
/// </summary>
public sealed partial class Hud
{
    /// <summary>The map switch button, null in a match with a single map (age 1 looks as before).</summary>
    public Button? TheatreButton { get; private set; }

    /// <summary>Adds the map switch button under the Government button; <paramref name="onPress"/> shows the next map.</summary>
    public void AddTheatreButton(Action onPress)
    {
        var button = TheatreButton = new Button { Name = "TheatreButton", FocusMode = FocusModeEnum.None };
        // Same size and place as the Government button above it.
        button.AddThemeFontSizeOverride("font_size", 14);
        button.CustomMinimumSize = new Vector2(150, 36);
        button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        button.Pressed += onPress;
        _leftColumn.AddChild(button);
        _leftColumn.MoveChild(button, _govButton.GetIndex() + 1);
    }

    /// <summary>Tooltip of the switch button: the map shown, and the one F6 leads to.</summary>
    public void SetTheatreButton(string shown, string next)
    {
        if (TheatreButton == null) return;
        // The name stays in the tooltip: a long map name would widen the whole left column.
        TheatreButton.Text = "Changer de carte (F6)";
        TheatreButton.TooltipText = $"Carte affichée : {shown}. Passer à la carte « {next} » (F6) ; chaque carte garde sa caméra et sa sélection.";
    }

    /// <summary>An attack on one of ours: on the map shown, the usual alert; elsewhere, a message naming the map.</summary>
    private void RaiseAlert(Entity target)
    {
        if (_input.OnShownMap(target)) RaiseAlert(SimBridge.ToWorld(target.Position));
        else ShowMessage($"Nous sommes attaqués sur la carte « {_sim.Theatres[target.Theatre].Def.Name} » !  F6 : changer de carte", 20, null, UiTheme.Warning);
    }
}
