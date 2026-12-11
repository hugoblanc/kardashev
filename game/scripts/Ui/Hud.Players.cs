using Godot;

namespace Kardashev.Client.Ui;

public sealed partial class Hud
{
    private PlayersPanel? _playersPanel;
    private DonatePanel? _donate;

    /// <summary>The list of players, under the Government button. Only with more than two players.</summary>
    public PlayersPanel? PlayersShown => _playersPanel;
    /// <summary>The gift panel, opened from an ally's "Donner" button; null without an ally.</summary>
    public DonatePanel? Donate => _donate;

    private void BuildPlayersPanel()
    {
        if (_sim.Players.Count <= 2) return;
        _playersPanel = new PlayersPanel { Name = "Players", SizeFlagsHorizontal = SizeFlags.ShrinkBegin, CustomMinimumSize = new Vector2(IdleButtonWidth, 0) };
        _leftColumn.AddChild(_playersPanel);
        bool allies = false;
        foreach (var p in _sim.Players) allies |= p.Index != _player && !_sim.AreEnemies(_player, p.Index);
        if (allies) BuildDonatePanel();
        _playersPanel.Init(_sim, _player, allies ? OpenDonate : null);
    }

    /// <summary>Beside the left column, at the height of the players list.</summary>
    private void BuildDonatePanel()
    {
        _donate = new DonatePanel { Name = "Donate" };
        _donate.SetAnchorsPreset(LayoutPreset.TopLeft);
        AddChild(_donate);
        _donate.Init(_sim, _input, _player);
    }

    private void OpenDonate(int ally)
    {
        if (_donate == null || _playersPanel == null || Watching) return;
        if (_donate.Visible && _donate.Ally == ally) { _donate.Close(); return; }
        _donate.Open(ally);
        // Beside the players list, kept on screen however long the left column has grown.
        float y = Mathf.Min(_playersPanel.GetGlobalRect().Position.Y, GetViewportRect().Size.Y - _donate.GetCombinedMinimumSize().Y - 230);
        _donate.Position = new Vector2(IdleColumnWidth + 4, Mathf.Max(TopBarHeight + 8, y));
    }
}
