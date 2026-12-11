using Kardashev.Client.Ui;

namespace Kardashev.Client.Game;

/// <summary>The type of map that "Aléatoire" drew, said once the match really runs (after the briefing, on every machine).</summary>
public sealed partial class MatchScene
{
    private bool _mapAnnounced;

    /// <summary>The message shown at the start of a match whose map type was drawn (client checks).</summary>
    public static string DrawnMapMessage(Kardashev.Sim.MapType type) =>
        $"Carte tirée au sort : {MapTypeNames.Name(type)} - {MapTypeNames.Line(type)}";

    private void AnnounceDrawnMap()
    {
        if (_mapAnnounced || !_options.MapTypeDrawn || _sim.Tick == 0) return;
        _mapAnnounced = true;
        // A match resumed from a save is already under way: the player knows the map.
        if (_sim.Tick > Kardashev.Sim.Simulation.TicksPerSecond * 5) return;
        _hud.ShowMessage(DrawnMapMessage(_sim.Setup.MapType));
    }
}
