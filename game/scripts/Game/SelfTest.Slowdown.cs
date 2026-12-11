using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// What slows a queue, on screen (Hud.Slowdown.cs): three factories spawned in a bench put the grid in deficit, then a
/// research of the HQ says « Ralentie : énergie à N % » under an orange bar, the energy box says to build a power plant,
/// one alert (never two) leads to placing a power plant; a strike then stops the research and the production in red,
/// with the time left. Captures ralenti-energie and ralenti-greve.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Slowdowns()
    {
        try { await SlowdownsStaged(); }
        catch (System.Exception e) { Check(false, $"ralentissements : exception {e.GetType().Name} : {e.Message}"); }
        // The sections after this one restart from these options: none of them may keep the Sandbox helpers.
        finally { if (_match.Options.Bench) await Restart(_match.Options with { Bench = false }); }
    }

    private async Task SlowdownsStaged()
    {
        await Restart(_match.Options with { Bench = true, Scenario = Kardashev.Sim.Scenarios.ScenarioCatalog.Default });
        int me = MatchScene.LocalPlayer;
        var hq = Own(e => e.Kind == EntityKind.Building && Sim.BuildingDef(e).IsHeadquarters).First();
        var grid = Me.EconomyIn(Kardashev.Sim.Simulation.Ground);
        Check(grid.EnergyConsumed <= grid.EnergyProduced && Hud.EnergyDeficitTip() == "", $"départ : pas de déficit ({grid.EnergyProduced} / {grid.EnergyConsumed} MW)");

        var taken = new List<(int X, int Y)>();
        var factory = Sim.Content.Buildings["factory"];
        for (int i = 0; i < 3; i++)
        {
            var spot = OpenGround(hq, factory.Size, taken: taken);
            taken.Add(spot);
            Sim.SandboxSpawnBuilding(factory.Key, me, spot.X, spot.Y);
        }
        var tech = Sim.Content.Techs["solar_learning"];
        In.Research(hq.Id, tech.Index);
        await Ticks(3);
        In.Select(new[] { hq.Id });
        In.CenterOnSelection();
        await Frames(4);
        grid = Me.EconomyIn(Kardashev.Sim.Simulation.Ground);
        int ratio = (int)System.Math.Round(SimBridge.ToFloat(grid.EnergyRatio) * 100);
        Check(ratio < 100 && hq.ResearchQueue.FirstOrDefault(-1) == tech.Index, $"trois usines : déficit d'énergie ({grid.EnergyProduced} / {grid.EnergyConsumed} MW, {ratio} %) et recherche lancée");

        string slowed = $"Ralentie : énergie à {ratio} %";
        var label = FindControl(Hud, c => c is Label l && l.Text.Contains(tech.Name) && l.Text.Contains(slowed)) as Label;
        var bar = FindControl(Hud, c => c is ProgressBar p && p.TooltipText.Contains("tournent à")) as ProgressBar;
        Check(label != null && label.TooltipText.Contains($"recherche, production, revenus et conversions tournent à {ratio} %"), $"sous la barre : « {slowed} », la cause en infobulle ({label?.Text})");
        Check(bar != null && bar.GetThemeStylebox("fill") is StyleBoxFlat f && f.BgColor == QueuePace.SlowColor, "la barre de recherche ralentie passe à l'orange");
        int nominal = tech.ResearchTicks / Kardashev.Sim.Simulation.TicksPerSecond;
        // The nation's research bonus adds to the grid ratio: the countdown follows the product, the slow cause stays the energy.
        Check(Hud.LastPaceShown is { } pace && pace.Percent < 100 && System.Math.Abs(pace.SecondsLeft - nominal * 100.0 / pace.Percent) < 3,
              $"le décompte suit la vraie vitesse ({Hud.LastPaceShown?.LeftText} au lieu de {nominal} s, {Hud.LastPaceShown?.Percent} %)");
        string tip = Hud.EnergyDeficitTip();
        Check(tip.StartsWith($"Déficit : recherche, production, revenus et conversions tournent à {ratio} % ; construisez une centrale"), $"case Énergie : le déficit en tête de l'infobulle ({tip.Split('\n')[0]})");

        await Until(() => Hud.ResearchDeficitAlert != null, 120, "alerte de déficit sur la recherche");
        var alert = Hud.ResearchDeficitAlert;
        Check(alert != null && Hud.ResearchDeficitAlerts == 1 && FindControl(alert, c => c is Label l && l.Text.Contains($"ralentie : énergie à {ratio} %")) != null,
              "une alerte : la recherche ralentie par le déficit, clic pour une centrale");
        if (bar != null)
        {
            var at = bar.GetGlobalRect().GetCenter();
            Move(at + new Vector2(-2, 0));
            Move(at);
            await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
        }
        Save(Shot("ralenti-energie"));
        Move(new Vector2(700, 300));

        if (alert != null)
        {
            Click(alert.GetGlobalRect().GetCenter());
            await Frames(4);
            var plant = Hud.PlantFor(Kardashev.Sim.Simulation.Ground);
            Check(plant != null && In.Mode == InputMode.Build && In.BuildDef == plant.Index && In.SelectedEntities.All(e => Sim.UnitDef(e).CanBuild),
                  $"clic sur l'alerte : un ouvrier pose une centrale ({plant?.Name})");
            Key(Godot.Key.Escape);
            await Frames(2);
        }
        In.CancelResearch(hq.Id);
        await Ticks(2);
        In.Research(hq.Id, tech.Index);
        await ToSignal(GetTree().CreateTimer(1.2), SceneTreeTimer.SignalName.Timeout);
        Check(Hud.ResearchDeficitAlerts == 1, $"une seule alerte par partie ({Hud.ResearchDeficitAlerts})");

        // A strike stops both queues, in red, with the time left.
        var worker = Sim.Content.Units[Sim.BuildingDef(hq).Trains[0]];
        In.Train(hq.Id, worker.Index);
        Sim.SandboxStrike(hq, Sim.Content.Rules.StrikeTicks);
        await Ticks(2);
        In.Select(new[] { hq.Id });
        await Frames(4);
        var strikes = FindAll(Hud, c => c is Label l && l.Text.Contains("À l'arrêt : grève (encore ")).Count;
        Check(strikes == 2 && Hud.LastPaceShown is { Stopped: true, LeftText: "--" } stop && stop.BarColor == UiTheme.Warning,
              $"grève : « À l'arrêt : grève (encore {SystemsInfo.Seconds(Sim.Content.Rules.StrikeTicks)}) » sous la recherche et la production, en rouge ({strikes})");
        Check(FindControl(Hud, c => c is Label l && l.Text.Contains("En grève : à l'arrêt encore")) != null, "grève : dans le détail du bâtiment");
        LayoutCheck("grève et déficit");
        Save(Shot("ralenti-greve"));
    }

    private static List<Control> FindAll(Node root, System.Func<Control, bool> match)
    {
        var found = new List<Control>();
        foreach (var child in root.GetChildren())
        {
            if (child is Control c && c.IsVisibleInTree() && match(c)) found.Add(c);
            found.AddRange(FindAll(child, match));
        }
        return found;
    }
}
