using Kardashev.Sim.Commands;

namespace Kardashev.Client.Game;

/// <summary>The AI programme (Simulation.ArtificialIntelligence.cs): its pace and the slider between capacity and alignment.</summary>
public sealed partial class PlayerInput
{
    public void SetAiPolicy(int pace, int capacityStep) => _driver.Submit(Command.SetAiPolicy(_player, pace, capacityStep));
}
