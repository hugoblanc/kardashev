using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Game;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The AI programme (Simulation.ArtificialIntelligence.cs), opened by the "Programme d'IA" button of the left column or of
/// a Centre de données: the level reached and what the next one brings, the Compute spent, the pace, the slider between
/// capacity and alignment with its gauge, the choice between the aligned and the unbridled AI, and for the unbridled one
/// the risk that it drifts (Simulation.AiDrift.cs).
/// </summary>
public sealed partial class AiPanel : PanelContainer
{
    private const float Width = 600;

    private Simulation _sim = null!;
    private PlayerInput _input = null!;
    private int _player;
    private Label _level = null!, _next = null!, _spent = null!, _gauge = null!, _concern = null!, _choice = null!, _drift = null!;
    private ProgressBar _progress = null!, _alignment = null!, _driftBar = null!;
    private readonly List<Button> _paces = new(), _steps = new();
    private Button _aligned = null!, _unbridled = null!;

    public event Action? CloseRequested;

    /// <summary>The pace buttons, from the stopped programme on, and the slider's steps (self-test).</summary>
    public IReadOnlyList<Button> PaceButtons => _paces;
    public IReadOnlyList<Button> StepButtons => _steps;
    public Button AlignedButton => _aligned;
    public string LevelText => _level.Text;
    public string DriftText => _drift.Visible ? _drift.Text : "";

    public void Init(Simulation sim, PlayerInput input, int player)
    {
        _sim = sim;
        _input = input;
        _player = player;
        Visible = false;
        MouseFilter = MouseFilterEnum.Stop;
        var st = UiTheme.Panel(10);
        st.ContentMarginLeft = st.ContentMarginRight = 18;
        st.ContentMarginTop = st.ContentMarginBottom = 12;
        AddThemeStyleboxOverride("panel", st);
        var rules = sim.Content.Ai;
        var col = new VBoxContainer { CustomMinimumSize = new Vector2(Width, 0) };
        col.AddThemeConstantOverride("separation", 7);
        AddChild(col);

        var head = new HBoxContainer();
        var title = UiTheme.Label("Programme d'IA", 20, UiTheme.Text, true);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(title);
        var close = new Button { Text = "✕", FocusMode = FocusModeEnum.None, TooltipText = "Fermer (Échap)" };
        close.Pressed += () => CloseRequested?.Invoke();
        head.AddChild(close);
        col.AddChild(head);

        _level = UiTheme.Label("", 16, StockStyle.Compute, true);
        col.AddChild(_level);
        _progress = Bar(StockStyle.Compute);
        col.AddChild(_progress);
        _next = Wrapped("", 14, UiTheme.Text);
        col.AddChild(_next);
        _spent = UiTheme.Label("", 14, UiTheme.TextDim);
        col.AddChild(_spent);

        col.AddChild(UiTheme.Label("Rythme : Calcul pris au stock chaque minute", 14, UiTheme.Text, true));
        var paces = new HBoxContainer();
        paces.AddThemeConstantOverride("separation", 6);
        col.AddChild(paces);
        for (int i = 0; i < rules.PacesPerMinute.Length; i++)
        {
            int pace = i;
            var b = Choice(i == 0 ? "Arrêt" : $"{rules.PacesPerMinute[i]}/min", () => _input.SetAiPolicy(pace, _sim.Players[_player].AiCapacityStep));
            b.TooltipText = i == 0 ? "Le programme ne prend plus rien" : $"Prendre jusqu'à {rules.PacesPerMinute[i]} Calcul par minute, s'il y en a en stock";
            paces.AddChild(b);
            _paces.Add(b);
        }

        col.AddChild(UiTheme.Label("Répartition : capacité (les niveaux) ou alignement (la sûreté)", 14, UiTheme.Text, true));
        var steps = new HBoxContainer();
        steps.AddThemeConstantOverride("separation", 6);
        col.AddChild(steps);
        for (int i = 0; i < rules.CapacitySteps.Length; i++)
        {
            int step = i, cap = rules.CapacitySteps[i];
            var b = Choice($"{cap} / {100 - cap}", () => _input.SetAiPolicy(_sim.Players[_player].AiPace, step));
            b.TooltipText = $"{cap} % du Calcul à la capacité, {100 - cap} % à l'alignement";
            steps.AddChild(b);
            _steps.Add(b);
        }
        _gauge = UiTheme.Label("", 14, UiTheme.Text);
        col.AddChild(_gauge);
        _alignment = Bar(UiTheme.Good);
        col.AddChild(_alignment);
        _concern = Wrapped("", 13, UiTheme.Warning);
        col.AddChild(_concern);
        _drift = Wrapped("", 14, UiTheme.Warning);
        col.AddChild(_drift);
        _driftBar = Bar(UiTheme.Warning);
        col.AddChild(_driftBar);

        col.AddChild(UiTheme.Label($"Au niveau {rules.Levels[rules.ChoiceLevel - 1].Name} : quelle IA ?", 14, UiTheme.Text, true));
        var choice = new HBoxContainer();
        choice.AddThemeConstantOverride("separation", 8);
        col.AddChild(choice);
        _aligned = Choice(sim.Content.Techs[rules.AlignedTech].Name, () => ChooseAi(rules.AlignedTech));
        _aligned.CustomMinimumSize = new Vector2(Width / 2 - 4, 34);
        choice.AddChild(_aligned);
        _unbridled = Choice(sim.Content.Techs[rules.UnbridledTech].Name, () => ChooseAi(rules.UnbridledTech));
        _unbridled.CustomMinimumSize = new Vector2(Width / 2 - 4, 34);
        choice.AddChild(_unbridled);
        _choice = Wrapped("", 13, UiTheme.TextDim);
        col.AddChild(_choice);
    }

    private static ProgressBar Bar(Color fill)
    {
        var bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(Width, 10), MaxValue = 100 };
        var bg = UiTheme.Panel(4);
        bg.BgColor = new Color(1, 1, 1, 0.08f);
        bar.AddThemeStyleboxOverride("background", bg);
        var fg = UiTheme.Panel(4);
        fg.BgColor = fill;
        fg.BorderWidthBottom = fg.BorderWidthTop = fg.BorderWidthLeft = fg.BorderWidthRight = 0;
        bar.AddThemeStyleboxOverride("fill", fg);
        return bar;
    }

    private static Label Wrapped(string text, int size, Color color)
    {
        var label = UiTheme.Label(text, size, color);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.CustomMinimumSize = new Vector2(Width, 0);
        return label;
    }

    private static Button Choice(string text, Action onPress)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None, ToggleMode = true, CustomMinimumSize = new Vector2(112, 32) };
        b.AddThemeFontSizeOverride("font_size", 14);
        b.Pressed += onPress;
        return b;
    }

    /// <summary>A Centre de données of ours that can research it now, with the shortest queue.</summary>
    private Entity? ChoiceSite(TechDef tech) =>
        _sim.Entities.Where(e => e.Alive && e.Owner == _player && e.Kind == EntityKind.Building && e.IsComplete
                                 && _sim.BuildingDef(e).Key == tech.Building && _sim.ResearchBlocker(_player, e, tech) == null)
            .OrderBy(e => e.ResearchQueue.Count).FirstOrDefault();

    private void ChooseAi(string key)
    {
        var tech = _sim.Content.Techs[key];
        if (ChoiceSite(tech) is { } site) _input.Research(site.Id, tech.Index);
    }

    public void Open()
    {
        Visible = true;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (Visible) Refresh();
    }

    private void Refresh()
    {
        var rules = _sim.Content.Ai;
        var me = _sim.Players[_player];
        int level = me.AiLevel;
        _level.Text = level == 0 ? "Aucun niveau atteint" : $"Niveau {level} : {rules.Levels[level - 1].Name}";
        int capacity = me.AiCapacity.ToIntFloor();
        if (level < rules.Levels.Length)
        {
            var next = rules.Levels[level];
            int from = level == 0 ? 0 : rules.Levels[level - 1].Threshold;
            _progress.Value = System.Math.Clamp(100.0 * (capacity - from) / (next.Threshold - from), 0, 100);
            string blocker = _sim.AiNextLevelBlocker(_player) ?? "";
            _next.Text = $"Prochain : {next.Name} à {Texts.Count(next.Threshold)} de capacité ({blocker}). {next.Description}";
        }
        else
        {
            _progress.Value = 100;
            _next.Text = Superintelligence(me);
        }
        int pace = _sim.AiPacePerMinute(_player);
        _spent.Text = $"Capacité {Texts.Count(capacity)}   ·   Calcul investi {Texts.Count(me.AiSpent.ToIntFloor())}   ·   en stock {Texts.Count(me.Compute.ToIntFloor())}"
            + (pace > 0 && me.Compute.Raw == 0 ? "   ·   stock vide : bâtissez des Centres de données" : "");
        for (int i = 0; i < _paces.Count; i++) _paces[i].ButtonPressed = i == me.AiPace;
        for (int i = 0; i < _steps.Count; i++) _steps[i].ButtonPressed = i == me.AiCapacityStep;

        int alignment = _sim.AiAlignment(_player);
        _alignment.Value = alignment;
        _gauge.Text = $"Alignement : {alignment} / 100" + (_sim.AiChoiceOf(_player) == AiChoice.Unbridled ? $"   (plafonné à {rules.UnbridledAlignmentCap} : IA débridée)" : "");
        int concern = _sim.AiConcern(_player);
        _concern.Text = concern < 0 ? $"La population craint son IA : Cohésion {concern} (alignement sous {rules.ConcernBelow})." : "";
        _concern.Visible = concern < 0;
        RefreshDrift(me);

        var choice = _sim.AiChoiceOf(_player);
        ChoiceState(_aligned, rules.AlignedTech, choice == AiChoice.Aligned);
        ChoiceState(_unbridled, rules.UnbridledTech, choice == AiChoice.Unbridled);
        _choice.Text = choice switch
        {
            AiChoice.Aligned => "IA alignée : l'alignement pèse deux fois plus. À la superintelligence, un conseiller bienveillant si l'alignement tient.",
            AiChoice.Unbridled => "IA débridée : capacité +50 %, unités autonomes plus meurtrières ; la population s'en inquiète, et l'IA peut dériver.",
            _ => $"{_sim.Content.Techs[rules.AlignedTech].Description}\n{_sim.Content.Techs[rules.UnbridledTech].Description}",
        };
    }

    /// <summary>The drift risk of the unbridled AI: its bar, the time left at this rate, and the counters.</summary>
    private void RefreshDrift(PlayerState me)
    {
        bool shown = _sim.AiChoiceOf(_player) == AiChoice.Unbridled || me.AiDriftRisk > 0;
        _drift.Visible = _driftBar.Visible = shown;
        if (!shown) return;
        var rules = _sim.Content.Ai;
        int percent = me.AiDriftRisk * 100 / rules.DriftRiskFull;
        _driftBar.Value = percent;
        int left = _sim.AiDriftSecondsLeft(_player);
        string drifts = me.AiDrifts > 0 ? $"   ·   dérives : {me.AiDrifts}" : "";
        _drift.Text = left >= 0
            ? $"Risque de dérive : {percent} %, l'IA s'échappe dans {Texts.Duration(left)} à ce rythme{drifts}. Parades : alignement au-dessus de {rules.DriftSafeAlignment}, ou plus de Centre de données ; la Batterie antiaérienne brouille ses Essaims."
            : $"Risque de dérive : {percent} %{(percent > 0 ? ", en baisse" : "")}{drifts}. Il monte dès que l'alignement passe sous {rules.DriftSafeAlignment}.";
    }

    private string Superintelligence(PlayerState me) => _sim.AiChoiceOf(_player) == AiChoice.Unbridled
        ? "Superintelligence débridée : production des unités +25 %, recherche +20 %, Cohésion -5."
        : _sim.AiBenevolent(_player)
            ? "Superintelligence alignée : un conseiller bienveillant, unités et bâtiments -10 %, Cohésion +5."
            : $"Superintelligence alignée, mais l'alignement est sous {_sim.Content.Ai.BenevolentAlignment} : elle ne conseille plus rien.";

    private void ChoiceState(Button b, string key, bool chosen)
    {
        var tech = _sim.Content.Techs[key];
        b.ButtonPressed = chosen;
        string? why = chosen ? "Choisie" : SystemsInfo.QueuedCount(_sim, _player, tech.Index) > 0 ? "Recherche en cours"
            : ChoiceSite(tech) == null ? FirstBlocker(tech) : null;
        b.Disabled = why != null;
        b.TooltipText = $"{tech.Name} : {Texts.CostText(_sim.TechCost(_player, tech))}\n{tech.Description}" + (why != null && !chosen ? $"\nImpossible : {why}" : "");
    }

    private string FirstBlocker(TechDef tech)
    {
        foreach (var e in _sim.Entities)
            if (e.Alive && e.Owner == _player && e.Kind == EntityKind.Building && _sim.BuildingDef(e).Key == tech.Building)
                return !e.IsComplete ? "Centre de données en construction" : _sim.ResearchBlocker(_player, e, tech) ?? "";
        return "il faut un Centre de données";
    }
}
