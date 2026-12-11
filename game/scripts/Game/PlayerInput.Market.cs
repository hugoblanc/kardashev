using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Game;

/// <summary>The market and the gifts to allies (Simulation.Market.cs).</summary>
public sealed partial class PlayerInput
{
    /// <param name="lots">Lots to buy, or to sell when negative.</param>
    public void Trade(ResourceKind good, int lots) => _driver.Submit(Command.Trade(_player, good, lots));

    public void Donate(int ally, ResourceKind stock, int amount) => _driver.Submit(Command.Donate(_player, ally, stock, amount));
}
