using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kardashev.Bots.Governor;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The map governor in the real client (lot G of plan-technique-age4.md), on the three maps of the "systeme" start: the
/// gear beside each tab, its panel, the switch, workers stopped on the Earth put back to work through the command
/// channel (what the replay records), and the offer when a third map opens. Captures gouverneur-*.
/// </summary>
public sealed partial class SelfTest
{
    private async Task GovernorCheck()
    {
        const int earth = Simulation.Ground;
        await Restart(_match.Options with { Theatre = null, MaxAge = 3, Scenario = Kardashev.Sim.Scenarios.ScenarioCatalog.SolarSystem.Key });
        var governors = _match.Governors;
        var tabs = Hud.Tabs;
        Check(governors != null && tabs != null && Hud.GovernorPanel != null && Enumerable.Range(0, governors.Count).All(t => !governors.IsOn(t)),
              "gouverneur : un par carte, tous éteints au départ");
        if (governors == null || tabs == null || Hud.GovernorPanel is not { } panel) return;
        var gear = FindControl(Hud, c => c.Name == $"Governor{earth}" && c.IsVisibleInTree()) as Ui.GovernorToggle;
        Check(gear != null && gear.GetGlobalRect().Position.X > tabs.TabButton(earth).GetGlobalRect().End.X && gear.TooltipText.Contains("éteint"),
              $"gouverneur : engrenage à droite de l'onglet de la Terre, bulle « éteint » ({gear?.TooltipText})");
        if (gear == null) return;

        // Workers stopped by the player: left alone a few seconds (their order may still be on its way), then sent back.
        var stopped = Sim.Entities.Where(e => e.Alive && e.Owner == MatchScene.LocalPlayer && e.Theatre == earth && e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanGather)
            .Take(3).Select(e => e.Id).ToArray();
        var ordered = new List<Command>();
        void Record(int tick, IReadOnlyList<Command> commands) => ordered.AddRange(commands.Where(c => c.Type == CommandType.Interact && c.Units.Any(stopped.Contains)));
        _match.Driver.TickExecuted += Record;
        Submit(Command.Stop(MatchScene.LocalPlayer, stopped));
        await Ticks(2);

        Click(gear.GetGlobalRect().GetCenter());
        await Frames(2);
        Check(panel.Visible && panel.Theatre == earth && panel.Switch.Text.StartsWith("Éteint"), "gouverneur : l'engrenage ouvre le panneau de la Terre, éteint");
        Click(panel.Switch.GetGlobalRect().GetCenter());
        await Frames(2);
        Check(governors.IsOn(earth) && gear.Lit && panel.Switch.Text.StartsWith("Allumé"), "gouverneur : le bouton l'allume, l'engrenage s'éclaire");
        Click(panel.More.GetGlobalRect().GetCenter());
        await Frames(2);
        Check(governors.Governor(earth).Budget.PerMinute == 400, $"gouverneur : + monte le budget à 400 ({governors.Governor(earth).Budget.PerMinute})");
        Click(panel.Less.GetGlobalRect().GetCenter());
        await Frames(2);
        Check(Sim.Entities.Where(e => stopped.Contains(e.Id)).All(e => e.Order == OrderKind.Idle), "gouverneur : les ouvriers que le joueur vient d'arrêter restent inactifs");
        await Until(() => stopped.All(id => Sim.Get(id) is not { Order: OrderKind.Idle }), 1200, "gouverneur : ouvriers arrêtés remis au travail");
        Check(governors.Governor(earth).Totals[(int)GovernorAction.Gather] >= stopped.Length && ordered.Count > 0,
              $"gouverneur : {stopped.Length} ouvriers remis au travail par des ordres passés par le canal ({ordered.Count} ordres enregistrés)");
        _match.Driver.TickExecuted -= Record;
        await Frames(40); // the panel refreshes every 0.25 s: its last action is shown
        LayoutCheck("gouverneur");
        Save(Shot("gouverneur-terre"));

        Key(Godot.Key.Escape);
        await Frames(2);
        Check(!panel.Visible && governors.IsOn(earth), "gouverneur : Échap ferme le panneau, le gouverneur reste allumé");
        governors.SetOn(earth, false);

        // A third map opened during play: the message offers the Earth's governor; its click opens the panel.
        Hud.HandleEvents([new SimEvent(SimEventType.TheatreOpened, 0, MatchScene.LocalPlayer, Sim.Tick, Sim.TheatreIndex(GameContent.SolarTheatre))]);
        await Frames(2);
        var offer = Message("le gouverneur peut garder");
        Check(offer != null, "gouverneur : proposé par un message à l'ouverture d'une troisième carte");
        if (offer == null) return;
        Save(Shot("gouverneur-message"));
        Click(offer.GetGlobalRect().GetCenter());
        await Frames(2);
        Check(panel.Visible && panel.Theatre == earth, "gouverneur : le clic du message ouvre le panneau de la Terre");
        panel.Visible = false;
    }
}
