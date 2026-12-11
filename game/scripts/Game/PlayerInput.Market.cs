using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Game;

/// <summary>The market of the Centre d'affaires and the gifts to allies (Simulation.Market.cs).</summary>
public sealed partial class PlayerInput
{
    /// <param name="lots">Lots to buy, or to sell when negative.</param>
    public void Trade(int building, ResourceKind good, int lots) => _driver.Submit(Command.Trade(_player, building, good, lots));

    public void Donate(int ally, ResourceKind stock, int amount) => _driver.Submit(Command.Donate(_player, ally, stock, amount));
}
