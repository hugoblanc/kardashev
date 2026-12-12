using Kardashev.Sim.Commands;

namespace Kardashev.Client.Game;

/// <summary>M14 (Simulation.ProductionLoop.cs): cancelling construction sites, production in a loop.</summary>
public sealed partial class PlayerInput
{
    public void CancelBuild(int[] sites)
    {
        if (sites.Length > 0) _driver.Submit(Command.CancelBuild(_player, sites));
    }

    public void SetProductionLoop(int[] buildings, bool on)
    {
        if (buildings.Length == 0) return;
        _driver.Submit(Command.SetProductionLoop(_player, buildings, on));
        Message?.Invoke(on ? "Production en boucle activée" : "Production en boucle désactivée");
    }
}
