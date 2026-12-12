using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The neutral objectives of the Earth (M18): hidden until explored, taken by armed units alone in the ring (good news, ring
/// and flag in our colour, its sight), the card under the pointer, then an enemy that takes it back (alert, ping, the click
/// leads there). Captures objectif-pris and objectif-perdu.
/// </summary>
public sealed partial class SelfTest
{
    private async Task ObjectiveChecks()
    {
        try { await Objectives(); }
        catch (System.Exception e) { Check(false, $"objectifs neutres : exception {e.GetType().Name} : {e.Message}"); }
        finally { if (_match.Options.Bench) await Restart(_match.Options with { Bench = false }); }
    }

    private async Task Objectives()
    {
        await Restart(_match.Options with { Bench = true });
        int me = MatchScene.LocalPlayer;
        var view = _match.World.Objectives;
        Check(view != null && Sim.Objectives.Count >= 2 && Hud.Objectives != null,
              $"objectifs neutres : {Sim.Objectives.Count} sur la carte, dessinés et commentés ({view != null}, {Hud.Objectives != null})");
        if (view == null || Hud.Objectives == null) return;
        Check(Sim.Objectives.Any(o => !view.SeenOf(o.Index).Explored),
              "un objectif jamais exploré n'est ni dessiné ni sur la mini-carte (il dirait la carte)");

        var hq = Own(e => e.Kind == EntityKind.Building).First();
        var target = Sim.Objectives.OrderBy(o => (o.Centre - hq.Position).LengthSquared().Raw).First();
        var def = Sim.ObjectiveDef(target);
        var at = SimBridge.ToWorld(target.Centre);
        var soldiers = Enumerable.Range(0, 4).Select(i => Sim.SandboxSpawnUnit("infantry", me,
            target.Centre + new Kardashev.Sim.Math.FixVec2(Kardashev.Sim.Math.Fix.FromInt(i - 2), Kardashev.Sim.Math.Fix.Zero))).ToList();
        In.Select([]);
        _match.Camera.LookAtPoint(at + new Vector3(0, 0, 3));
        _match.Driver.Speed = 20;
        await Until(() => target.Holder == me, 900, $"{def.Name} pris par nos fantassins");
        _match.Driver.Speed = 1;
        await Frames(10);
        var seen = view.SeenOf(target.Index);
        Check(seen.Explored && seen.Holder == me, $"{def.Name} : à nous, anneau et drapeau à nos couleurs (tenu par {seen.Holder})");
        Check(Message($"{def.Name} p") != null || Message($"{def.Name} fouillé") != null, $"{def.Name} pris : message de bonne nouvelle");
        if (def.SightTiles > 0)
            Check(_match.World.Fog.IsVisible(target.TileX + def.SightTiles - 1, target.TileY),
                  $"{def.Name} tenu : nous voyons à {def.SightTiles} cases autour");

        // The card under the pointer: what it is, who holds it, what it yields.
        Move(_match.Camera.Camera.UnprojectPosition(at + new Vector3(2.5f, 0, 1.5f)));
        await Frames(4);
        Check(Hud.Objectives.Hovered == target.Index, $"survol du cercle : la fiche de l'objectif s'affiche ({Hud.Objectives.Hovered})");
        await Frames(10);
        Save(Shot("objectif-pris"));

        // An enemy takes it back: the alert at the start of the capture, then at its loss, and a click leads there.
        Submit(Command.Delete(me, soldiers.Where(s => s.Alive).Select(s => s.Id).ToArray()));
        int foe = Sim.Players.First(p => Sim.AreEnemies(me, p.Index)).Index;
        for (int i = 0; i < 4; i++)
            Sim.SandboxSpawnUnit("infantry", foe, target.Centre + new Kardashev.Sim.Math.FixVec2(Kardashev.Sim.Math.Fix.Zero, Kardashev.Sim.Math.Fix.FromInt(i - 2)));
        await Until(() => Message("ennemi l") != null, 300, "objectif attaqué : l'alerte");
        Check(Message("ennemi l") != null && Hud.MinimapControl.ActivePings > 0, "objectif attaqué : alerte et signal sur la mini-carte");
        _match.Driver.Speed = 8;
        await Until(() => target.Progress * 3 >= def.CaptureSeconds, 600, "l'ennemi avance dans sa prise");
        _match.Driver.Speed = 1;
        await Frames(10);
        Save(Shot("objectif-prise-ennemie"));
        _match.Camera.LookAtPoint(SimBridge.ToWorld(hq.Position));
        _match.Driver.Speed = 20;
        await Until(() => target.Holder == foe, 900, $"{def.Name} repris par l'ennemi");
        _match.Driver.Speed = 1;
        await Frames(5);
        var lost = Message("aux mains de l'ennemi");
        Check(lost != null && view.SeenOf(target.Index).Holder == foe, $"{def.Name} perdu : alerte, et son anneau passe à l'ennemi");
        if (lost != null)
        {
            Click(lost.GetGlobalRect().GetCenter());
            await Frames(20);
            var focus = _match.Camera.Focus;
            Check(new Vector2(focus.X - at.X, focus.Z - at.Z).Length() < 8f, $"clic sur l'alerte : la caméra va à l'objectif ({focus} vers {at})");
        }
        Move(new Vector2(1500, 520));
        await Frames(10);
        Save(Shot("objectif-perdu"));

        // The other kinds, free, as a scout finds them: one capture each.
        foreach (var kind in new[] { ObjectiveKind.Relay, ObjectiveKind.Depot })
        {
            if (Sim.Objectives.Where(o => o.Kind == kind).OrderBy(o => (o.Centre - hq.Position).LengthSquared().Raw).FirstOrDefault() is not { } other) continue;
            var scout = Sim.SandboxSpawnUnit(GameContent.WorkerKey, me, other.Centre + new Kardashev.Sim.Math.FixVec2(Kardashev.Sim.Math.Fix.FromInt(5), Kardashev.Sim.Math.Fix.Zero));
            _match.Camera.LookAtPoint(SimBridge.ToWorld(other.Centre) + new Vector3(0, 0, 3));
            await Frames(30);
            Check(view.SeenOf(other.Index).Explored && view.SeenOf(other.Index).Holder < 0, $"{Sim.ObjectiveDef(other).Name} : vu, libre");
            Save(Shot($"objectif-{Sim.ObjectiveDef(other).Key}"));
            Submit(Command.Delete(me, [scout.Id]));
        }
    }
}
