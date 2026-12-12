using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The AI programme (Simulation.ArtificialIntelligence.cs, AiPanel.cs): the Centre de données of age 1, the
/// "Programme d'IA" button it brings, the panel, a pace and a split chosen by a click, the AI's choice waiting for its
/// level on the Centre de données's grid, and the Essaim and the Robot waiting for theirs at the Complexe industriel.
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
}
