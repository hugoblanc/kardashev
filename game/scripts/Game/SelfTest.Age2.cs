using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// A real age 2 match in the client (lot 5b of plan-technique-age2.md), from the "fin-age1" start: the orbit is a
/// locked tab, the Project opens it (no victory), the clickable alert leads there, the Cargos gather, an attack on the
/// hidden Earth lights its tab and its alert leads back, the Earth is lost and regained by a Return capsule that the
/// guide points to, the orbit is lost and the Pas de tir offered, and the end screen says who held which map and what put the loser out.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Age2Match()
    {
        const int earth = Simulation.Ground, foe = 1;
        await Restart(_match.Options with { Theatre = null, MaxAge = 2, Scenario = "fin-age1" });
        var views = _match.Views;
        int orbit = Sim.TheatreIndex(MatchScene.OrbitTheatre);
        var tabs = Hud.Tabs!;
        Check(orbit == 1 && views.Current == earth && tabs.TabButton(orbit).Disabled && tabs.StateOf(orbit) == "verrouillée" && tabs.StateOf(earth) == "affichée",
              "âge 2 : un onglet par carte, l'orbite verrouillée tant que le Projet n'est pas achevé");
        Key(MatchScene.SwitchKey);
        await Frames(3);
        Check(views.Current == earth && !_match.Switching, "âge 2 : F6 ne mène pas à une carte verrouillée");
        Check(Hud.GuideShown is { } g && g.Text.Contains("ouverture de l'orbite"), $"âge 2 : le guide attend l'ouverture de l'orbite, pas la victoire ({Hud.GuideShown?.Text})");
        Check(GovernmentPanel.PlanetaryStatus(Sim, MatchScene.LocalPlayer).Contains("l'orbite s'ouvre"), "âge 2 : le Gouvernement dit que le Projet ouvre l'orbite");
        LayoutCheck("âge 2, onglets");
        Save(Shot("age2-terre"));

        // The project ends (3 minutes, fast): the orbit opens, the match goes on.
        _match.Driver.Speed = 30;
        await Until(() => Me.PlanetaryDone, 3000, "Projet planétaire achevé");
        _match.Driver.Speed = 1;
        await Until(() => !tabs.TabButton(orbit).Disabled && Message("Orbite ouverte") != null, 120, "onglet et alerte de l'orbite ouverte");
        Check(!Sim.IsOver && Me.InTheatre(orbit) && tabs.StateOf(orbit) == "" && !tabs.TabButton(orbit).Disabled, "âge 2 : le Projet achevé ouvre l'orbite (pas de victoire), son onglet s'ouvre");
        var opened = Message("Orbite ouverte");
        Check(opened != null && opened.MouseFilter == Control.MouseFilterEnum.Stop, "âge 2 : alerte cliquable « Orbite ouverte »");
        var dock = Own(e => e.Theatre == orbit && e.Kind == EntityKind.Building).First();
        if (opened != null) Click(opened.GetGlobalRect().GetCenter());
        await Until(() => views.Current == orbit, 20);
        await Settled();
        var dockAt = SimBridge.ToWorld(dock.Position);
        Check(views.Current == orbit && new Vector2(_match.Camera.Focus.X - dockAt.X, _match.Camera.Focus.Z - dockAt.Z).Length() < 3f,
              "clic sur l'alerte : l'orbite est affichée, la caméra sur le Dock");
        Check(tabs.StateOf(orbit) == "affichée" && Hud.GuideCard.Visible && Hud.GuideShown is { Map: var m } && m == orbit, $"le guide suit la carte affichée ({Hud.GuideShown?.Text})");
        Check(Hud.Age2PageShown, "âge 2 atteint : la page des bâtiments de l'âge 2 s'ouvre d'office");
        OrbitSiteLabels(orbit);
        _match.Camera.JumpTo(dockAt);
        await Frames(3);

        // Orders in orbit: the Cargos fly to the nearest rock, out of sight from the Dock, then gather it.
        var cargos = Own(e => e.Theatre == orbit && e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanGather).ToList();
        var rock = Sim.Entities.Where(e => e.Alive && e.Theatre == orbit && e.Kind == EntityKind.ResourceNode)
            .OrderBy(e => (e.Position - dock.Position).LengthSquared().Raw).First();
        var rockAt = SimBridge.ToWorld(rock.Position);
        _match.Camera.JumpTo(rockAt);
        await Frames(5);
        In.Select(cargos.Select(c => c.Id));
        RightClick(Ground(rockAt.X - 2, rockAt.Z));
        await Ticks(3);
        Check(cargos.Count == 2 && cargos.All(c => c.Order == OrderKind.Move), "orbite : clic droit, les Cargos partent vers la Lune");
        _match.Driver.Speed = 8;
        await Until(() => _match.World.Fog.CanSee(rock), 3000, "régolithe en vue");
        _match.Driver.Speed = 1;
        await UntilShown(rock, "vue du régolithe");
        await Frames(2);
        RightClick(Screen(rock));
        await Ticks(3);
        Check(cargos.All(c => c.Order is OrderKind.Gather or OrderKind.ReturnCargo), $"orbite : clic droit sur le régolithe, les Cargos récoltent ({string.Join(", ", cargos.Select(c => c.Order))})");
        Save(Shot("age2-regolithe"));

        // The Dock's grid: three ships, then the Capsule, refused while the Earth is held.
        In.Select([dock.Id]);
        await Frames(3);
        var capsuleSlot = CommandGrid.SlotOf["return_capsule"];
        var capsule = Slot(capsuleSlot);
        Check(Slot(0) != null && Slot(1) != null && Slot(2) != null && capsule is { Disabled: true } && capsule.CurrentTooltip.Contains("Vous tenez déjà la Terre") && capsule.CurrentTooltip.Contains("chantier"),
              $"Dock : Cargo, Chasseur, Frégate, et la Capsule grisée tant que la Terre tient ({capsule?.CurrentTooltip.Split('\n').Last()})");
        _match.Camera.JumpTo(dockAt);
        await Frames(10);
        LayoutCheck("âge 2, orbite");
        Save(Shot("age2-orbite"));

        // An attack on the hidden Earth: the tab lights up, the clickable alert leads there.
        var hq = Own(e => e.Theatre == earth && e.Kind == EntityKind.Building && Sim.BuildingDef(e).IsHeadquarters).First();
        var army = Sim.Entities.Where(e => e.Alive && e.Owner == foe && e.Theatre == earth && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Damage > 0).Select(e => e.Id).ToArray();
        Submit(Command.Interact(foe, army, hq.Id));
        _match.Driver.Speed = 8;
        await Until(() => tabs.UnderAttack(earth), 3000, "attaque adverse sur la Terre cachée");
        _match.Driver.Speed = 1;
        // The attackers leave the match: the capsule must land on a quiet Earth later on.
        Submit(Command.Delete(foe, army));
        await Until(() => Message("Terre : nous sommes attaqués") != null, 120, "alerte d'attaque sur la Terre cachée");
        var alert = Message("Terre : nous sommes attaqués");
        Check(tabs.StateOf(earth) == "attaquée !" && alert != null, "Terre cachée attaquée : l'onglet s'allume, alerte qui nomme la carte");
        Save(Shot("age2-alerte"));
        if (alert != null) Click(alert.GetGlobalRect().GetCenter());
        await Until(() => views.Current == earth, 20);
        await Settled();
        Check(views.Current == earth && _match.Camera.Focus.DistanceTo(SimBridge.ToWorld(hq.Position)) < 25f, "clic sur l'alerte : la Terre est affichée, la caméra sur l'attaque");
        await LaunchAfterOrbit();
        await OrbitSupply(orbit);
        await OrbitHousing(orbit);

        // Losing the Earth: everything there is gone, the player stays in the match by its Dock.
        Submit(Command.Delete(MatchScene.LocalPlayer, Own(e => e.Theatre == earth && e.Kind == EntityKind.Building && Sim.BuildingDef(e).IsHeadquarters).Select(e => e.Id).ToArray()));
        await Until(() => !Me.InTheatre(earth), 60, "perte de la Terre");
        await Until(() => Message("« Terre » perdue") != null && tabs.StateOf(earth).StartsWith("perdue"), 120, "alerte et onglet de la Terre perdue");
        Check(!Me.Defeated && !Sim.IsOver && !Own(e => e.Theatre == earth).Any() && tabs.StateOf(earth).StartsWith("perdue") && Message("« Terre » perdue") != null,
              $"Terre perdue : tout y est détruit, le Dock garde le joueur en vie, onglet « {tabs.StateOf(earth)} »");
        Check(Hud.GuideShown is { } back && back.Text.Contains("Capsule de retour") && back.Map == orbit, $"le guide mène à la Capsule de retour, sur l'orbite ({Hud.GuideShown?.Text})");
        LayoutCheck("âge 2, Terre perdue");
        Save(Shot("age2-terre-perdue"));

        // Back by the capsule, from the guide: it shows the orbit and selects the Dock.
        Click(Hud.GuideCard.GetGlobalRect().GetCenter());
        await Until(() => views.Current == orbit && In.Selection.Contains(dock.Id), 30);
        Check(views.Current == orbit && In.Selection.SequenceEqual([dock.Id]), "clic sur le guide : l'orbite est affichée et le Dock sélectionné");
        await Frames(3);
        capsule = Slot(capsuleSlot);
        Check(capsule is { Disabled: false }, $"Dock : la Capsule de retour est disponible ({capsule?.CurrentTooltip.Split('\n').Last()})");
        Key(CommandGrid.PhysicalKeys[capsuleSlot]);
        await Ticks(2);
        Check(dock.ProductionQueue.Contains(Sim.Content.Units["return_capsule"].Index), "touche de la Capsule : en production au Dock");
        _match.Driver.Speed = 30;
        await Until(() => Me.InTheatre(earth), 2000, "retour sur Terre");
        _match.Driver.Speed = 1;
        await Until(() => Message("Retour sur Terre") != null, 120, "alerte du retour sur Terre");
        var site = Own(e => e.Theatre == earth && e.Kind == EntityKind.Building).FirstOrDefault();
        int workers = Own(e => e.Theatre == earth && e.Kind == EntityKind.Unit).Count();
        Check(site != null && Sim.BuildingDef(site).IsHeadquarters && workers == Sim.Content.CapsuleWorkers && Message("Retour sur Terre") != null && !tabs.StateOf(earth).StartsWith("perdue"),
              $"Capsule : un chantier de Centre de gouvernement et {workers} ouvriers, la Terre tenue à nouveau");
        Save(Shot("age2-retour"));

        // Losing the orbit while the Earth holds: the guide and the worker's grid lead to the Pas de tir.
        Submit(Command.Delete(MatchScene.LocalPlayer, [dock.Id]));
        await Until(() => !Me.InTheatre(orbit), 60, "perte de l'orbite");
        await Frames(3);
        Check(!Me.Defeated && tabs.StateOf(orbit).StartsWith("perdue") && !tabs.TabButton(orbit).Disabled && Hud.GuideShown is { } lostOrbit && lostOrbit.Text.StartsWith("Orbite perdue"),
              $"orbite perdue : son onglet reste ouvert, le guide mène au retour ({Hud.GuideShown?.Text})");
        Click(tabs.TabButton(earth).GetGlobalRect().GetCenter());
        await Until(() => views.Current == earth, 20, "retour sur la Terre par son onglet");
        await Settled();
        In.Select(Own(e => e.Theatre == earth && e.Kind == EntityKind.Unit).Select(e => e.Id));
        await Frames(3);
        // The page may show the age 1 buildings (the player went back): N brings the age 2 ones, the key never moves.
        bool guided = Hud.GuideShown is { Action: GuideAction.Build, Key: GameContent.LaunchPadKey };
        Check(!guided || Hud.Age2PageShown, $"le guide désigne le Pas de tir : la page de l'âge 2 est ouverte ({Hud.GuideShown?.Text})");
        if (!Hud.Age2PageShown) Key(CommandGrid.PhysicalKeys[CommandGrid.Slots - 1]);
        await Frames(3);
        var pad = Slot(CommandGrid.SlotOf[GameContent.LaunchPadKey]);
        Check(pad != null && pad.CurrentTooltip.StartsWith(Sim.Content.Buildings[GameContent.LaunchPadKey].Name), "ouvrier : le Pas de tir est sur la page des bâtiments de l'âge 2");
        LackingButtonsShown("orbite perdue, page de l'âge 2");
        Save(Shot("age2-orbite-perdue"));
        Key(CommandGrid.PhysicalKeys[CommandGrid.Slots - 1]);

        // The end of an age 2 match: the opponent loses its Dock, then its Earth.
        var foeDock = Sim.Entities.First(e => e.Alive && e.Owner == foe && e.Theatre == orbit && e.Kind == EntityKind.Building);
        Submit(Command.Delete(foe, [foeDock.Id]));
        await Until(() => !Sim.Players[foe].InTheatre(orbit), 60, "perte de l'orbite adverse");
        string orbitName = Sim.Theatres[orbit].Def.Name, earthName = Sim.Theatres[earth].Def.Name;
        Check(!Sim.IsOver && Message($"perd la carte « {orbitName} »") != null, "l'adversaire perd l'orbite : annoncé, la partie continue");
        Submit(Command.Delete(foe, Sim.Entities.Where(e => e.Alive && e.Owner == foe && e.Kind == EntityKind.Building && Sim.BuildingDef(e).IsHeadquarters).Select(e => e.Id).ToArray()));
        await Until(() => _match.EndScreen != null, 120, "écran de fin");
        await Frames(10);
        var end = _match.EndScreen!;
        Check(FindControl(end, c => c is Label l && l.Text == "L'adversaire a perdu toutes ses cartes.") != null
              && FindControl(end, c => c is Label l && l.Text == "Cartes tenues à la fin") != null
              && FindControl(end, c => c is Label l && l.Text == $"perte de {Ui.Texts.ShortMapName(Sim.Theatres[orbit].Def)} puis {earthName}") != null
              && FindControl(end, c => c is Label l && l.Text == earthName) != null,
              "écran de fin d'âge 2 : cartes tenues par chacun et ce qui a éliminé l'adversaire");
        ReplayOfFinishedMatch();
        Save(Shot("age2-fin"));
    }

    /// <summary>The message on screen whose text contains this, as the panel the player clicks.</summary>
    private Control? Message(string part) =>
        FindControl(Hud, c => c is Label l && l.Text.Contains(part) && l.GetParent() is PanelContainer)?.GetParent<Control>();

    private async Task Restart(MatchOptions options)
    {
        var main = (Main)_match.GetParent();
        Reparent(main);
        _match = main.Restart(options);
        _match.Driver.Submitted += _sent.Add;
        await Frames(30);
        _match.Camera.EdgeScroll = false;
    }
}
