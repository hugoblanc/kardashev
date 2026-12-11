using System.Linq;
using Kardashev.Client.Watch;

namespace Kardashev.Client.Game;

/// <summary>A watched match (<see cref="MatchOptions.Watch"/>): its controller, the maps it may show, the way out.</summary>
public sealed partial class MatchScene
{
    private WatchController? _watch;

    public WatchController? Watch => _watch;

    /// <summary>The way back to the menu, for the spectator's "Quitter".</summary>
    public void LeaveMatch() => Exit?.Invoke();

    private void ReadyWatch()
    {
        if (_options.Watch is not { } settings) return;
        Driver.ReadOnly = true;
        AddChild(_watch = new WatchController(this, settings));
    }

    /// <summary>The spectator sees every map some player holds or has held, not only seat 0's.</summary>
    private bool WatchCanShow(int theatre) =>
        _options.Watch != null && _sim.Players.Any(p => p.InTheatre(theatre) || p.Age >= _sim.Theatres[theatre].Def.Age);
}
