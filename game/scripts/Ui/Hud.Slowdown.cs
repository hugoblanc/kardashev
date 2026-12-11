using System.Linq;
using Godot;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// What slows or stops a building's queues, said where the player looks (rapport-ralentissements.md): the cause under the
/// progress bar and in its tooltip, the bar in orange when slowed and red when stopped (<see cref="QueuePace"/>); the
/// energy box of the top bar lit while its grid is short; and one alert, the first time a deficit slows a research,
/// whose click starts a power plant.
/// </summary>
public sealed partial class Hud
{
    public const string ResearchDeficitKey = "deficit-recherche";
    /// <summary>Times the research deficit alert was raised this match: once at most.</summary>
    public int ResearchDeficitAlerts { get; private set; }

    /// <summary>The research deficit alert while on screen, for the self-test to click.</summary>
    public Control? ResearchDeficitAlert => Keyed(ResearchDeficitKey) as Control;

    /// <summary>The last pace shown under a queue, for the self-test.</summary>
    public QueuePace? LastPaceShown { get; private set; }

    private void ShowPace(QueuePace pace, ProgressBar? bar, Label label, Button? firstSlot, ColorRect? firstFill)
    {
        LastPaceShown = pace;
        if (pace.Line != null) label.Text += "\n" + pace.Line;
        label.AddThemeColorOverride("font_color", pace.Slowed ? pace.BarColor : UiTheme.TextDim);
        string tip = pace.Slowed || pace.Percent > 100 ? pace.Tooltip : "";
        // A hovered control keeps its text: Godot closes a tooltip whose text changes under the mouse (the strike countdown would every second).
        var hovered = GetViewport().GuiGetHoveredControl();
        if (label.TooltipText != tip && hovered != label) { label.TooltipText = tip; label.MouseFilter = tip.Length > 0 ? MouseFilterEnum.Pass : MouseFilterEnum.Ignore; }
        if (bar != null)
        {
            if (bar.TooltipText != tip && hovered != bar) bar.TooltipText = tip;
            if (bar.GetThemeStylebox("fill") is StyleBoxFlat fill && fill.BgColor != pace.BarColor) fill.BgColor = pace.BarColor;
        }
        if (firstFill != null) firstFill.Color = new Color(pace.BarColor, 0.30f);
        if (firstSlot == null) return;
        if (!firstSlot.HasMeta("base_tip")) firstSlot.SetMeta("base_tip", firstSlot.TooltipText);
        string slotTip = (string)firstSlot.GetMeta("base_tip") + (tip.Length > 0 ? "\n\n" + tip : "");
        if (firstSlot.TooltipText != slotTip && hovered != firstSlot) firstSlot.TooltipText = slotTip;
    }

    /// <summary>The energy box while the grid shown is short: the name, the value and a slow pulse in the warning colour.</summary>
    private void ShowEnergyDeficit()
    {
        var grid = EnergyShown;
        bool deficit = grid.EnergyConsumed > grid.EnergyProduced;
        if (_energyBox.GetChildCount() > 1 && _energyBox.GetChild(1) is Label name)
            name.AddThemeColorOverride("font_color", deficit ? UiTheme.Warning : UiTheme.TextDim);
        // The slow blink of the stocks in shortage (UpdateLaterStocks).
        float pulse = deficit ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.GetTicksMsec() / 1000f * 2.5f)) : 1f;
        _energyBox.Modulate = new Color(1, 1, 1, pulse);
    }

    /// <summary>The energy tooltip leads with the deficit, in the words of the countdowns it slows.</summary>
    public string EnergyDeficitTip()
    {
        var grid = EnergyShown;
        if (grid.EnergyConsumed <= grid.EnergyProduced) return "";
        int ratio = (int)System.Math.Round(SimBridge.ToFloat(grid.EnergyRatio) * 100);
        return $"Déficit : recherche, production, revenus et conversions tournent à {ratio} % ; construisez une centrale.\nLes bâtiments qui consomment sans rien fabriquer (logements, fermes, mines) ne ralentissent pas.\n\n";
    }

    /// <summary>Once a match: the first research a deficit slows raises an alert whose click starts a power plant.</summary>
    private void AlertResearchDeficit()
    {
        if (ResearchDeficitAlerts > 0 || Watching) return;
        var me = _sim.Players[_player];
        var slowed = _sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == _player && e.Kind == EntityKind.Building && e.IsComplete
            && e.ResearchQueue.Count > 0 && !e.IsOnStrike(_sim.Tick) && me.EconomyIn(e.Theatre).EnergyConsumed > me.EconomyIn(e.Theatre).EnergyProduced);
        if (slowed == null) return;
        ResearchDeficitAlerts++;
        int ratio = (int)System.Math.Round(SimBridge.ToFloat(me.EconomyIn(slowed.Theatre).EnergyRatio) * 100);
        string tech = _sim.Content.Techs[slowed.ResearchQueue[0]].Name;
        int id = slowed.Id;
        ShowMessage($"{tech} ralentie : énergie à {ratio} %.  Clic : construire une centrale", 0, () => BuildPlantFor(id), UiTheme.Warning, ResearchDeficitKey);
        // A one-off alert stays longer than the usual 3.5 s.
        if (Keyed(ResearchDeficitKey) is Control shown) shown.SetMeta("born", (double)shown.GetMeta("born") + 8);
    }

    /// <summary>
    /// The alert's click: on the building's map, a worker of that map starts placing the cheapest clean power plant
    /// (the cheapest of all without a clean one); without a worker or a plant to build, the building is shown and selected.
    /// </summary>
    public void BuildPlantFor(int buildingId)
    {
        if (_sim.Get(buildingId) is not { } building) return;
        if (!_input.OnShownMap(building)) { GoTo(building); return; }
        var worker = _sim.Entities.Where(e => e.Alive && e.Owner == _player && e.Theatre == building.Theatre && e.Kind == EntityKind.Unit && _sim.UnitDef(e).CanBuild)
            .OrderBy(e => _input.IsIdle(e) ? 0 : 1).ThenBy(e => e.Id).FirstOrDefault();
        var plant = PlantFor(building.Theatre);
        if (worker == null || plant == null)
        {
            _input.Select(new[] { building.Id });
            _input.CenterOnSelection();
            return;
        }
        _input.Select(new[] { worker.Id });
        _input.CenterOnSelection();
        _input.StartBuild(plant.Index);
    }

    /// <summary>The power plant the alert offers on this map: clean first, then the lowest price per MW.</summary>
    public BuildingDef? PlantFor(int theatre)
    {
        string map = _sim.Theatres[theatre].Def.Key;
        return _sim.Content.Buildings.All
            .Where(d => d.Theatre == map && !d.IsHeadquarters && _sim.BuildingEnergy(_player, d) > 0 && _sim.MeetsRequirements(_player, d) && _sim.BuildLimitBlocker(_player, d) == null)
            .OrderBy(d => d.Source == EnergySource.Fossil ? 1 : 0)
            .ThenBy(d => Price(_sim.BuildingCost(_player, d)) / _sim.BuildingEnergy(_player, d))
            .FirstOrDefault();
    }

    private static double Price(Cost cost) => Cost.Kinds.Sum(k => (double)cost[k]);

    /// <summary>The selected building's own state: on strike, or its income and conversions slowed by the grid, or a converter without stock.</summary>
    private string? BuildingPaceLine(Entity e, BuildingDef b)
    {
        if (e.IsOnStrike(_sim.Tick)) return $"En grève : à l'arrêt encore {SystemsInfo.Seconds(e.StrikeUntilTick - _sim.Tick)} (cohésion basse)";
        var me = _sim.Players[_player];
        bool converter = b.EnergyDelta <= 0 && b.ConsumesPerMinute != Cost.None && !b.DrawsLargestStock;
        if (converter && !_sim.ConverterFed(_player, b))
        {
            // The Flux line of Details already says it for the Flux converters.
            if (b.ConsumesPerMinute.Flux > 0) return null;
            var missing = Cost.Kinds.Where(k => b.ConsumesPerMinute[k] != 0 && SimBridge.ToFloat(me.Get(k)) < b.ConsumesPerMinute[k] / 60.0).Select(Texts.Resource).ToList();
            return missing.Count > 0 ? $"À l'arrêt : stock manquant ({string.Join(", ", missing)})" : "À l'arrêt : stock manquant";
        }
        var grid = me.EconomyIn(e.Theatre);
        bool paced = b.CreditsPerSecond > 0 || b.EnergyDelta <= 0 && (b.ConsumesPerMinute != Cost.None || b.ProducesPerMinute != Cost.None);
        if (!paced || grid.EnergyConsumed <= grid.EnergyProduced) return null;
        return $"Ralenti : énergie à {(int)System.Math.Round(SimBridge.ToFloat(grid.EnergyRatio) * 100)} % ({(b.CreditsPerSecond > 0 ? "revenus" : "conversion")} au prorata)";
    }
}
