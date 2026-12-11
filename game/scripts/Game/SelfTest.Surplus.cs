using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Sleeping resources and stopped production (Hud.Surplus.cs): first the rules of <see cref="SurplusWatch"/> on made-up
/// seconds (a stock must sleep a minute, two alerts stand minutes apart, a queue must stay empty 20 s), then on screen: a
/// barracks with nothing queued and 3 500 Food given in a bench, the counter under the idle units and the alert, whose
/// click selects the barracks. Capture surplus.
/// </summary>
public sealed partial class SelfTest
{
    private async Task SurplusChecks()
    {
        SurplusRules();
        try { await SurplusOnScreen(); }
        catch (System.Exception e) { Check(false, $"surplus : exception {e.GetType().Name} : {e.Message}"); }
        finally { if (_match.Options.Bench) await Restart(_match.Options with { Bench = false }); }
    }

    private void SurplusRules()
    {
        var watch = new SurplusWatch();
        Dictionary<ResourceKind, int> Stocks(int food, int credits = 0) => new() { [ResourceKind.Food] = food, [ResourceKind.Materials] = 0, [ResourceKind.Credits] = credits };
        int t = 100;
        Check(watch.Update(t, Stocks(2999)) == null, "surplus : rien sous le seuil");
        watch.Update(t, Stocks(SurplusWatch.Threshold));
        Check(watch.Update(t + SurplusWatch.SustainSeconds - 1, Stocks(4000)) == null, "surplus : un stock qui vient de passer le seuil ne déclenche rien (on épargne peut-être)");
        Check(watch.Update(t + SurplusWatch.SustainSeconds, Stocks(4000)) == ResourceKind.Food && watch.Alerts == 1, "surplus : une minute au-dessus du seuil, une alerte");
        t += SurplusWatch.SustainSeconds;
        Check(watch.Update(t + 1, Stocks(6000, 7000)) == null, "surplus : les Crédits viennent de passer le seuil");
        Check(watch.Update(t + SurplusWatch.CooldownSeconds - 1, Stocks(6000, 7000)) == null && watch.Alerts == 1, "surplus : pas deux alertes en quelques minutes");
        Check(watch.Update(t + SurplusWatch.CooldownSeconds, Stocks(6000, 7000)) == ResourceKind.Credits, "surplus : la suivante après le délai, sur le plus gros stock");
        Check(watch.Update(t + 3 * SurplusWatch.CooldownSeconds, Stocks(100)) == null, "surplus : un stock dépensé ne déclenche plus rien");

        Check(watch.Stopped(0, [(7, true), (8, false)]).Count == 0, "production : une file qui vient de se vider ne compte pas encore");
        Check(watch.Stopped(SurplusWatch.StoppedSeconds, [(7, true), (8, false)]).SequenceEqual([7]), "production : une file vide depuis 20 s compte à l'arrêt");
        Check(watch.Stopped(SurplusWatch.StoppedSeconds + 1, [(7, false)]).Count == 0, "production : une file reprise ne compte plus");
        Check(SurplusWatch.Line(ResourceKind.Food, 3080) == "3 000 Nourriture inutilisée : produisez des unités", $"surplus : le texte ({SurplusWatch.Line(ResourceKind.Food, 3080)})");
    }

    private async Task SurplusOnScreen()
    {
        await Restart(_match.Options with { Bench = true, Scenario = Kardashev.Sim.Scenarios.ScenarioCatalog.Default });
        int me = MatchScene.LocalPlayer;
        var hq = Own(e => e.Kind == EntityKind.Building && Sim.BuildingDef(e).IsHeadquarters).First();
        var barracksDef = Sim.Content.Buildings["barracks"];
        var spot = OpenGround(hq, barracksDef.Size);
        var barracks = Sim.SandboxSpawnBuilding(barracksDef.Key, me, spot.X, spot.Y);
        Sim.SandboxGive(me, new Cost(3500, 0, 0));
        Check(barracks != null, "surplus : une Base militaire posée");
        if (barracks == null) return;
        // The waits of the rules, skipped: the HUD's watch is told it saw the empty queue and the stock a while ago (the
        // earliest date wins, so it holds whether the HUD looked already or not: the self-test's match may start rich).
        int now = Sim.Tick / Kardashev.Sim.Simulation.TicksPerSecond;
        Hud.Surplus.Stopped(now - SurplusWatch.StoppedSeconds, [(barracks.Id, true)]);
        Hud.Surplus.Update(now - SurplusWatch.SustainSeconds, new Dictionary<ResourceKind, int> { [ResourceKind.Food] = Me.Food.ToIntFloor() });
        await Until(() => Hud.SurplusAlert != null, 120, "alerte de surplus");
        Check(Hud.StoppedProductionButton is { Visible: true, Count: 1 } && Hud.StoppedProduction.SequenceEqual([barracks.Id]),
              $"production : la Base militaire sans file comptée à l'arrêt, sous les unités inactives ({Hud.StoppedProductionButton.Count})");
        var alert = Hud.SurplusAlert;
        Check(alert != null && Hud.Surplus.Alerts == 1 && Hud.LastSurplusText.StartsWith(SurplusWatch.Amount(Me.Food.ToIntFloor()) + " Nourriture inutilisée : produisez des unités")
              && Hud.LastSurplusText.Contains("1 bâtiment de production à l'arrêt.  Clic : y aller"), $"surplus : l'alerte dit la nourriture qui dort et la production arrêtée ({Hud.LastSurplusText})");
        Move(new Vector2(700, 300));
        await Frames(4);
        LayoutCheck("surplus");
        Save(Shot("surplus"));

        if (alert != null)
        {
            In.Select(new[] { hq.Id });
            await Frames(2);
            Click(alert.GetGlobalRect().GetCenter());
            await Frames(4);
            Check(In.Selection.SequenceEqual([barracks.Id]), "surplus : clic sur l'alerte, la Base militaire à l'arrêt sélectionnée");
        }
        await ToSignal(GetTree().CreateTimer(1.2), SceneTreeTimer.SignalName.Timeout);
        Check(Hud.Surplus.Alerts == 1, $"surplus : pas de deuxième alerte tout de suite ({Hud.Surplus.Alerts})");

        In.Train(barracks.Id, Sim.Content.Units.IndexOf(Sim.BuildingDef(barracks).Trains[0]));
        await Ticks(2);
        await Until(() => !Hud.StoppedProductionButton.Visible, 120, "compteur de production arrêtée éteint");
        Check(!Hud.StoppedProductionButton.Visible && Hud.StoppedProduction.Count == 0, "production : une unité en file, le compteur s'efface");
    }
}
