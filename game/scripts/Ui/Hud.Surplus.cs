using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// Resources that sleep and production that stopped (Hugo's 2026-12-11 match: 6 000 Food and 7 000 Credits unused, a
/// quarter of the Easy bot's army). A counter of the production buildings stopped on the map shown, under the idle
/// units; and, every few minutes at most, a quiet message when a stock sleeps above <see cref="SurplusWatch.Threshold"/>,
/// whose click goes to the stopped buildings (or to the market, once it exists: <see cref="OpenMarket"/>).
/// </summary>
public sealed partial class Hud
{
    public const string SurplusKey = "surplus";

    /// <summary>When a stock sleeps and which producers stopped; the self-test feeds it to skip the waits.</summary>
    public SurplusWatch Surplus { get; } = new();

    /// <summary>
    /// The market, for the alert's click when no production building is stopped. Left for the market lot to set (no market in
    /// the game on 2026-12-11): the resource that sleeps is the one to sell.
    /// </summary>
    public System.Action<ResourceKind>? OpenMarket { get; set; }

    /// <summary>The surplus alert while on screen, for the self-test to click.</summary>
    public Control? SurplusAlert => Keyed(SurplusKey) as Control;
    public string LastSurplusText { get; private set; } = "";
    public IdleButton StoppedProductionButton => _stoppedProduction;
    public IReadOnlyList<int> StoppedProduction => _stopped;

    private IdleButton _stoppedProduction = null!;
    private List<int> _stopped = new();
    private int _stoppedCursor;

    private void BuildStoppedProduction()
    {
        _stoppedProduction = new IdleButton(_icons.Get("barracks", _player), "bâtiments à l'arrêt",
            $"Bâtiments de production sans rien en file depuis {SurplusWatch.StoppedSeconds} s\nClic : le suivant   Double-clic ou Maj + clic : tous",
            new Vector2(IdleButtonWidth, 36), SelectStopped) { Visible = false };
        _leftColumn.AddChild(_stoppedProduction);
    }

    /// <summary>Twice a second, with the tooltips: the counter, then the alert if a stock sleeps.</summary>
    private void UpdateSurplus()
    {
        if (Watching || _sim.IsOver || _sim.Players[_player].Defeated) { _stoppedProduction.Visible = false; return; }
        int second = _sim.Tick / Simulation.TicksPerSecond;
        _stopped = Surplus.Stopped(second, Producers().Select(b => (b.Id, b.ProductionQueue.Count == 0)));
        _stoppedProduction.SetCount(_stopped.Count);
        _stoppedProduction.Visible = _stopped.Count > 0;

        var me = _sim.Players[_player];
        var stocks = new Dictionary<ResourceKind, int>
        {
            [ResourceKind.Food] = me.Food.ToIntFloor(),
            [ResourceKind.Materials] = me.Materials.ToIntFloor(),
            [ResourceKind.Credits] = me.Credits.ToIntFloor(),
        };
        if (Surplus.Update(second, stocks) is not { } kind) return;
        string text = SurplusWatch.Line(kind, stocks[kind]);
        System.Action? click = null;
        if (_stopped.Count > 0)
        {
            text += $"\n{_stopped.Count} {(_stopped.Count > 1 ? "bâtiments de production" : "bâtiment de production")} à l'arrêt.  Clic : y aller";
            click = () => SelectStopped(true);
        }
        else if (OpenMarket is { } market)
        {
            text += "\nClic : le marché";
            click = () => market(kind);
        }
        LastSurplusText = text;
        // Without a stopped building nor a market, the message is not clickable: a click would do nothing.
        ShowMessage(text, 0, click, null, SurplusKey);
        // A rare alert stays longer than the usual 3.5 s.
        if (Keyed(SurplusKey) is Control shown) shown.SetMeta("born", (double)shown.GetMeta("born") + 8);
    }

    /// <summary>
    /// Our complete buildings of the map shown that train fighters or medics (the military of the idle counter): the
    /// Centre de gouvernement, the Centre spatial and the supply docks aside, whose queues are empty most of the time on
    /// purpose. Only the map shown, like the idle units: the timers start again on a change of map.
    /// </summary>
    private IEnumerable<Entity> Producers() =>
        _sim.Entities.Where(e => e.Alive && e.Owner == _player && e.Kind == EntityKind.Building && e.IsComplete && e.Theatre == _input.Theatre
            && _sim.BuildingDef(e).Trains.Any(key => _sim.Content.Units[key] is { CanGather: false } u && (u.Damage > 0 || u.Heal > 0)));

    private void SelectStopped(bool all)
    {
        var stopped = _stopped.Select(id => _sim.Get(id)).Where(e => e is { Alive: true }).Select(e => e!).OrderBy(e => e.Id).ToList();
        if (stopped.Count == 0) { ShowMessage("Aucun bâtiment de production à l'arrêt"); return; }
        if (all) { _input.Select(stopped.Select(e => e.Id)); _input.CenterOnSelection(); return; }
        var next = stopped.FirstOrDefault(e => e.Id > _stoppedCursor) ?? stopped[0];
        _stoppedCursor = next.Id;
        _input.Select(new[] { next.Id });
        _input.CenterOnSelection();
    }
}
