using Godot;

namespace Kardashev.Client.Ui;

/// <summary>
/// A watched match (Watch.WatchController): nobody plays, so the player's tools step aside. The command grid gives its
/// place to the spectator's desk, the selection panel only shows while something is selected, and the idle counters,
/// the Government button, the next step card, the messages and the resign button are hidden.
/// </summary>
public sealed partial class Hud
{
    public const float WatchSelectionWidth = 440;

    public bool Watching { get; private set; }
    private Control? _watchCard;

    public void EnterWatchMode(Control console, Control banner, Control card)
    {
        Watching = true;
        var info = (Control)_bottom.GetChild(1);
        var commands = (Control)_bottom.GetChild(2);
        commands.Visible = false;
        info.SizeFlagsHorizontal = SizeFlags.Fill;
        info.CustomMinimumSize = new Vector2(WatchSelectionWidth, 0);
        _bottom.AddChild(console);
        _bottom.MoveChild(console, 1);
        _idleWorkers.Visible = _idleArmy.Visible = false;
        _govButton.Visible = _marketButton.Visible = false;
        if (_playersPanel != null) _playersPanel.Visible = false;
        _messages.Visible = false;
        _topColumn.AddChild(banner);
        _topColumn.MoveChild(banner, 0);
        AddChild(card);
        _watchCard = card;
    }

    /// <summary>The selection panel of a watched match shows while something is selected, for a look at a unit or a building.</summary>
    private void UpdateWatch()
    {
        if (!Watching) return;
        ((Control)_bottom.GetChild(2)).Visible = _input.Selection.Count > 0;
    }
}
