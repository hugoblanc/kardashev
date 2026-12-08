using System.Linq;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;

namespace Kardashev.Sim.Tests;

/// <summary>The Delete command: own units and buildings are destroyed at once, nothing refunded.</summary>
public class DeleteTests
{
    [Fact]
    public void Deleting_own_units_and_buildings_destroys_them_without_refund()
    {
        var sim = TestUtil.NewMatch();
        var hq = sim.Hq(0);
        var w = sim.UnitsOf(0, "worker")[0];
        int housing = sim.Content.Buildings.IndexOf("housing");
        sim.Step([Command.Build(0, [w.Id], housing, hq.TileX + 7, hq.TileY)]);
        var site = sim.Entities.Last(e => e.Kind == EntityKind.Building);
        int pop = sim.Players[0].PopUsed;

        sim.Step([Command.Delete(0, [w.Id, site.Id])]);
        Assert.Contains(sim.Events, e => e.Type == SimEventType.EntityDied && e.A == w.Id && e.B == 0);
        Assert.Contains(sim.Events, e => e.Type == SimEventType.EntityDied && e.A == site.Id);
        Assert.Null(sim.Get(w.Id));
        Assert.Null(sim.Get(site.Id));
        Assert.True(sim.Theatres[Simulation.Ground].Map.IsWalkable(site.TileX, site.TileY), "the site's ground is freed");
        Assert.Equal(pop - 1, sim.Players[0].PopUsed);
        // A twin match without the deletion ends the tick with exactly the same stock: nothing refunded.
        var twin = TestUtil.NewMatch();
        twin.Step([Command.Build(0, [w.Id], housing, hq.TileX + 7, hq.TileY)]);
        twin.Step([]);
        Assert.Equal((twin.Players[0].Food, twin.Players[0].Materials, twin.Players[0].Credits),
                     (sim.Players[0].Food, sim.Players[0].Materials, sim.Players[0].Credits));
    }

    [Fact]
    public void Deleting_what_is_not_yours_is_refused()
    {
        var sim = TestUtil.NewMatch();
        var enemyWorker = sim.UnitsOf(1, "worker")[0];
        var node = sim.NearestNode(sim.Hq(0), "ore");
        sim.Step([Command.Delete(0, [enemyWorker.Id, node.Id, sim.Hq(1).Id])]);
        Assert.NotNull(sim.Get(enemyWorker.Id));
        Assert.NotNull(sim.Get(node.Id));
        Assert.DoesNotContain(sim.Events, e => e.Type == SimEventType.EntityDied);
    }

    [Fact]
    public void Deleting_the_last_headquarters_loses_the_match()
    {
        var sim = TestUtil.NewMatch();
        sim.Step([Command.Delete(0, [sim.Hq(0).Id])]);
        Assert.True(sim.Players[0].Defeated);
        Assert.True(sim.IsOver);
        Assert.Equal(1, sim.WinningTeam);
    }

    [Fact]
    public void Delete_survives_serialization()
    {
        var back = Command.Deserialize(Command.Serialize([Command.Delete(1, [4, 8, 15])]));
        Assert.Equal(CommandType.Delete, back[0].Type);
        Assert.Equal(1, back[0].Player);
        Assert.Equal([4, 8, 15], back[0].Units);
    }
}
