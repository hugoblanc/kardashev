using System;
using System.Linq;
using Godot;
using Kardashev.Bots.Governor;
using Kardashev.Client.Match;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The panel of one map's governor, opened by the gear beside its tab: what it does and never does, the switch, the
/// budget per minute, and what it did last, so that it reads without a manual (retours-partie-hugo.md: lost among maps).
/// </summary>
public sealed partial class GovernorPanel : PanelContainer
{
    public const int PanelWidth = 380;
    private const int TextWidth = PanelWidth - 32;
    /// <summary>Budget steps of the - and + buttons, per stock and per minute.</summary>
    public static readonly int[] BudgetSteps = [50, 100, 200, 400, 800, 1600];

    private readonly Simulation _sim;
    private readonly GovernorDriver _governors;
    private readonly Label _title, _does, _budget, _spent, _last;
    private double _refresh;

    public int Theatre { get; private set; }
    public Button Switch { get; }
    public Button Less { get; }
    public Button More { get; }

    public GovernorPanel(Simulation sim, GovernorDriver governors)
    {
        _sim = sim;
        _governors = governors;
        Name = "GovernorPanel";
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = new Vector2(PanelWidth, 0);
        var st = UiTheme.Panel(10);
        st.BgColor = new Color(UiTheme.PanelBg, 0.98f);
        st.ContentMarginLeft = st.ContentMarginRight = 16;
        st.ContentMarginTop = st.ContentMarginBottom = 12;
        AddThemeStyleboxOverride("panel", st);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 8);
        AddChild(col);
        var head = new HBoxContainer();
        _title = UiTheme.Label("", 17, UiTheme.Text, true);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(_title);
        var close = new Button { Text = "×", FocusMode = FocusModeEnum.None, Flat = true, TooltipText = "Fermer (Échap)" };
        close.AddThemeFontSizeOverride("font_size", 18);
        close.Pressed += () => Visible = false;
        head.AddChild(close);
        col.AddChild(head);

        _does = Wrapped("", 14, UiTheme.Text);
        col.AddChild(_does);
        col.AddChild(Wrapped("Il ne touche jamais une unité occupée, ne forme aucune unité, n'attaque pas et n'achète ni recherche ni merveille.", 13, UiTheme.TextDim));

        Switch = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 38) };
        Switch.AddThemeFontSizeOverride("font_size", 15);
        Switch.Pressed += () => { _governors.SetOn(Theatre, !_governors.IsOn(Theatre)); Refresh(); };
        col.AddChild(Switch);

        var budget = new HBoxContainer();
        budget.AddThemeConstantOverride("separation", 6);
        budget.AddChild(UiTheme.Label("Budget :", 14, UiTheme.Text));
        Less = StepButton("-", "Moins : il dépensera moins de chaque stock par minute", -1);
        budget.AddChild(Less);
        _budget = UiTheme.Label("", 15, UiTheme.Text, true);
        _budget.CustomMinimumSize = new Vector2(44, 0);
        _budget.HorizontalAlignment = HorizontalAlignment.Center;
        budget.AddChild(_budget);
        More = StepButton("+", "Plus : il pourra dépenser davantage de chaque stock par minute", 1);
        budget.AddChild(More);
        budget.AddChild(UiTheme.Label("de chaque stock par minute", 14, UiTheme.Text));
        col.AddChild(budget);

        _spent = Wrapped("", 13, UiTheme.TextDim);
        col.AddChild(_spent);
        _last = Wrapped("", 13, UiTheme.TextDim);
        col.AddChild(_last);
        col.AddChild(Wrapped("Les stocks sont nationaux : le budget garde le reste pour vos autres cartes. Réglage de cette partie sur cette machine, éteint après un chargement.", 13, UiTheme.TextDim));
        Visible = false;
    }

    private static Label Wrapped(string text, int size, Color color)
    {
        var l = UiTheme.Label(text, size, color);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(TextWidth, 0);
        return l;
    }

    private Button StepButton(string text, string tip, int step)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None, TooltipText = tip, CustomMinimumSize = new Vector2(30, 30) };
        b.AddThemeFontSizeOverride("font_size", 16);
        b.Pressed += () =>
        {
            int i = Array.IndexOf(BudgetSteps, _governors.Governor(Theatre).Budget.PerMinute);
            if (i < 0) i = Array.IndexOf(BudgetSteps, GovernorBudget.Default);
            _governors.SetBudget(Theatre, BudgetSteps[Math.Clamp(i + step, 0, BudgetSteps.Length - 1)]);
            Refresh();
        };
        return b;
    }

    public void Show(int theatre)
    {
        Theatre = theatre;
        Visible = true;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _refresh -= delta;
        if (_refresh > 0) return;
        _refresh = 0.25;
        Refresh();
    }

    private void Refresh()
    {
        var governor = _governors.Governor(Theatre);
        bool on = _governors.IsOn(Theatre);
        _title.Text = $"Gouverneur : {_sim.Theatres[Theatre].Def.Name}";
        _does.Text = "Il garde cette carte en marche pendant que vous jouez ailleurs :\n" +
                     $"• remet au travail les {Workers()} inactifs, vers la ressource déjà vue la plus proche de leur dépôt ;\n" +
                     $"• bâtit {Housing()} quand la population est pleine et qu'une file attend ;\n" +
                     "• fait réparer les bâtiments abîmés et rebâtit une ferme, un dépôt ou un Segment détruits.";
        Switch.Text = on ? "Allumé : clic pour l'éteindre" : "Éteint : clic pour l'allumer";
        Switch.AddThemeColorOverride("font_color", on ? UiTheme.Good : UiTheme.Text);
        Switch.AddThemeColorOverride("font_hover_color", on ? UiTheme.Good : UiTheme.Text);
        int budget = governor.Budget.PerMinute;
        _budget.Text = budget.ToString();
        Less.Disabled = budget <= BudgetSteps[0];
        More.Disabled = budget >= BudgetSteps[^1];
        var spent = governor.Budget.SpentSince(_sim.Tick);
        _spent.Text = !spent.Equals(Cost.None)
            ? $"Dépensé depuis une minute : {Texts.CostText(spent)}." : "Rien dépensé depuis une minute.";
        _last.Text = !on ? "Éteint : il ne fait rien." : LastAction(governor);
        _last.AddThemeColorOverride("font_color", on && governor.Unemployed > 0 ? UiTheme.Warning : UiTheme.TextDim);
    }

    private string LastAction(MapGovernor governor)
    {
        if (governor.Unemployed > 0)
            return $"{governor.Unemployed} {Workers()} sans ressource connue près d'un dépôt : explorez autour de vos dépôts.";
        if (governor.Notes.Count == 0) return "Rien à faire pour l'instant : il surveille la carte.";
        var n = governor.Notes[^1];
        int seconds = Math.Max(0, (_sim.Tick - n.Tick) / Simulation.TicksPerSecond);
        string what = n.Action switch
        {
            GovernorAction.Gather => n.Count > 1 ? $"{n.Count} {Workers()} remis au travail" : $"1 {Worker()} remis au travail",
            GovernorAction.Housing => $"{BuildingName(n.DefIndex)} en construction",
            GovernorAction.Repair => $"réparation : {BuildingName(n.DefIndex)}",
            _ => $"reconstruction : {BuildingName(n.DefIndex)}",
        };
        return $"Dernière action, il y a {seconds} s : {what}.";
    }

    private string BuildingName(int def) => def >= 0 && def < _sim.Content.Buildings.Count ? _sim.Content.Buildings[def].Name : "bâtiment";

    /// <summary>The map's workers: Ouvriers on the Earth, Cargos in orbit, Essaims in the system (the units that gather or build there).</summary>
    private string Workers() => _sim.Theatres[Theatre].Def.Key switch
    {
        GameContent.OrbitTheatre => "Cargos",
        GameContent.SolarTheatre => "Essaims",
        _ => "ouvriers",
    };

    private string Worker() => _sim.Theatres[Theatre].Def.Key switch
    {
        GameContent.OrbitTheatre => "Cargo",
        GameContent.SolarTheatre => "Essaim",
        _ => "ouvrier",
    };

    private string Housing() => _sim.Theatres[Theatre].Def.Key switch
    {
        GameContent.OrbitTheatre => "un Habitat orbital",
        GameContent.SolarTheatre => "un Anneau d'habitat",
        _ => "un Quartier résidentiel",
    };
}
