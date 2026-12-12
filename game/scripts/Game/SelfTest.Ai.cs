using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The AI programme (Simulation.ArtificialIntelligence.cs, AiPanel.cs): the Centre de données of age 1, the
/// "Programme d'IA" button it brings, the panel, a pace and a split chosen by a click, the AI's choice waiting for its
/// level on the Centre de données's grid, and the Essaim and the Robot waiting for theirs at the Complexe industriel.
/// Then, in a match of its own with the Sandbox helpers, the drift of an unbridled AI (Simulation.AiDrift.cs): the risk in
/// the panel, the warning, the AI breaking free, its rogue units in their own colour. Captures ia-derive and ia-rebelle.
/// </summary>
public sealed partial class SelfTest
{
    private async Task AiProgramme(Entity hq)
    {
        Key(Godot.Key.Escape);
        await Frames(2);
        Check(!Hud.AiButton.Visible, "« Programme d'IA » caché tant qu'aucun Centre de données n'est bâti");
        var def = Sim.Content.Buildings[GameContent.DataCenterKey];
        Check(def.Age == 1 && def.Name == "Centre de données", "Centre de données : bâtiment de l'âge 1");
        _match.Driver.Speed = 20;
        await Until(() => Me.CanAfford(Sim.BuildingCost(MatchScene.LocalPlayer, def)), 3000, "Centre de données payable");
        _match.Driver.Speed = 1;
        var dataCenter = await BuildForTest(hq, GameContent.DataCenterKey);
        if (dataCenter == null) return;
        await Until(() => Hud.AiButton.Visible, 120, "bouton « Programme d'IA »");
        Check(Hud.AiButton.Visible, "Centre de données bâti : bouton « Programme d'IA » dans la colonne de gauche");
        Check(Hud.GuideShown is { Action: GuideAction.OpenAi }, $"Prochaine étape : lancer le Programme d'IA ({Hud.GuideShown?.Text})");

        Click(Hud.AiButton.GetGlobalRect().GetCenter());
        await Frames(4);
        var panel = Hud.Ai;
        Check(Hud.AiVisible && !Hud.MarketVisible && panel.LevelText == "Aucun niveau atteint", $"« Programme d'IA » : le panneau s'ouvre ({panel.LevelText})");
        Click(panel.PaceButtons[3].GetGlobalRect().GetCenter());
        await Ticks(2);
        Click(panel.StepButtons[2].GetGlobalRect().GetCenter());
        await Ticks(2);
        await Frames(2);
        Check(Me.AiPace == 3 && Me.AiCapacityStep == 2 && panel.PaceButtons[3].ButtonPressed && panel.StepButtons[2].ButtonPressed,
              $"rythme et répartition choisis d'un clic (rythme {Me.AiPace}, répartition {Me.AiCapacityStep})");
        Check(panel.AlignedButton.Disabled && panel.AlignedButton.TooltipText.Contains("Nécessite l'IA au niveau IA générale"),
              "IA alignée : attend le niveau IA générale");
        _match.Driver.Speed = 20;
        await Until(() => Me.AiSpent.ToIntFloor() > 0, 600, "Calcul investi");
        _match.Driver.Speed = 1;
        await Frames(4);
        Check(Me.AiSpent.ToIntFloor() > 0, $"le programme dépense le Calcul ({Me.AiSpent.ToIntFloor()} investi)");
        Move(panel.StepButtons[2].GetGlobalRect().GetCenter());
        await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
        Save(Shot("programme-ia"));
        Move(new Vector2(700, 300));
        Key(Godot.Key.Escape);
        await Frames(3);
        Check(!Hud.AiVisible, "Échap ferme le Programme d'IA");

        In.Select([dataCenter.Id]);
        In.CenterOnSelection();
        await Frames(4);
        var choice = Slot(CommandGrid.TechSlotOf[GameContent.AlignedAiKey]);
        var open = Slot(Hud.AiPanelSlot);
        Check(choice != null && choice.Blocker?.Invoke() == "Nécessite l'IA au niveau IA générale" && open != null,
              $"grille du Centre de données : choix de l'IA en attente de son niveau, bouton du programme ({choice?.Blocker?.Invoke()})");
        Save(Shot("centre-de-donnees"));
        if (open != null)
        {
            Click(open.GetGlobalRect().GetCenter());
            await Frames(4);
            Check(Hud.AiVisible, "bouton IA du Centre de données : le programme s'ouvre");
            Hud.CloseAi();
        }

        var factory = Own(e => e.Kind == EntityKind.Building && e.IsComplete && Sim.BuildingDef(e).Key == "factory").FirstOrDefault();
        if (factory == null) return;
        In.Select([factory.Id]);
        await Frames(4);
        var swarm = Slot(CommandGrid.SlotOf[GameContent.AutonomousSwarmKey]);
        var robot = Slot(CommandGrid.SlotOf[GameContent.CombatRobotKey]);
        Check(swarm?.Blocker?.Invoke() == "Nécessite l'IA au niveau Agents" && robot?.Blocker?.Invoke() == "Nécessite l'IA au niveau IA générale",
              $"Complexe industriel : Essaim et Robot en attente de leur niveau d'IA ({swarm?.Blocker?.Invoke()} | {robot?.Blocker?.Invoke()})");
        Key(Godot.Key.Escape);
        await Frames(2);
    }

    private async Task AiDriftChecks()
    {
        try { await AiDrift(); }
        catch (System.Exception e) { Check(false, $"dérive de l'IA : exception {e.GetType().Name} : {e.Message}"); }
        finally { if (_match.Options.Bench) await Restart(_match.Options with { Bench = false }); }
    }

    private async Task AiDrift()
    {
        await Restart(_match.Options with { Bench = true });
        int me = MatchScene.LocalPlayer;
        var rules = Sim.Content.Ai;
        var hq = Own(e => e.Kind == EntityKind.Building && Sim.BuildingDef(e).IsHeadquarters).First();
        Entity? centre = null;
        for (int d = 6; d < 20 && centre == null; d++) centre = Sim.SandboxSpawnBuilding(GameContent.DataCenterKey, me, hq.TileX + d, hq.TileY);
        Check(centre != null, "dérive de l'IA : un Centre de données");
        if (centre == null) return;
        Sim.SandboxGrantTech(me, GameContent.UnbridledAiKey);
        Sim.SandboxSetAi(me, rules.ChoiceLevel, 0, rules.DriftRiskWarning - 60);
        In.Select([centre.Id]);
        In.CenterOnSelection();
        Hud.OpenAi();
        await Until(() => Message("risque de dériver") != null, 300, "alerte de dérive");
        await Frames(4);
        Check(Message("risque de dériver") != null && Hud.Ai.DriftText.StartsWith("Risque de dérive : 5"),
              $"IA débridée sous la ligne : alerte, risque dans le panneau ({Hud.Ai.DriftText})");
        Save(Shot("ia-derive"));
        Hud.CloseAi();

        // Two of the player's own Essaims, already drawn: one of them turns, and its model must take the rogue colour.
        var own = Enumerable.Range(0, 2).Select(i => Sim.SandboxSpawnUnit(GameContent.AutonomousSwarmKey, me,
            Kardashev.Sim.Math.FixVec2.TileCenter(centre.TileX - 2 - i, centre.TileY + 4))).ToList();
        await Frames(4);
        Sim.SandboxSetAi(me, rules.ChoiceLevel, 0, rules.DriftRiskFull - 30);
        await Until(() => Message("échappé à votre contrôle") != null, 300, "dérive de l'IA");
        await Frames(4);
        var turned = own.FirstOrDefault(e => Simulation.IsRogue(e.Owner));
        Check(turned != null && _match.World.Visuals.TryGetValue(turned.Id, out var tv) && tv.Owner == turned.Owner
              && own.Count(e => e.Owner == me) == 1,
              "un Essaim du joueur passe à l'IA rebelle, et son modèle prend la couleur rebelle");
        var rogues = Sim.Entities.Where(e => e.Alive && e.Kind == EntityKind.Unit && Simulation.IsRogue(e.Owner)).ToList();
        Check(rogues.Count >= rules.DriftSwarmsPerCentre && rogues.All(e => e.Owner == Simulation.RogueOwnerOf(me)) && Me.AiDrifts == 1,
              $"l'IA s'échappe : {rogues.Count} unités rebelles près du Centre de données");
        Check(rogues.Count > 0 && Palette.TeamColor(rogues[0].Owner) == Palette.Rogue && Sim.AreEnemies(me, rogues[0].Owner),
              "unités rebelles : ennemies de tous, dans leur couleur");
        if (rogues.Count == 0) return;
        In.Select([rogues[0].Id]);
        await Frames(10);
        Check(In.Selection.Count == 1, "une unité rebelle se sélectionne pour être regardée");
        Save(Shot("ia-rebelle"));
        Key(Godot.Key.Escape);
        await Frames(2);
    }
}
