using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client.Game;

/// <summary>
/// The victories of the galaxy in the real client (lot 6c of plan-technique-age4.md), on the "galaxie" start: the
/// Replicator's Cerveau en couches button greyed under three stars, its rules in the tooltip; holding the Type III
/// threshold shows our banner waiting for the enemy's grace, and the guide says to keep the stars; past the grace the
/// countdown runs; an enemy's complete Cerveau then gets its red banner and its alert; at the end, the end screen says the
/// civilisation reached type III. The stars are held by Collectors spawned in the sandbox, the bots not playing the galaxy
/// yet (lot 7b). Captures age4-type3-attente, age4-decomptes and age4-fin-type3.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Age4Victory()
    {
        try { await Age4VictoryStaged(); }
        // The sections after this one restart from these options: none of them may keep the Sandbox helpers.
        finally { if (_match.Options.Bench) await Restart(_match.Options with { Bench = false }); }
    }

    private async Task Age4VictoryStaged()
    {
        // A real galaxy (scenario « galaxie »), staged with the Sandbox helpers: the bots do not play it before lot 7b.
        await Restart(_match.Options with { Theatre = MatchScene.GalaxySandbox, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key, Bench = true });
        int galaxy = Sim.TheatreIndex(GameContent.GalaxyTheatre), me = MatchScene.LocalPlayer;
        int foe = Sim.Players.First(p => Sim.AreEnemies(me, p.Index)).Index;
        await ShowMap(galaxy);
        var replicator = Own(e => e.Theatre == galaxy && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.ReplicatorKey).FirstOrDefault();
        if (replicator == null) { Check(false, "victoires de la galaxie : un Réplicateur"); return; }
        In.Select([replicator.Id]);
        await Frames(6);
        int slot = CommandGrid.SlotOf[GameContent.LayeredBrainKey];
        var button = Slot(slot);
        Check(button != null && button.Blocker?.Invoke() == "3 étoiles tenues requises (0/3)" && button.CurrentTooltip.Contains("Cerveau en couches")
              && button.CurrentTooltip.Contains("Voie du Choeur") && button.CurrentTooltip.Contains("transcendance"),
              $"Réplicateur : Cerveau en couches en {CommandGrid.Label(slot)}, grisé sans 3 étoiles, ses règles en infobulle ({button?.Blocker?.Invoke()})");

        int threshold = Sim.TypeIIIThreshold;
        HoldStarsHere(galaxy, me, threshold);
        await Ticks(Kardashev.Sim.Simulation.TicksPerSecond + 2);
        await Frames(6);
        string banner = Hud.TypeIIIBannerText(me);
        Check(Me.TypeIIIActive && Sim.TypeIIIWaiting(me) && banner.StartsWith("Type III atteint") && banner.Contains($"{threshold}/{threshold}"),
              $"seuil du type III tenu ({Sim.StarsHeld(me)}/{threshold}) : la bannière attend la grâce de l'adversaire ({banner})");
        Check(Hud.GuideShown is { } keep && keep.Text.StartsWith($"Gardez vos {threshold} étoiles"), $"le guide dit de garder les étoiles ({Hud.GuideShown?.Text})");
        string unblocked = Slot(slot)?.Blocker?.Invoke() ?? "";
        Check(!unblocked.Contains("étoiles tenues requises"), $"avec les étoiles, le Cerveau en couches n'attend plus les étoiles ({unblocked})");
        LayoutCheck("bannière du type III en attente");
        Save(Shot("age4-type3-attente"));

        _match.Driver.Speed = 30;
        await Until(() => !Sim.TypeIIIWaiting(me), 6000, "fin de la grâce de l'adversaire");
        _match.Driver.Speed = 1;
        // The enemy lays its Cerveau en couches in the disk of one of its stars out of its start zone, once our countdown
        // runs: ours ends first.
        var held = HoldStarsHere(galaxy, foe, Sim.Content.LayeredBrainStars + 1).Select(c => StarOf(galaxy, c));
        int wonder = held.FirstOrDefault(i => Sim.Theatres[galaxy].Stars[i].Seat < 0, -1);
        var brainSpot = wonder < 0 ? (X: -1, Y: -1) : Spots(galaxy, foe, wonder, GameContent.LayeredBrainKey).FirstOrDefault((X: -1, Y: -1));
        Check(brainSpot.X >= 0, $"l'adversaire a une étoile hors de sa zone de départ où bâtir le Cerveau ({wonder})");
        var brain = Sim.SandboxSpawnBuilding(GameContent.LayeredBrainKey, foe, brainSpot.X, brainSpot.Y, galaxy);
        await Until(() => Sim.Players[foe].LayeredBrainActive, 200, "Cerveau en couches adverse achevé");
        await Frames(10);
        string ours = Hud.TypeIIIBannerText(me), theirs = Hud.LayeredBrainBannerText(foe);
        Check(brain != null && ours.StartsWith("Type III :") && ours.Contains("victoire dans") && theirs.StartsWith("ALERTE : le Cerveau en couches de l'adversaire")
              && Message("Cerveau en couches de l'adversaire") != null,
              $"deux décomptes : le nôtre court, le Cerveau adverse a sa bannière rouge et son alerte ({ours} / {theirs})");
        Check(Hud.GuideShown is { } stop && stop.Text.StartsWith("Détruisez le Cerveau en couches"), $"le guide mène au Cerveau adverse ({Hud.GuideShown?.Text})");
        LayoutCheck("deux décomptes de la galaxie");
        Save(Shot("age4-decomptes"));

        _match.Driver.Speed = 30;
        await Until(() => _match.EndScreen != null, 6000, "victoire du type III");
        _match.Driver.Speed = 1;
        await Frames(10);
        var end = _match.EndScreen;
        string text = $"Vous avez tenu {Sim.StarsHeld(me)} étoiles sur {Sim.GalaxyStars} du bras galactique : votre civilisation passe au type III.";
        Check(Sim.IsOver && Sim.Victory == Kardashev.Sim.VictoryKind.TypeIII && Sim.WinningTeam == Me.Team && end != null
              && FindControl(end, c => c is Godot.Label l && l.Text == text) != null,
              $"victoire du type III : l'écran de fin le dit ({Sim.Victory})");
        Save(Shot("age4-fin-type3"));
    }

    /// <summary>
    /// Complete Collectors of this player in <paramref name="count"/> more stars it may build in, its own first; returns them.
    /// A Collector counts only if its star is then held by the team: two disks may overlap, and a spot of one star may lie
    /// in a star already held.
    /// </summary>
    private List<Entity> HoldStarsHere(int galaxy, int player, int count)
    {
        var stars = Sim.Theatres[galaxy].Stars;
        var citadel = Sim.Entities.First(e => e.Alive && e.Owner == player && e.Theatre == galaxy && e.DefIndex == Sim.Content.Buildings.IndexOf(GameContent.CitadelKey)).Position;
        var free = Enumerable.Range(0, stars.Count).Where(i => Sim.StarHolders(galaxy)[i] == Kardashev.Sim.Simulation.NoHolder)
            .OrderBy(i => stars[i].Seat != player).ThenBy(i => Kardashev.Sim.Math.FixVec2.DistanceSquared(stars[i].Centre, citadel).Raw);
        var raised = new List<Entity>();
        int team = Sim.Players[player].Team;
        foreach (int star in free)
        {
            if (raised.Count == count) break;
            if (Sim.StarHolders(galaxy)[star] != Kardashev.Sim.Simulation.NoHolder) continue;
            var spot = Spots(galaxy, player, star, GameContent.StellarCollectorKey)
                .Where(s => StarOfTile(galaxy, s.X, s.Y) == star).FirstOrDefault((X: -1, Y: -1));
            if (spot.X >= 0 && Sim.SandboxSpawnBuilding(GameContent.StellarCollectorKey, player, spot.X, spot.Y, galaxy) is { } c
                && Sim.StarHolders(galaxy)[star] == team) raised.Add(c);
        }
        Check(raised.Count == count, $"{count} étoiles tenues par le joueur {player} ({raised.Count})");
        return raised;
    }

    /// <summary>Tiles where this player may raise this building in the disk of this star.</summary>
    private IEnumerable<(int X, int Y)> Spots(int galaxy, int player, int star, string key)
    {
        var s = Sim.Theatres[galaxy].Stars[star];
        int def = Sim.Content.Buildings.IndexOf(key), cx = s.Centre.X.ToIntFloor(), cy = s.Centre.Y.ToIntFloor();
        for (int y = cy - s.Outer - 3; y <= cy + s.Outer + 3; y++)
            for (int x = cx - s.Outer - 3; x <= cx + s.Outer + 3; x++)
                if (Sim.CanBuildAt(player, galaxy, def, x, y)) yield return (x, y);
    }

    private int StarOf(int galaxy, Entity building)
    {
        var stars = Sim.Theatres[galaxy].Stars;
        return Enumerable.Range(0, stars.Count).OrderBy(i => Kardashev.Sim.Math.FixVec2.DistanceSquared(stars[i].Centre, building.Position).Raw).First();
    }

    private int StarOfTile(int galaxy, int x, int y)
    {
        var stars = Sim.Theatres[galaxy].Stars;
        var at = Kardashev.Sim.Math.FixVec2.TileCenter(x, y);
        return Enumerable.Range(0, stars.Count).OrderBy(i => Kardashev.Sim.Math.FixVec2.DistanceSquared(stars[i].Centre, at).Raw).First();
    }
}
