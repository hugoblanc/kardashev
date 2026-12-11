using Kardashev.Sim.Commands;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>The Signal command: a marker for the allies that rides the lockstep and leaves the simulation untouched.</summary>
public class SignalTests
{
    [Fact]
    public void A_signal_changes_nothing_in_the_match()
    {
        var sim = TestUtil.NewMatch();
        var twin = TestUtil.NewMatch();
        var at = new FixVec2(Fix.FromInt(20), Fix.FromInt(30));
        for (int i = 0; i < 40; i++)
        {
            sim.Step(i % 5 == 0 ? [Command.Signal(0, Simulation.Ground, at), Command.Signal(1, 3, at)] : []);
            twin.Step([]);
        }
        Assert.Equal(twin.ComputeHash(), sim.ComputeHash());
    }

    /// <summary>Two branches adding a command each can pick the same number and still compile: this catches it.</summary>
    [Fact]
    public void Every_command_type_has_its_own_number()
    {
        var values = System.Enum.GetValues<CommandType>();
        Assert.Equal(System.Enum.GetNames<CommandType>().Length, values.Distinct().Count());
    }

    [Fact]
    public void A_signal_survives_serialization()
    {
        var at = new FixVec2(Fix.FromInt(12), Fix.Cents(4550));
        var back = Command.Deserialize(Command.Serialize([Command.Signal(1, 2, at)]))[0];
        Assert.Equal((CommandType.Signal, 1, 2, at), (back.Type, back.Player, back.DefIndex, back.TargetPos));
    }
}
