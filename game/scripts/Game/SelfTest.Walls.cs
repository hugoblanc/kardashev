using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Render.Models;
using Kardashev.Client.Ui;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Murs et portes (M2): the Mur and the Porte on a worker's « Défense » page with their tooltips, a wall line drawn with
/// the mouse (its preview, then the sites the workers share), a gate laid on it, then the gate that opens before one of
/// our units and shuts behind it, on screen.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Walls(Entity hq)
    {
        var map = Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map;
        var workers = Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanBuild).Take(3).Select(e => e.Id).ToArray();
        if (workers.Length == 0) { Check(false, "murs : aucun ouvrier"); return; }
        In.Select(workers);
        await Frames(4);
        int pageSlot = CommandGrid.Slots - 1, wallSlot = CommandGrid.SlotOf[GameContent.WallKey], gateSlot = CommandGrid.SlotOf[GameContent.GateKey];
        Key(CommandGrid.PhysicalKeys[pageSlot]);
        await Frames(3);
        var wallButton = Slot(wallSlot);
        var gateButton = Slot(gateSlot);
        Check(wallButton != null && wallButton.CurrentTooltip.StartsWith("Mur") && wallButton.CurrentTooltip.Contains("Glissez") && wallButton.CurrentTooltip.Contains("artillerie"),
              $"page Défense : le Mur en {CommandGrid.Label(wallSlot)}, tracé en glissant, fragile face à l'artillerie");
        Check(gateButton != null && gateButton.CurrentTooltip.StartsWith("Porte") && gateButton.CurrentTooltip.Contains("alliés") && gateButton.CurrentTooltip.Contains("glisser"),
              $"page Défense : la Porte en {CommandGrid.Label(gateSlot)}, ouverte aux siens, un ennemi peut s'y glisser");

        // A straight line of seven tiles in the open, the camera above it.
        var (x0, y) = WallSpot(hq);
        int x1 = x0 + 6;
        await Frames(6);
        Key(CommandGrid.PhysicalKeys[wallSlot]);
        await Frames(2);
        Check(In.Mode == InputMode.Build && In.BuildDef == Sim.Content.Buildings[GameContent.WallKey].Index, "touche du Mur : mode construction du Mur");
        var from = Ground(x0 + 0.5f, y + 0.5f);
        var to = Ground(x1 + 0.5f, y + 0.5f);
        Press(from);
        await Frames(2);
        Move(to);
        await Frames(3);
        int shown = _match.World.WallLineShown;
        Check(shown == 7, $"tracé du mur : sept cases prévisualisées ({shown})");
        Save(Shot("mur-trace"));
        Release(to);
        await Ticks(2);
        var sites = Own(e => e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.WallKey && e.TileY == y && e.TileX >= x0 && e.TileX <= x1).ToList();
        Check(sites.Count == 7 && In.Mode == InputMode.Normal, $"mur relâché : sept chantiers posés ({sites.Count}), retour au mode normal");
        int busy = workers.Count(id => Sim.Get(id) is { Order: OrderKind.Build });
        Check(busy >= 2, $"mur : les ouvriers choisis se partagent la ligne ({busy} au travail)");

        // A gate in the middle, then the line finished fast.
        var gate = Sim.Content.Buildings[GameContent.GateKey];
        _match.Driver.Submit(Command.Build(MatchScene.LocalPlayer, workers, gate.Index, x0 + 3, y).AsQueued());
        _match.Driver.Speed = 20;
        await Until(() => Own(e => e.Kind == EntityKind.Building && e.IsComplete && Sim.IsFortification(e) && e.TileY == y && e.TileX >= x0 && e.TileX <= x1).Count() == 7, 4000, "mur et porte bâtis");
        _match.Driver.Speed = 1;
        var gateEntity = Own(e => e.Kind == EntityKind.Building && Sim.IsGate(e) && e.TileX == x0 + 3 && e.TileY == y).FirstOrDefault();
        Check(gateEntity is { IsComplete: true }, "porte bâtie au milieu du mur, à la place d'un tronçon");
        if (gateEntity == null) return;
        await Frames(4);
        var wallVisual = _match.World.Visuals.TryGetValue(sites.First(s => s.Alive && s.TileX == x0 + 1).Id, out var wv) ? wv : null;
        Check(wallVisual != null && wallVisual.Root.Visible, "mur bâti : affiché");
        In.Select([]);
        Save(Shot("mur-porte-fermee"));

        // One of ours walks through: the gate opens before it, on screen, and shuts once it is past.
        var walker = Sim.Get(workers[0]);
        if (walker == null) return;
        _match.Driver.Submit(Command.Move(MatchScene.LocalPlayer, [walker.Id], Kardashev.Sim.Math.FixVec2.TileCenter(x0 + 3, y - 3)));
        await Until(() => walker.Position.Y.ToIntFloor() == y - 3 && walker.Order == OrderKind.Idle, 1500, "ouvrier devant la porte");
        // It may have come through the gate: the gate holds a second behind it, then the leaves swing shut.
        await Until(() => !Sim.IsGateOpen(gateEntity), 300, "porte refermée derrière l'ouvrier qui arrive");
        await Frames(40);
        var model = _match.World.Visuals.TryGetValue(gateEntity.Id, out var gv) ? gv.Model as GateModel : null;
        Check(!Sim.IsGateOpen(gateEntity) && model is { Openness: < 0.05f }, "porte : fermée quand personne ne passe");
        _match.Driver.Submit(Command.Move(MatchScene.LocalPlayer, [walker.Id], Kardashev.Sim.Math.FixVec2.TileCenter(x0 + 3, y + 3)));
        await Until(() => Sim.IsGateOpen(gateEntity), 600, "porte ouverte devant un ouvrier");
        await Frames(30);
        Check(Sim.IsGateOpen(gateEntity) && model != null && model.Openness > 0.5f, $"porte : s'ouvre d'elle-même devant notre ouvrier (battants {model?.Openness:0.00})");
        Save(Shot("mur-porte-ouverte"));
        await Until(() => walker.Position.Y.ToIntFloor() > y + 1 && !Sim.IsGateOpen(gateEntity), 1500, "porte refermée derrière l'ouvrier");
        await Frames(40);
        Check(walker.Position.Y.ToIntFloor() > y && !Sim.IsGateOpen(gateEntity) && model != null && model.Openness < 0.05f, $"porte : l'ouvrier passe, elle se referme derrière lui (battants {model?.Openness:0.00})");
    }

    /// <summary>
    /// The west end of a free, explored seven-tile row near the HQ, the camera centred on it, both ends clear of the
    /// interface (the camera stops at the map's edge, so a row near it may fall under the bottom panel).
    /// </summary>
    private (int X, int Y) WallSpot(Entity hq)
    {
        var map = Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map;
        var view = GetViewport().GetVisibleRect().Size;
        float top = 80, bottom = view.Y - Hud.BottomHeight - 40;
        bool Clear(Vector2 p) => p.X > 120 && p.X < view.X - 120 && p.Y > top && p.Y < bottom;
        (int, int)? fallback = null;
        for (int r = 4; r < 24; r++)
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) != r) continue;
                    int x = hq.TileX + dx, y = hq.TileY + dy;
                    if (!map.CanPlace(x - 1, y - 4, 9) || !_match.World.Fog.IsExplored(x, y) || !_match.World.Fog.IsExplored(x + 6, y)) continue;
                    fallback ??= (x, y);
                    _match.Camera.LookAtPoint(new Vector3(x + 3.5f, 0, y + 0.5f));
                    if (Clear(Ground(x + 0.5f, y + 0.5f)) && Clear(Ground(x + 6.5f, y + 0.5f)) && Clear(Ground(x + 3.5f, y - 3f)) && Clear(Ground(x + 3.5f, y + 4f)))
                        return (x, y);
                }
        Check(false, "murs : aucune rangée libre à l'écran");
        var (fx, fy) = fallback ?? (hq.TileX + 8, hq.TileY + 8);
        _match.Camera.LookAtPoint(new Vector3(fx + 3.5f, 0, fy + 0.5f));
        return (fx, fy);
    }
}
