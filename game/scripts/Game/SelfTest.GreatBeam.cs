using System.Linq;
using System.Threading.Tasks;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.World;

namespace Kardashev.Client.Game;

/// <summary>
/// The Grand Faisceau in the client (lot 6c of plan-technique-age3.md), at the end of the --theatre solar sandbox: with
/// 20 Segments standing, the Essaim's button lays it on our slot; the guide follows its site, then its countdown; losing
/// the orbit stops the countdown and the banner says what resumes it, the Return shuttle brings the orbit back and it
/// resumes; at the end the end screen says the probe left. Before that, the wait for the enemies (lot 0 of
/// plan-technique-age4.md): an enemy's complete Grand Faisceau waits for our arrival, ours for an enemy who has not come,
/// then for one who just arrived. Captures age3-grand-faisceau-adverse-attente, -chantier, -attente, -decompte, -arrete
/// and age3-fin-grand-faisceau.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Age3GreatBeam(int solar)
    {
        int me = MatchScene.LocalPlayer;
        int orbit = Sim.TheatreIndex(GameContent.OrbitTheatre);
        Sim.SandboxCompletePetal(me);
        RaiseSegments(solar, me, Sim.Content.GreatBeamSegments);
        var def = Sim.Content.Buildings[GameContent.GreatBeamKey];
        // A margin of Flux: the Substrat of the economy check above burns some every tick.
        Sim.SandboxGive(me, Sim.BuildingCost(me, def));
        Sim.SandboxGive(me, new Cost(0, 0, 0, Flux: 500));
        await Ticks(2);
        await EnemyBeamWaiting(solar, me);

        var swarms = Own(e => e.Theatre == solar && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.ConstructionSwarmKey).Select(e => e.Id).ToArray();
        In.Select(swarms);
        await Frames(4);
        int slot = CommandGrid.SlotOf[GameContent.GreatBeamKey];
        var button = Slot(slot);
        Check(button != null && !button.Disabled && button.CurrentTooltip.Contains("Grand Faisceau") && button.CurrentTooltip.Contains("(20/20)") && button.CurrentTooltip.Contains("Voie de l'Arche"),
              $"Essaim : Grand Faisceau en {CommandGrid.Label(slot)}, actif avec 20 Segments, voie et décompte en infobulle ({swarms.Length} Essaims, {button?.Disabled}, {button?.CurrentTooltip.Replace("\n", " / ")}, {Sim.GreatBeamBlocker(me)})");
        Key(CommandGrid.PhysicalKeys[slot]);
        await Frames(2);
        Check(In.Mode == InputMode.Build && In.BuildDef == def.Index, $"touche du Grand Faisceau : son empreinte à poser ({In.Mode})");
        // Anywhere in the capture disk (lot E1): on our side of the Sun, where the camera looks.
        var site = CaptureSpot(solar, me, GameContent.GreatBeamKey);
        float centre = def.Size / 2f;
        _match.Camera.JumpTo(new Godot.Vector3(site.X + centre, 0, site.Y + centre));
        await Frames(5);
        var at = Ground(site.X + centre, site.Y + centre);
        Move(at);
        await Frames(5);
        Click(at);
        await Until(() => Sim.FindGreatBeam(me) != null, 120, "clic dans le disque de captage : chantier posé");
        var beam = Sim.FindGreatBeam(me);
        Check(beam != null && System.Math.Abs(beam.TileX - site.X) <= 1 && System.Math.Abs(beam.TileY - site.Y) <= 1 && swarms.All(id => Sim.Get(id)?.Order == OrderKind.Build),
              $"clic dans le disque de captage : les Essaims partent bâtir le Grand Faisceau là où on l'a posé ({beam?.TileX},{beam?.TileY} pour {site.X},{site.Y})");
        if (beam == null) return;

        _match.Driver.Speed = 10;
        await Until(() => beam.BuildProgress.ToIntFloor() * 3 > def.BuildTicks, 3000, "Grand Faisceau au tiers");
        _match.Driver.Speed = 1;
        await Frames(5);
        Check(Hud.GuideShown?.Text.StartsWith("Grand Faisceau en construction") == true, $"guide : le chantier du Grand Faisceau ({Hud.GuideShown?.Text})");
        In.Select([beam.Id]);
        _match.Camera.JumpTo(SimBridge.ToWorld(beam.Position));
        await Frames(20);
        LayoutCheck("Grand Faisceau en chantier");
        Save(Shot("age3-grand-faisceau-chantier"));

        // Lot 0: the enemy has not come to the system yet, so the countdown will wait for it.
        int foe = Sim.Players.First(p => Sim.AreEnemies(me, p.Index)).Index;
        Sim.SandboxSetArrival(foe, solar, -1);
        _match.Driver.Speed = 30;
        await Until(() => Me.GreatBeamActive, 6000, "Grand Faisceau achevé");
        _match.Driver.Speed = 1;
        await Frames(10);
        string waiting = Hud.GreatBeamBannerText(me);
        Check(Sim.GreatBeamWaiting(me) && waiting.Contains("décompte 8 min après l'arrivée adverse dans le système, au plus tard")
              && Hud.GuideShown?.Text.StartsWith("Défendez votre Grand Faisceau : décompte dans") == true,
              $"Grand Faisceau achevé, adversaire absent du système : le bandeau dit quand le décompte démarrera ({waiting} / {Hud.GuideShown?.Text})");
        LayoutCheck("Grand Faisceau en attente");
        Save(Shot("age3-grand-faisceau-attente"));
        Sim.SandboxSetArrival(foe, solar, Sim.Tick);
        await Frames(5);
        Check((Hud.GreatBeamBannerText(me).Contains("démarre dans 8:00") || Hud.GreatBeamBannerText(me).Contains("démarre dans 7:59")) && Hud.GreatBeamBannerText(me).Contains("s'installe"),
              $"l'adversaire arrive : 8 minutes de délai pour s'installer ({Hud.GreatBeamBannerText(me)})");
        _match.Driver.Speed = 30;
        await Until(() => !Sim.GreatBeamWaiting(me), 3000, "fin du délai laissé à l'adversaire");
        _match.Driver.Speed = 1;
        await Frames(10);
        Check(Message("Décompte du Grand Faisceau lancé") != null, "fin du délai : un message dit que le décompte est lancé");
        Check(Hud.GreatBeamBannersShown.Contains(me) && Hud.GreatBeamBannerText(me).Contains("victoire") && Hud.GuideShown?.Text.StartsWith("Défendez votre Grand Faisceau") == true,
              $"Grand Faisceau achevé : décompte en haut, le guide dit de le défendre ({Hud.GuideShown?.Text})");
        LayoutCheck("Grand Faisceau en décompte");
        Save(Shot("age3-grand-faisceau-decompte"));

        // The orbit lost: the countdown stops, the banner says what resumes it; the Return shuttle brings the orbit back.
        var dock = Own(e => e.Theatre == orbit && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.OrbitalDockKey).First();
        Submit(Kardashev.Sim.Commands.Command.Delete(me, [dock.Id]));
        await Until(() => Sim.GreatBeamSuspended(me), 120, "orbite perdue : décompte arrêté");
        await Frames(10);
        Check(Hud.GreatBeamBannerText(me).Contains("arrêté") && Hud.GreatBeamBannerText(me).Contains("Reprenez l'orbite"),
              $"orbite perdue : la bannière dit que le décompte est arrêté et quoi reprendre ({Hud.GreatBeamBannerText(me)})");
        Save(Shot("age3-grand-faisceau-arrete"));
        var forge = Own(e => e.Theatre == solar && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.StellarForgeKey).First();
        var shuttle = Sim.Content.Units[GameContent.ReturnShuttleKey];
        Sim.SandboxGive(me, Sim.UnitCost(me, shuttle));
        Submit(Kardashev.Sim.Commands.Command.Train(me, forge.Id, shuttle.Index));
        _match.Driver.Speed = 30;
        await Until(() => Me.InTheatre(orbit), 3000, "Navette de retour : l'orbite reprise");
        _match.Driver.Speed = 1;
        await Frames(5);
        Check(!Sim.GreatBeamSuspended(me) && Hud.GreatBeamBannerText(me).Contains("victoire"), "orbite reprise : le décompte repart");

        _match.Driver.Speed = 30;
        await Until(() => _match.EndScreen != null, 12000, "victoire par le Grand Faisceau");
        _match.Driver.Speed = 1;
        await Frames(10);
        var end = _match.EndScreen;
        Check(Sim.IsOver && Sim.Victory == Kardashev.Sim.VictoryKind.GreatBeam && Sim.WinningTeam == Me.Team && end != null
              && FindControl(end, c => c is Godot.Label l && l.Text == "Votre Grand Faisceau a tenu : la première sonde part vers une autre étoile.") != null,
              "victoire par le Grand Faisceau : l'écran de fin dit que la sonde part");
        Save(Shot("age3-fin-grand-faisceau"));
    }

    /// <summary>
    /// An enemy's Grand Faisceau completes while we have not reached the system (lot 0): red banner, alert and guide say
    /// its countdown starts 8 minutes after our arrival, 10 minutes at the latest; then it is destroyed and we are back.
    /// </summary>
    private async Task EnemyBeamWaiting(int solar, int me)
    {
        int foe = Sim.Players.First(p => Sim.AreEnemies(me, p.Index)).Index;
        var spot = CaptureSpot(solar, foe, GameContent.GreatBeamKey);
        Sim.SandboxSetArrival(me, solar, -1);
        var theirs = Sim.SandboxSpawnBuilding(GameContent.GreatBeamKey, foe, spot.X, spot.Y, solar);
        await Until(() => Sim.Players[foe].GreatBeamActive, 200, "Grand Faisceau adverse achevé");
        await Frames(10);
        string banner = Hud.GreatBeamBannerText(foe);
        Check(Sim.GreatBeamWaiting(foe) && banner.Contains("décompte 8 min après votre arrivée au système") && Message("son décompte démarre dans") != null
              && Hud.GuideShown?.Text.Contains("décompte dans") == true && Hud.GuideShown.Text.EndsWith("au plus"),
              $"Grand Faisceau adverse achevé, nous hors du système : bandeau, alerte et guide disent quand son décompte démarrera ({banner} / {Hud.GuideShown?.Text})");
        if (theirs != null) { In.Select([theirs.Id]); _match.Camera.JumpTo(SimBridge.ToWorld(theirs.Position)); }
        await Frames(20);
        Check(theirs != null && _match.World.Fog.CanSee(theirs) && _match.World.Fog.InSight(theirs), "brouillard : le Grand Faisceau adverse se voit de partout, en direct");
        LayoutCheck("Grand Faisceau adverse en attente");
        Save(Shot("age3-grand-faisceau-adverse-attente"));
        In.Select([]);
        if (theirs != null) Submit(Kardashev.Sim.Commands.Command.Delete(foe, [theirs.Id]));
        await Until(() => !Sim.Players[foe].GreatBeamActive, 120, "Grand Faisceau adverse détruit");
        Sim.SandboxSetArrival(me, solar, Sim.Tick);
        await Frames(5);
    }
}
