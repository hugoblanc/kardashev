using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Headless;

/// <summary>
/// --defense: a base under the first wave of a Normal bot (about 100 population at 13 min, measured by --series), for five
/// minutes (13 to 18 min). The defender has half that army, 20 workers mining by the headquarters, and in some cases
/// Tourelles and the general alert (workers in the shelters). The wave attack-moves on the headquarters; its artillery,
/// when it has some, shoots the nearest Tourelle first, as the bots do (TacticsModule.SiegeTarget).
/// </summary>
internal static class DefenseBench
{
    private const int Second = Simulation.TicksPerSecond;
    private const int Minutes = 5;

    private static readonly (string Key, int Count)[] NormalWave = [("infantry", 33), ("tank", 14), ("drone", 24), ("sniper", 6), ("medic", 5)];
    private static readonly (string Key, int Count)[] HalfArmy = [("infantry", 16), ("tank", 7), ("drone", 12), ("sniper", 3), ("medic", 2)];
    private static readonly (int X, int Y)[] TowerSpots = [(12, 8), (8, 12), (11, 11)];
    private static readonly (int X, int Y)[] OreSpots = [(9, 2), (9, 4), (2, 9), (4, 9), (7, 7), (13, 3), (3, 13)];

    public static void Run(int armyPercent)
    {
        var army = Scale(NormalWave, armyPercent);
        Console.WriteLine($"== Défense de base : la première vague d'un bot Normal ({Pop(NormalWave)} pop), {Minutes} minutes (13 à 18 min)");
        Console.WriteLine($"Défenseur : 20 ouvriers à la mine près du Centre de gouvernement ; armée = {armyPercent} % de la vague ({Pop(army)} pop, --army P).");
        Console.WriteLine("cas                                                CG (PV)    chute  tourelles  ouvriers (abrités au pic)  armée déf.  combattants de la vague  verdict");
        Case("armée seule", army, towers: 0, alert: false, guns: 0);
        Case("armée + alerte", army, towers: 0, alert: true, guns: 0);
        Case("armée + 2 tourelles + alerte", army, towers: 2, alert: true, guns: 0);
        Case("armée + 3 tourelles + alerte", army, towers: 3, alert: true, guns: 0);
        Case("3 tourelles + alerte, sans armée", [], towers: 3, alert: true, guns: 0);
        Case("armée + 3 tourelles + alerte, vague + 4 artill.", army, towers: 3, alert: true, guns: 4);
        Case("armée + 3 tourelles + alerte, vague + 8 artill.", army, towers: 3, alert: true, guns: 8);
    }

    private static (string Key, int Count)[] Scale((string Key, int Count)[] army, int percent) =>
        army.Select(a => (a.Key, (a.Count * percent + 50) / 100)).ToArray();

    private static int Pop((string Key, int Count)[] army)
    {
        var content = GameContent.CreateDefault();
        return army.Sum(a => content.Units[a.Key].Pop * a.Count);
    }

    private static FixVec2 At(int x, int y) => new(Fix.FromInt(x) + Fix.Half, Fix.FromInt(y) + Fix.Half);

    private static List<Entity> SpawnArmy(Simulation sim, (string Key, int Count)[] army, int owner, int x, int y, int width)
    {
        var units = new List<Entity>();
        int i = 0;
        foreach (var (key, count) in army)
            for (int n = 0; n < count; n++, i++)
                units.Add(sim.SandboxSpawnUnit(key, owner, At(x + i % width, y + i / width)));
        return units;
    }

    private static void Case(string name, (string Key, int Count)[] defenders, int towers, bool alert, int guns)
    {
        var sim = Simulation.CreateSandbox(2, 64);
        var hq = sim.Entities.First(e => e.Owner == 0 && e.Kind == EntityKind.Building);
        var towerList = TowerSpots.Take(towers).Select(t => sim.SandboxSpawnBuilding(GameContent.TowerKey, 0, t.X, t.Y)!).ToList();
        var ores = OreSpots.Select(o => sim.SandboxSpawnNode("ore", o.X, o.Y)!).ToList();
        var workers = new List<Entity>();
        for (int i = 0; i < 20; i++) workers.Add(sim.SandboxSpawnUnit(GameContent.WorkerKey, 0, At(7 + i % 5, 6 + i / 5)));
        for (int i = 0; i < workers.Count; i++) sim.Step([Command.Interact(0, [workers[i].Id], ores[i % ores.Count].Id)]);
        SpawnArmy(sim, defenders, 0, 9, 9, 6);
        var wave = SpawnArmy(sim, NormalWave, 1, 38, 38, 8);
        var artillery = SpawnArmy(sim, [("artillery", guns)], 1, 46, 46, 4);
        sim.Step([Command.AttackMove(1, wave.Select(u => u.Id).ToArray(), hq.Position)]);

        bool sounded = false;
        int peakSheltered = 0, fell = -1;
        int workerIds = workers.Count;
        for (int t = 0; t < Minutes * 60 * Second && hq.Alive; t++)
        {
            var orders = new List<Command>();
            if (alert && !sounded && sim.Entities.Any(e => e.Alive && e.Owner == 1 && e.Kind == EntityKind.Unit && BotWithin(e.Position, hq.Position, 18)))
            {
                sounded = true;
                orders.Add(Command.Garrison(0, workers.Where(w => w.Alive).Select(w => w.Id).ToArray()));
            }
            if (t % (2 * Second) == 0)
                foreach (var g in artillery.Where(g => g.Alive && g.Order != OrderKind.Attack))
                {
                    var target = towerList.Where(b => b.Alive).OrderBy(b => FixVec2.DistanceSquared(b.Position, g.Position).Raw).FirstOrDefault() ?? hq;
                    orders.Add(Command.Interact(1, [g.Id], target.Id));
                }
            sim.Step(orders);
            if (t % Second == 0) peakSheltered = System.Math.Max(peakSheltered, sim.Entities.Where(b => b.Alive && b.Owner == 0 && b.Kind == EntityKind.Building).Sum(b => b.Occupants.Count));
            if (!hq.Alive) fell = t / Second;
        }

        int sheltered = sim.Entities.Where(b => b.Alive && b.Owner == 0 && b.Kind == EntityKind.Building).Sum(b => b.Occupants.Count);
        int workersLeft = sim.Entities.Count(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Unit && sim.UnitDef(e).CanGather) + sheltered;
        int defLeft = sim.Entities.Count(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Unit && !sim.UnitDef(e).CanGather);
        // Fighters only: the medics left alone cannot hurt anything.
        int waveLeft = sim.Entities.Count(e => e.Alive && e.Owner == 1 && e.Kind == EntityKind.Unit && sim.UnitDef(e).Damage > 0);
        int towersLeft = towerList.Count(b => b.Alive);
        int defenderTotal = defenders.Sum(d => d.Count);
        int waveTotal = wave.Count(u => sim.UnitDef(u).Damage > 0) + guns;
        // Held: the headquarters stands and what is left of the wave (a few marksmen out of its reach, at most a tenth) no longer threatens it.
        string verdict = !hq.Alive ? "base tombée" : waveLeft * 10 <= waveTotal ? "tenu" : workersLeft < 10 ? "économie détruite" : "assiégé";
        Console.WriteLine($"{name,-50} {(hq.Alive ? hq.Hp : 0),5}/{sim.Content.Buildings["hq"].Hp}  {(fell < 0 ? "-" : $"{fell / 60}m{fell % 60:00}"),5}  {towersLeft}/{towers,-8} {workersLeft,3}/20 ({peakSheltered,2})               {defLeft,3}/{defenderTotal,-6}  {waveLeft,3}/{waveTotal,-21}  {verdict}");
    }

    private static bool BotWithin(FixVec2 a, FixVec2 b, int tiles) => FixVec2.DistanceSquared(a, b) <= Fix.FromInt(tiles * tiles);
}
