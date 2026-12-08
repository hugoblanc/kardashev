using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Client.Game;

/// <summary>
/// The war in orbit in the client (lot 6b): the Torpilleur at the Dock, the defence platform in the Cargo's menu, a
/// ship shot down that leaves a debris field drawn on the board and the minimap, and a Constellation that shows a
/// sector of the Earth. Runs on the sandbox orbit of the theatre test, after OrbitContent.
/// </summary>
public partial class SelfTest
{
    private async Task OrbitWar(int orbit)
    {
        string[] keys = [GameContent.TorpedoKey, GameContent.DefensePlatformKey];
        Check(keys.All(k => Kardashev.Client.Render.Models.ModelRegistry.Find(k) != null), "orbite : un modèle pour le Torpilleur et la Plateforme de défense");

        var dock = Own(e => e.Theatre == orbit && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.OrbitalDockKey).First();
        In.Select([dock.Id]);
        await Frames(2);
        Check(Slot(CommandGrid.SlotOf[GameContent.TorpedoKey]) != null, "orbite : le Dock propose le Torpilleur");
        var cargo = Own(e => e.Theatre == orbit && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.CargoKey).First();
        In.Select([cargo.Id]);
        await Frames(2);
        Check(Slot(CommandGrid.SlotOf[GameContent.DefensePlatformKey]) != null, "orbite : le Cargo propose la Plateforme de défense");
        In.Select([]);

        // An enemy Frégate among three of our Torpilleurs, beside our Dock: it is shot down and leaves debris.
        var at = new FixVec2(dock.Position.X + Fix.FromInt(14), dock.Position.Y + Fix.FromInt(2));
        var foe = Sim.SandboxSpawnUnit(GameContent.FrigateKey, 1, at, orbit);
        for (int i = 0; i < 3; i++)
            Sim.SandboxSpawnUnit(GameContent.TorpedoKey, MatchScene.LocalPlayer, new FixVec2(at.X - Fix.FromInt(5), at.Y + Fix.FromInt(2 * i - 2)), orbit);
        _match.Camera.LookAtPoint(SimBridge.ToWorld(at));
        await Until(() => !foe.Alive, 1200, "la Frégate ennemie abattue");
        await Frames(20);
        int counter = Sim.DebrisCounter(orbit);
        Check(Sim.Debris.Any(d => d.Theatre == orbit) && counter > 0, $"orbite : la Frégate abattue laisse un champ de débris (compteur {counter})");
        Check(_match.World.Debris is { Shown: > 0 }, "orbite : le champ de débris est dessiné sur la carte");
        Save(Shot("orbite-debris"));

        // A Constellation of ours: the Earth's fog opens on its sector, far from anything we have there.
        Sim.SandboxSpawnUnit(GameContent.ConstellationKey, MatchScene.LocalPlayer, new FixVec2(dock.Position.X - Fix.FromInt(6), dock.Position.Y), orbit);
        await Ticks(Kardashev.Sim.Simulation.TicksPerSecond);
        var sector = Sim.ConstellationSectors(MatchScene.LocalPlayer).FirstOrDefault();
        var earthFog = _match.Views.Views[Kardashev.Sim.Simulation.Ground].Fog;
        int cx = sector.X + sector.Width / 2, cy = sector.Y + sector.Height / 2;
        await Until(() => earthFog.IsVisible(cx, cy), 120, "la Terre vue par la Constellation");
        Check(sector.Width > 0 && earthFog.IsVisible(sector.X, sector.Y) && earthFog.IsVisible(cx, cy),
              $"orbite : la Constellation montre un sixième de la Terre ({sector.X},{sector.Y} {sector.Width}x{sector.Height})");
    }
}
