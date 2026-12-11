using Kardashev.Bots;
using Kardashev.Bots.Governor;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Headless;

/// <summary>
/// The map governor alone on a seat (lot G of plan-technique-age4.md), against a bot:
///   --governor ground [--foe normal] [--minutes 10] [--seed N] [--size S] [--budget 200] [--trains]
/// Seat 0 plays nothing but the governor of that map (ground, orbit, solar), with the fog simulated by its own sight.
/// --trains keeps one worker queued at its Centre, the way a player keeps training: the population fills up and the
/// governor has to house it. Prints the audit minute by minute, then OK or the promises broken.
/// </summary>
internal static class GovernorMode
{
    public static bool Handles(Dictionary<string, string> opts) => opts.ContainsKey("governor");

    public static int Run(Dictionary<string, string> opts)
    {
        ulong seed = ulong.Parse(opts.GetValueOrDefault("seed", "1"));
        int minutes = int.Parse(opts.GetValueOrDefault("minutes", "10"));
        int size = int.Parse(opts.GetValueOrDefault("size", "96"));
        bool trains = opts.ContainsKey("trains");
        string foeSpec = opts.GetValueOrDefault("foe", "normal");
        var sim = Simulation.Create(MatchRunner.WithBonuses(new MatchSetup
        {
            Seed = seed, MapSize = size, Players = [new(MatchRunner.Nations[0], 0), new(MatchRunner.Nations[1 % MatchRunner.Nations.Length], 1)],
            Scenario = MatchRunner.Scenario, MaxAge = MatchRunner.MaxAge,
        }, ["basic", foeSpec]));
        int theatre = sim.TheatreIndex(opts["governor"] == "true" ? GameContent.GroundTheatre : opts["governor"]);
        if (theatre < 0)
        {
            Console.Error.WriteLine($"--governor {opts["governor"]} : carte inconnue ou absente de cette partie (ground, orbit, solar ; --max-age)");
            return 2;
        }
        var seat = new GovernorSeat(0, theatre);
        seat.Governor.Budget.PerMinute = int.Parse(opts.GetValueOrDefault("budget", GovernorBudget.Default.ToString()));
        var foe = MatchRunner.CreateBot(foeSpec, 1, seed);
        var audit = new GovernorAudit(0, theatre, seat.Governor.Budget.PerMinute);
        var commands = new List<Command>();
        int maxTicks = minutes * 60 * Simulation.TicksPerSecond;
        Console.WriteLine($"gouverneur de « {sim.Theatres[theatre].Def.Name} » seul au siège 0 contre {opts.GetValueOrDefault("foe", "normal")}, budget {seat.Governor.Budget.PerMinute}/min{(trains ? ", un ouvrier toujours en file" : "")}");
        Console.WriteLine(" min  ouvriers  inactifs  pop      Mat.  ordres  envoyés  logements  réparés  rebâtis  inactif max");
        while (!sim.IsOver && sim.Tick < maxTicks)
        {
            commands.Clear();
            var governed = seat.Think(sim);
            audit.Check(sim, governed, seat.Explored.IsExplored);
            commands.AddRange(governed);
            if (trains) KeepTraining(sim, commands);
            commands.AddRange(foe.Think(sim));
            sim.Step(commands);
            audit.Observe(sim);
            if (sim.Tick % (60 * Simulation.TicksPerSecond) == 0) PrintMinute(sim, seat, audit, theatre);
        }
        var broken = new List<string>();
        if (audit.LongestIdleTicks > 20 * Simulation.TicksPerSecond) broken.Add($"un ouvrier inactif {audit.LongestIdleTicks / Simulation.TicksPerSecond} s");
        if (audit.OrdersToBusyUnits > 0) broken.Add($"{audit.OrdersToBusyUnits} ordres à une unité occupée");
        if (audit.OrdersElsewhere > 0) broken.Add($"{audit.OrdersElsewhere} ordres vers une autre carte");
        if (audit.OrdersToUnseen > 0) broken.Add($"{audit.OrdersToUnseen} ordres vers une case jamais vue");
        if (audit.Trains > 0 || audit.WarUnitsTrained > 0) broken.Add("une unité formée");
        if (audit.OverBudget) broken.Add($"budget dépassé ({audit.PeakMinuteSpend} en une minute)");
        Console.WriteLine(broken.Count == 0
            ? $"GOVERNOR OK : {audit.Orders} ordres, inactif au plus {audit.LongestIdleTicks / Simulation.TicksPerSecond} s, pic de dépense {audit.PeakMinuteSpend}/min, {audit.HousesBuilt} logements finis"
            : $"GOVERNOR ÉCHEC : {string.Join(" ; ", broken)}");
        return broken.Count == 0 ? 0 : 1;
    }

    /// <summary>A player's habit: one worker always queued at the anchor of the map, so the population fills up.</summary>
    private static void KeepTraining(Simulation sim, List<Command> commands)
    {
        if (sim.Tick % Simulation.TicksPerSecond != 0) return;
        int worker = sim.Content.Units.IndexOf(GameContent.WorkerKey);
        foreach (var e in sim.Entities)
            if (e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building && e.IsComplete && sim.BuildingDef(e).IsHeadquarters && e.ProductionQueue.Count == 0)
            {
                commands.Add(Command.Train(0, e.Id, worker));
                return;
            }
    }

    private static void PrintMinute(Simulation sim, GovernorSeat seat, GovernorAudit audit, int theatre)
    {
        int workers = 0, idle = 0;
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Kind != EntityKind.Unit || e.Owner != 0 || e.Theatre != theatre || !sim.UnitDef(e).CanGather) continue;
            workers++;
            if (e.Order == OrderKind.Idle) idle++;
        }
        var eco = sim.Players[0].EconomyIn(theatre);
        var t = seat.Governor.Totals;
        Console.WriteLine($"{sim.Tick / Simulation.TicksPerSecond / 60,4}  {workers,8}  {idle,8}  {eco.PopUsed,3}/{eco.PopCap,-3}  {sim.Players[0].Materials.ToIntFloor(),5}  {audit.Orders,6}  " +
                          $"{t[(int)GovernorAction.Gather],7}  {t[(int)GovernorAction.Housing],9}  {t[(int)GovernorAction.Repair],7}  {t[(int)GovernorAction.Rebuild],7}  {audit.LongestIdleTicks / Simulation.TicksPerSecond,8} s");
    }
}
