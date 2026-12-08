using Godot;

namespace Kardashev.Client.Ui;

public sealed partial class Hud
{
    private PlayersPanel? _playersPanel;

    /// <summary>The list of players, under the Government button. Only with more than two players.</summary>
    public PlayersPanel? PlayersShown => _playersPanel;

    private void BuildPlayersPanel()
    {
        if (_sim.Players.Count <= 2) return;
        _playersPanel = new PlayersPanel { Name = "Players", SizeFlagsHorizontal = SizeFlags.ShrinkBegin, CustomMinimumSize = new Vector2(IdleButtonWidth, 0) };
        _leftColumn.AddChild(_playersPanel);
        _playersPanel.Init(_sim, _player);
    }
}
