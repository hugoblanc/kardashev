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
/// resumes; at the end the end screen says the probe left. Captures age3-grand-faisceau-chantier, -decompte, -arrete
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

        _match.Driver.Speed = 30;
        await Until(() => Me.GreatBeamActive, 6000, "Grand Faisceau achevé");
        _match.Driver.Speed = 1;
        await Frames(10);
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
}
