using System.Linq;
using Godot;
using Kardashev.Client.Match;
using Kardashev.Sim;

namespace Kardashev.Client.Ui;

/// <summary>
/// The map governors in the HUD (lot G of plan-technique-age4.md): a gear beside each map tab, the panel it opens, and
/// the offer of a governor when the player opens a third map, the moment several maps start to need watching.
/// </summary>
public sealed partial class Hud
{
    private GovernorDriver? _governors;
    private bool _governorOffered;

    public GovernorPanel? GovernorPanel { get; private set; }
    public GovernorDriver? Governors => _governors;

    /// <summary>The gears beside the tabs; nothing in a match with a single map (no tabs).</summary>
    public void AddGovernors(GovernorDriver governors)
    {
        if (Tabs == null) return;
        _governors = governors;
        GovernorPanel = new GovernorPanel(_sim, governors);
        AddChild(GovernorPanel);
        for (int t = 0; t < _sim.Theatres.Count; t++) Tabs.AddBeside(t, new GovernorToggle(_sim, governors, t, OpenGovernor), GovernorToggle.Gap);
    }

    /// <summary>Opens the panel of a map's governor beside its gear, or closes it when it is already the one shown.</summary>
    public void OpenGovernor(int theatre)
    {
        if (GovernorPanel == null || Tabs == null) return;
        if (GovernorPanel.Visible && GovernorPanel.Theatre == theatre) { GovernorPanel.Visible = false; return; }
        _government.Visible = false;
        GovernorPanel.Show(theatre);
        var tab = Tabs.TabButton(theatre);
        var size = GovernorPanel.GetCombinedMinimumSize();
        // Beside the gear, level with its tab, and never over the bottom panel.
        float x = tab.GlobalPosition.X + tab.Size.X + GovernorToggle.Gap + GovernorToggle.Side + 8;
        float y = Mathf.Min(tab.GlobalPosition.Y, Size.Y - BottomHeight - 10 - size.Y);
        GovernorPanel.Position = new Vector2(x, Mathf.Max(8, y));
        GovernorPanel.Size = size;
    }

    /// <summary>The third map opened: a message offers to hand the Earth (or the first map held) to its governor.</summary>
    private void OfferGovernor(SimEvent ev)
    {
        if (_governors == null || _governorOffered || ev.Type != SimEventType.TheatreOpened || ev.B != _player || ev.Tick == 0) return;
        var me = _sim.Players[_player];
        var held = Enumerable.Range(0, _sim.Theatres.Count).Where(me.InTheatre).ToList();
        if (held.Count < 3) return;
        _governorOffered = true;
        int theatre = held.Contains(Simulation.Ground) ? Simulation.Ground : held[0];
        if (_governors.IsOn(theatre)) return;
        ShowMessage($"Trois cartes à suivre : le gouverneur peut garder « {MapName(theatre)} » en marche.  Clic : le régler", 0, () => OpenGovernor(theatre), UiTheme.Good);
    }
}
