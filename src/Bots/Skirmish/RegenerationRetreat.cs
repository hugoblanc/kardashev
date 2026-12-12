using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// Units that heal by themselves (UnitDef.RegenPerSecond, Simulation.Recovery.cs) and have lost more than 60 % of their hit
/// points walk back home and stay out of the army until they are back above 95 %: a few seconds out of the fight save them.
/// One per army (the Earth's tactics, the system's fleet); the module skips the units it holds (<see cref="Resting"/>).
/// </summary>
internal sealed class RegenerationRetreat
{
    private readonly List<int> _resting = new();

    public bool Resting(int id) => _resting.Contains(id);

    public void Think(BotContext c, List<Entity> units, FixVec2 home)
    {
        _resting.RemoveAll(id => c.Sim.Get(id) is not { } u || u.Hp * 20 >= c.Sim.MaxHp(u) * 19);
        foreach (var u in units)
        {
            if (c.Sim.UnitDef(u).RegenPerSecond <= 0 || _resting.Contains(u.Id) || u.Hp * 10 >= c.Sim.MaxHp(u) * 4) continue;
            c.Issue(Command.Move(c.Player, [u.Id], home));
            _resting.Add(u.Id);
        }
    }
}
