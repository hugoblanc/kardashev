using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim;

namespace Kardashev.Client.Ui;

/// <summary>
/// Who is in the match, in team order (the local player's team first): colour, name, ally or enemy,
/// and who is out. Only shown with more than two players, where colours alone no longer say who is who.
/// </summary>
public sealed partial class PlayersPanel : PanelContainer
{
    private Simulation _sim = null!;
    private int _player;
    private readonly List<(int Player, Label Name, ColorRect Swatch)> _rows = new();
    /// <summary>The "Donner" button of each ally (DonatePanel.cs), hidden once the ally is out.</summary>
    private readonly List<(int Player, Button Button)> _gifts = new();
    private double _refresh;

    /// <param name="donate">Opens the gift panel for an ally; null: no gift button (a watched match).</param>
    public void Init(Simulation sim, int player, System.Action<int>? donate = null)
    {
        _sim = sim;
        _player = player;
        MouseFilter = MouseFilterEnum.Ignore;
        var st = UiTheme.Panel(8);
        st.BgColor = new Color(UiTheme.PanelBg, 0.78f);
        st.ContentMarginLeft = st.ContentMarginRight = 10;
        st.ContentMarginTop = st.ContentMarginBottom = 6;
        AddThemeStyleboxOverride("panel", st);
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 2);
        AddChild(col);

        int myTeam = sim.Players[player].Team;
        var order = sim.Players.OrderBy(p => p.Team == myTeam ? -1 : p.Team).ThenBy(p => p.Index != player).ThenBy(p => p.Index);
        int lastTeam = int.MinValue;
        foreach (var p in order)
        {
            if (p.Team != lastTeam)
            {
                bool mine = p.Team == myTeam;
                col.AddChild(UiTheme.Label(mine ? "Votre équipe" : $"Adversaire{(sim.Players.Count(o => o.Team == p.Team) > 1 ? "s" : "")}", 13, mine ? UiTheme.Accent : UiTheme.Warning, true));
                lastTeam = p.Team;
            }
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 6);
            var swatch = new ColorRect { Color = Render.Palette.TeamColor(p.Index), CustomMinimumSize = new Vector2(10, 10), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
            row.AddChild(swatch);
            var name = UiTheme.Label(Texts.PlayerName(sim, p.Index, player), 13, UiTheme.Text);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(name);
            if (donate != null && p.Index != player && !sim.AreEnemies(player, p.Index)) row.AddChild(GiftButton(p.Index, donate));
            col.AddChild(row);
            _rows.Add((p.Index, name, swatch));
        }
        Refresh();
    }

    private Button GiftButton(int ally, System.Action<int> donate)
    {
        var gift = new Button { Text = "Donner", FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand,
            TooltipText = "Donner des ressources à cet allié" };
        gift.AddThemeFontSizeOverride("font_size", 12);
        gift.Pressed += () => donate(ally);
        _gifts.Add((ally, gift));
        return gift;
    }

    /// <summary>The gift button of an ally, or null (self-test).</summary>
    public Button? GiftButtonOf(int ally) => _gifts.Find(g => g.Player == ally).Button;

    /// <summary>Names as shown, in display order (read by the team check).</summary>
    public IEnumerable<string> Lines => _rows.Select(r => r.Name.Text);

    public override void _Process(double delta)
    {
        if (_sim == null || (_refresh -= delta) > 0) return;
        _refresh = 0.5;
        Refresh();
    }

    private void Refresh()
    {
        foreach (var (p, name, swatch) in _rows)
        {
            bool out_ = _sim.Players[p].Defeated;
            name.Text = Texts.PlayerName(_sim, p, _player) + (out_ ? " - éliminé" : "");
            name.Modulate = out_ ? new Color(1, 1, 1, 0.45f) : Colors.White;
            swatch.Modulate = name.Modulate;
        }
        foreach (var (p, gift) in _gifts) gift.Visible = !_sim.Players[p].Defeated && !_sim.Players[_player].Defeated;
    }
}
