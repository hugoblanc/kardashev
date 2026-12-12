using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Client.Game;

/// <summary>
/// Workers repair vehicles (M13, Simulation.MachineRepair.cs): a worker selected over a damaged tank shows « Réparer » and
/// its price at the pointer, a right click sends it to work, and the tank gets its hit points back. Runs on the bench of
/// the nation checks (a sandbox start: SandboxWound). Capture reparer-vehicule.
/// </summary>
public sealed partial class SelfTest
{
    private async Task MachineRepairOnScreen()
    {
        int me = MatchScene.LocalPlayer;
        var hq = Own(e => e.Kind == EntityKind.Building && Sim.BuildingDef(e).IsHeadquarters).First();
        var worker = Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanBuild).First();
        var spot = OpenGround(hq, 1);
        var tank = Sim.SandboxSpawnUnit("tank", me, FixVec2.TileCenter(spot.X, spot.Y));
        Sim.SandboxWound(tank, Sim.MaxHp(tank) * 4 / 10);
        In.Select(new[] { worker.Id });
        In.CenterOnSelection();
        await UntilShown(tank, "réparation : blindé affiché");
        Move(await ScreenNow(tank));
        Check(await Until(() => In.HoverHint is { } h && h.StartsWith(PlayerInput.RepairHint + " : ") && h.Contains("matériaux"), 30),
              $"ouvrier sélectionné, survol d'un blindé endommagé : « Réparer » et son prix au curseur ({In.HoverHint}, {Picked()})");
        Save(Shot("reparer-vehicule"));
        int before = tank.Hp;
        RightClick(await ScreenNow(tank));
        await Ticks(3);
        Check(worker.Order == OrderKind.Repair && worker.TargetId == tank.Id, $"clic droit de l'ouvrier sur le blindé : il le répare ({worker.Order})");
        await Ticks(5 * Kardashev.Sim.Simulation.TicksPerSecond);
        Check(tank.Hp > before, $"le blindé reprend des points de vie ({before} puis {tank.Hp})");
        Move(new Vector2(700, 300));
        Key(Godot.Key.Escape);
        await Frames(2);
    }
}
