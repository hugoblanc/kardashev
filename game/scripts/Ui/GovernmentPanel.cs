using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Match;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The Government panel (F4 or the top bar button): decrees, the genius, national cohesion,
/// the Kardashev index and the Planetary project checklist. Shows the local player only.
/// Orders go through the match driver like every other command.
/// </summary>
public sealed partial class GovernmentPanel : PanelContainer
{
    public const int PanelWidth = 1060;

    private readonly Simulation _sim;
    private readonly MatchDriver _driver;
    private readonly int _player;
    private readonly List<Action> _refresh = new();
    private Label _alert = null!;
    /// <summary>Decree option buttons, by decree then option (read by the self-test).</summary>
    public List<Button[]> DecreeButtons { get; } = new();
    public Button HostButton { get; private set; } = null!;

    public GovernmentPanel(Simulation sim, MatchDriver driver, IconFactory icons, int player)
    {
        _sim = sim;
        _driver = driver;
        _player = player;
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = new Vector2(PanelWidth, 0);
        var st = UiTheme.Panel(12);
        st.BgColor = new Color(UiTheme.PanelBg, 0.98f); // the map must not show through the text
        st.ContentMarginLeft = st.ContentMarginRight = 24;
        st.ContentMarginTop = st.ContentMarginBottom = 14;
        AddThemeStyleboxOverride("panel", st);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 12);
        AddChild(root);
        root.AddChild(Header());
        _alert = UiTheme.Label("", 14, UiTheme.Text, true);
        _alert.Visible = false;
        root.AddChild(_alert);
        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 28);
        root.AddChild(columns);
        var left = Column(columns, 540);
        var right = Column(columns, 440);
        BuildCohesion(left);
        BuildDecrees(left);
        BuildEnergy(left);
        BuildGenius(right, icons);
        BuildPlanetary(right);
    }

    public event Action? CloseRequested;

    /// <summary>A running Planetary project, shown here while the panel hides the countdown banners.</summary>
    public void SetAlert(string text, bool foe)
    {
        _alert.Text = text;
        _alert.Visible = text.Length > 0;
        _alert.AddThemeColorOverride("font_color", foe ? UiTheme.Warning : UiTheme.Accent);
    }

    public void Refresh()
    {
        foreach (var r in _refresh) r();
    }

    private Control Header()
    {
        var row = new HBoxContainer();
        var title = UiTheme.Label($"Gouvernement - {Texts.Nation(_sim.Players[_player].Nation)}", 22, UiTheme.Text, true);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(title);
        row.AddChild(UiTheme.Label("F4 ou Échap : fermer", 13, UiTheme.TextDim));
        var close = new Button { Text = "✕", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(34, 30), TooltipText = "Fermer (F4)" };
        close.Pressed += () => CloseRequested?.Invoke();
        row.AddChild(close);
        row.AddThemeConstantOverride("separation", 14);
        return row;
    }

    private static VBoxContainer Column(HBoxContainer into, float width)
    {
        var col = new VBoxContainer { CustomMinimumSize = new Vector2(width, 0) };
        col.AddThemeConstantOverride("separation", 8);
        into.AddChild(col);
        return col;
    }

    private static Label Section(VBoxContainer col, string title)
    {
        var l = UiTheme.Label(title.ToUpperInvariant(), 13, UiTheme.Accent, true);
        col.AddChild(l);
        return l;
    }

    private static Label Wrapped(string text, int size, Color color, float width)
    {
        var l = UiTheme.Label(text, size, color);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    // Cohesion --------------------------------------------------------------------------------------

    private void BuildCohesion(VBoxContainer col)
    {
        Section(col, "Cohésion nationale");
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        col.AddChild(row);
        var value = UiTheme.Label("", 30, UiTheme.Text, true);
        value.CustomMinimumSize = new Vector2(52, 0);
        row.AddChild(value);
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", 4);
        row.AddChild(right);
        var target = UiTheme.Label("", 14, UiTheme.Text);
        right.AddChild(target);
        var sourcesLine = UiTheme.Label("", 13, UiTheme.TextDim);
        right.AddChild(sourcesLine);
        var gauge = new CohesionGauge(_sim, _player) { CustomMinimumSize = new Vector2(0, 16) };
        right.AddChild(gauge);
        var effect = Wrapped("", 13, UiTheme.TextDim, 540);
        col.AddChild(effect);
        var me = _sim.Players[_player];
        _refresh.Add(() =>
        {
            int c = SystemsInfo.Cohesion(me), t = SystemsInfo.CohesionTarget(me);
            value.Text = c.ToString();
            value.AddThemeColorOverride("font_color", SystemsInfo.CohesionColor(_sim, c));
            string trend = t > c ? "Monte vers" : t < c ? "Descend vers" : "Stable à";
            var sources = string.Join(", ", SystemsInfo.CohesionSources(_sim, _player).Select(s => s.Source == "Base" ? $"base {s.Points}" : $"{s.Source.ToLowerInvariant()} {Texts.Signed(s.Points)}"));
            target.Text = $"{trend} {t}, {_sim.Content.Rules.CohesionPointsPerMinute} points par minute";
            sourcesLine.Text = $"Cible {t} = {sources}";
            effect.Text = SystemsInfo.CohesionEffect(_sim, _player);
            gauge.QueueRedraw();
        });
    }

    // Decrees ---------------------------------------------------------------------------------------

    private void BuildDecrees(VBoxContainer col)
    {
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 14);
        head.AddChild(UiTheme.Label("DÉCRETS", 13, UiTheme.Accent, true));
        head.AddChild(UiTheme.Label("effet immédiat sur l'économie, la Cohésion suit petit à petit", 13, UiTheme.TextDim));
        col.AddChild(head);
        foreach (var decree in _sim.Content.Decrees.All) BuildDecree(col, decree);
    }

    private void BuildDecree(VBoxContainer col, DecreeDef decree)
    {
        var head = new HBoxContainer();
        var name = UiTheme.Label(decree.Name, 16, UiTheme.Text, true);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(name);
        var cooldown = UiTheme.Label("", 13, UiTheme.TextDim);
        head.AddChild(cooldown);
        col.AddChild(head);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        col.AddChild(row);
        var buttons = new Button[decree.Options.Length];
        for (int o = 0; o < decree.Options.Length; o++)
        {
            var opt = decree.Options[o];
            int option = o;
            var b = new Button { CustomMinimumSize = new Vector2(174, 98), FocusMode = FocusModeEnum.None, ClipContents = true };
            var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            box.SetAnchorsPreset(LayoutPreset.FullRect);
            box.OffsetLeft = 9; box.OffsetRight = -8; box.OffsetTop = 6; box.OffsetBottom = -4;
            box.AddThemeConstantOverride("separation", 1);
            var title = UiTheme.Label(opt.Name, 14, UiTheme.Text, true);
            title.MouseFilter = MouseFilterEnum.Ignore;
            box.AddChild(title);
            var tag = UiTheme.Label(o == 0 ? "Départ" : SystemsInfo.TagText(opt.Tag), 13, o == 0 ? UiTheme.TextDim : SystemsInfo.TagColor(opt.Tag), true);
            tag.MouseFilter = MouseFilterEnum.Ignore;
            box.AddChild(tag);
            var desc = UiTheme.Label(opt.Description, 13, UiTheme.TextDim);
            desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            desc.MouseFilter = MouseFilterEnum.Ignore;
            box.AddChild(desc);
            b.AddChild(box);
            b.Pressed += () => _driver.Submit(Command.SetDecree(_player, decree.Index, option));
            buttons[o] = b;
            row.AddChild(b);
        }
        DecreeButtons.Add(buttons);

        var me = _sim.Players[_player];
        var active = UiTheme.ButtonBox(new Color(0.07f, 0.24f, 0.32f, 1f), UiTheme.Accent);
        active.SetBorderWidthAll(2);
        _refresh.Add(() =>
        {
            int current = me.DecreeOption(decree.Index);
            int wait = _sim.DecreeCooldownRemaining(_player, decree.Index);
            cooldown.Text = wait > 0 ? $"Modifiable dans {SystemsInfo.Seconds(wait)}" : $"Modifiable maintenant, puis {SystemsInfo.Seconds(decree.CooldownTicks)} d'attente";
            cooldown.AddThemeColorOverride("font_color", wait > 0 ? new Color(1f, 0.75f, 0.4f) : UiTheme.TextDim);
            for (int o = 0; o < buttons.Length; o++)
            {
                var b = buttons[o];
                bool on = o == current;
                if (on) { b.AddThemeStyleboxOverride("disabled", active); b.AddThemeStyleboxOverride("normal", active); }
                else { b.RemoveThemeStyleboxOverride("disabled"); b.RemoveThemeStyleboxOverride("normal"); }
                b.Disabled = on || wait > 0;
                b.Modulate = !on && wait > 0 ? new Color(1, 1, 1, 0.55f) : Colors.White;
                var opt = decree.Options[o];
                b.TooltipText = on ? $"{opt.Name} : en vigueur.\n{opt.Description}"
                    : wait > 0 ? $"{opt.Name}\n{opt.Description}\nChangement possible à la fin du délai (en haut à droite du décret)."
                    : $"{opt.Name}\n{opt.Description}\nClic : adopter ce décret (puis {SystemsInfo.Seconds(decree.CooldownTicks)} avant le prochain changement).";
            }
        });
    }

    // Genius ----------------------------------------------------------------------------------------

    private void BuildGenius(VBoxContainer col, IconFactory icons)
    {
        Section(col, "Génie");
        var genius = _sim.GeniusOf(_player);
        if (genius == null)
        {
            col.AddChild(UiTheme.Label("Votre nation n'a pas de génie.", 14, UiTheme.TextDim));
            HostButton = new Button { Visible = false };
            col.AddChild(HostButton);
            return;
        }
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        col.AddChild(row);
        var portrait = new PanelContainer { CustomMinimumSize = new Vector2(74, 74) };
        var ps = UiTheme.ButtonBox(new Color(0.09f, 0.13f, 0.17f, 1f), new Color(UiTheme.Accent, 0.4f));
        ps.ContentMarginLeft = ps.ContentMarginRight = ps.ContentMarginTop = ps.ContentMarginBottom = 2;
        portrait.AddThemeStyleboxOverride("panel", ps);
        portrait.AddChild(new TextureRect { Texture = icons.Get("genius", _player), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
        row.AddChild(portrait);
        var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        info.AddThemeConstantOverride("separation", 2);
        row.AddChild(info);
        info.AddChild(UiTheme.Label($"{genius.Name}, {genius.Title}", 15, UiTheme.Text, true));
        string age3 = _sim.TopAge >= 3 && genius.Age3Description.Length > 0 ? " " + genius.Age3Description : "";
        string age4 = _sim.TopAge >= 4 && genius.Age4Description.Length > 0 ? " " + genius.Age4Description : "";
        info.AddChild(Wrapped(genius.Description + age3 + age4, 13, UiTheme.TextDim, 350));

        var gaugeRow = new HBoxContainer();
        gaugeRow.AddThemeConstantOverride("separation", 10);
        col.AddChild(gaugeRow);
        var bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(200, 10), MaxValue = _sim.Content.Rules.GeniusGaugeMax, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var bg = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.6f) };
        bg.SetCornerRadiusAll(3);
        var fg = new StyleBoxFlat { BgColor = new Color(0.75f, 0.55f, 1f) };
        fg.SetCornerRadiusAll(3);
        bar.AddThemeStyleboxOverride("background", bg);
        bar.AddThemeStyleboxOverride("fill", fg);
        gaugeRow.AddChild(bar);
        var gaugeText = UiTheme.Label("", 13, UiTheme.Text);
        gaugeRow.AddChild(gaugeText);
        var status = Wrapped("", 13, UiTheme.TextDim, 440);
        col.AddChild(status);
        HostButton = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 34), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        HostButton.AddThemeFontSizeOverride("font_size", 14);
        HostButton.Pressed += () => _driver.Submit(Command.HostGenius(_player));
        col.AddChild(HostButton);

        var me = _sim.Players[_player];
        var rules = _sim.Content.Rules;
        _refresh.Add(() =>
        {
            int gauge = me.GeniusGauge.ToIntFloor();
            bar.Value = me.GeniusHosted ? rules.GeniusGaugeMax : gauge;
            if (me.GeniusHosted)
            {
                gaugeText.Text = "Accueilli : ses effets sont actifs.";
                status.Text = SystemsInfo.SignatureStatus(_sim, _player, genius);
                status.Visible = status.Text.Length > 0;
                HostButton.Visible = false;
                return;
            }
            gaugeText.Text = $"Émergence {gauge}/{rules.GeniusGaugeMax}";
            var lines = new List<string>();
            if (_sim.GeniusBrainDrain(_player)) lines.Add($"Fuite des cerveaux : la jauge est arrêtée tant que la Cohésion reste sous {rules.GeniusBlockedBelowCohesion}.");
            else lines.Add($"La jauge monte d'un point toutes les {SystemsInfo.Duration(rules.GeniusTicksPerPoint)} par Centre de gouvernement, deux fois plus vite si vous parvenez à {SystemsInfo.GeniusCondition(_sim.Content, genius)}" +
                           (_sim.GeniusAccelerated(_player) ? " (c'est le cas)." : " (pas encore)."));
            if (genius.Accelerator == Kardashev.Sim.Content.GeniusCondition.ForestStanding)
                lines.Add(me.StartForest == 0 ? "Aucun arbre autour du Centre de gouvernement au départ : la jauge ne va jamais plus vite."
                          : $"Arbres encore debout autour du Centre de gouvernement : {_sim.ForestStandingPercent(_player)} %.");
            if (_sim.GeniusRefusedBy(_player) is { } choice)
                lines.Add($"{genius.Name} refuse de venir : vous avez choisi {choice.Name}. Le Projet planétaire demande seulement la jauge pleine.");
            else lines.Add("Requis pour le Projet planétaire.");
            status.Text = string.Join("\n", lines);
            status.Visible = true;
            HostButton.Visible = true;
            bool full = gauge >= rules.GeniusGaugeMax;
            HostButton.Text = $"  Accueillir {genius.Name} : {Texts.CostText(genius.HostCost)}  ";
            HostButton.Disabled = !_sim.GeniusCanBeHosted(_player);
            HostButton.TooltipText = _sim.GeniusRefusedBy(_player) is { } refused ? $"{genius.Name} ne viendra pas : vous avez choisi {refused.Name}."
                : !full ? "La jauge d'émergence doit être pleine." : HostButton.Disabled ? $"Ressources insuffisantes : {SystemsInfo.Missing(me, genius.HostCost)}." : "Il reste toute la partie.";
        });
    }

    // Energy, Kardashev, climate --------------------------------------------------------------------

    private void BuildEnergy(VBoxContainer col)
    {
        Section(col, "Énergie et indice Kardashev");
        var k = UiTheme.Label("", 15, UiTheme.Text, true);
        col.AddChild(k);
        var detail = Wrapped("", 13, UiTheme.TextDim, 540);
        col.AddChild(detail);
        var me = _sim.Players[_player];
        var rules = _sim.Content.Rules;
        _refresh.Add(() =>
        {
            k.Text = $"Indice {SystemsInfo.Kardashev(_sim, _player)} sur {SystemsInfo.RequiredIndex(_sim)} requis   ·   {me.EnergyProduced} MW produits   ·   énergie propre {me.CleanEnergyPercent} %";
            var tier = _sim.ClimateTier < _sim.Content.ClimateTiers.Count ? _sim.Content.ClimateTiers[_sim.ClimateTier] : null;
            string next = tier == null ? "tous les paliers sont franchis" : $"prochain palier : {tier.Name} à +{Texts.Number(tier.ThresholdNanoDeg / 1e9)} °C";
            detail.Text = $"Production : fossile {me.EnergyFossil} MW   ·   renouvelable {me.EnergyRenewable} MW   ·   fusion {me.EnergyFusion} MW\n" +
                          $"Projet planétaire : {rules.RequiredMegawatts} MW (indice {SystemsInfo.RequiredIndex(_sim)}). Avec {rules.TransitionCleanPercent} % d'énergie propre, il coûte {Texts.CostText(rules.TransitionCost)} au lieu de {Texts.CostText(rules.PowerCost)}.\n" +
                          $"Climat +{Texts.Number(_sim.ClimateNanoDeg / 1e9, "0.00")} °C, {next}. Votre part du réchauffement : {_sim.ClimateResponsibilityPercent(_player)} %.";
        });
    }

    // Planetary project -----------------------------------------------------------------------------

    private void BuildPlanetary(VBoxContainer col)
    {
        Section(col, SystemsInfo.ProjectOpensOrbit(_sim) ? "Projet planétaire (ouvre l'orbite)" : "Projet planétaire (victoire)");
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", 1);
        col.AddChild(list);
        var rows = new List<(Label Mark, Label Text)>();
        foreach (var _ in SystemsInfo.PlanetaryChecklist(_sim, _player))
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            var mark = UiTheme.Label("", 13, UiTheme.Text, true);
            mark.CustomMinimumSize = new Vector2(16, 0);
            row.AddChild(mark);
            var text = UiTheme.Label("", 13, UiTheme.Text);
            row.AddChild(text);
            list.AddChild(row);
            rows.Add((mark, text));
        }
        var status = Wrapped("", 13, UiTheme.TextDim, 440);
        col.AddChild(status);
        _refresh.Add(() =>
        {
            var items = SystemsInfo.PlanetaryChecklist(_sim, _player);
            for (int i = 0; i < items.Count; i++)
            {
                var (mark, text) = rows[i];
                mark.Text = items[i].Done ? "✓" : "✗";
                mark.AddThemeColorOverride("font_color", items[i].Done ? UiTheme.Good : UiTheme.Warning);
                text.Text = items[i].Label + (items[i].Done || items[i].Progress.Length == 0 ? "" : $"   {items[i].Progress}");
                text.AddThemeColorOverride("font_color", items[i].Done ? UiTheme.TextDim : UiTheme.Text);
            }
            status.Text = PlanetaryStatus(_sim, _player);
        });
    }

    /// <summary>One line on the project: running, blocked by what, or ready and at what cost.</summary>
    public static string PlanetaryStatus(Simulation sim, int player)
    {
        var p = sim.Players[player];
        if (sim.IsOver && sim.Victory == VictoryKind.Planetary && sim.WinningTeam == p.Team) return "Achevé : le pays est passé au type I.";
        if (sim.IsOver) return "La partie est terminée.";
        // Age 4 (lot 4 of plan-technique-age4.md): the Grand Faisceau opens the galaxy, whose victories come with lot 6c.
        if (p.GreatBeamDone)
            return "Achevé : l'orbite, le système solaire et le bras galactique sont ouverts. Gagnez en éliminant chaque adversaire sur toutes ses cartes.";
        if (p.PetalDone && sim.GreatBeamOpensGalaxy)
            return "Achevé : l'orbite et le système solaire sont ouverts. Le Grand Faisceau ouvre ensuite le bras galactique ; gagnez en éliminant chaque adversaire sur toutes ses cartes.";
        if (p.PetalDone && SystemsInfo.HasSolarSystem(sim))
            return "Achevé : l'orbite et le système solaire sont ouverts. Gagnez par le Grand Faisceau, ou en éliminant chaque adversaire sur toutes ses cartes.";
        if (p.PlanetaryDone && SystemsInfo.HasSolarSystem(sim))
            return "Achevé : l'orbite est ouverte. Le Premier Pétale, à L1, ouvre ensuite le système solaire ; gagnez par le Grand Faisceau, ou en éliminant chaque adversaire sur toutes ses cartes.";
        if (p.PlanetaryDone)
            return $"Achevé : l'orbite est ouverte. Gagnez en tenant {SystemsInfo.Duration(sim.Content.PetalCountdownTicks)} votre Premier Pétale à L1, ou en éliminant chaque adversaire sur toutes ses cartes.";
        if (p.PlanetaryActive)
            return SystemsInfo.ProjectOpensOrbit(sim)
                ? $"En cours : l'orbite s'ouvre dans {SystemsInfo.Clock(sim.PlanetaryTicksRemaining(player))} si le Centre spatial tient."
                : $"En cours : victoire dans {SystemsInfo.Clock(sim.PlanetaryTicksRemaining(player))} si le Centre spatial tient.";
        var path = sim.PlanetaryPathFor(player);
        var cost = $"Voie {SystemsInfo.PathName(path)} : {Texts.CostText(sim.PlanetaryCost(player, path))}, {SystemsInfo.Duration(sim.Content.Rules.PlanetaryTicks)} à tenir, l'adversaire est averti.";
        return sim.PlanetaryBlocker(player) is { } blocker ? $"Bloqué : {blocker}. {cost}" : $"Prêt à lancer au Centre spatial. {cost}";
    }
}

/// <summary>The cohesion scale 0-100 with its thresholds, the current value and the target.</summary>
public sealed partial class CohesionGauge : Control
{
    private readonly Simulation _sim;
    private readonly int _player;

    public CohesionGauge(Simulation sim, int player)
    {
        _sim = sim;
        _player = player;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var r = _sim.Content.Rules;
        var me = _sim.Players[_player];
        float w = Size.X, h = 8, y = (Size.Y - h) / 2;
        float X(float v) => w * Mathf.Clamp(v, 0, 100) / 100f;
        DrawRect(new Rect2(0, y, w, h), new Color(0, 0, 0, 0.6f));
        // Zones: riots, strikes, malus, neutral, bonus.
        DrawRect(new Rect2(0, y, X(r.RiotsBelow), h), new Color(0.7f, 0.15f, 0.12f, 0.45f));
        DrawRect(new Rect2(X(r.RiotsBelow), y, X(r.StrikesBelow) - X(r.RiotsBelow), h), new Color(1f, 0.42f, 0.36f, 0.30f));
        DrawRect(new Rect2(X(r.StrikesBelow), y, X(r.CohesionMalusBelow) - X(r.StrikesBelow), h), new Color(1f, 0.75f, 0.4f, 0.22f));
        DrawRect(new Rect2(X(r.CohesionBonusAbove), y, w - X(r.CohesionBonusAbove), h), new Color(0.45f, 0.95f, 0.55f, 0.22f));
        float value = SimBridge.ToFloat(me.Cohesion), target = SimBridge.ToFloat(me.CohesionTarget);
        DrawRect(new Rect2(0, y + 2, X(value), h - 4), SystemsInfo.CohesionColor(_sim, (int)value));
        DrawLine(new Vector2(X(target), y - 4), new Vector2(X(target), y + h + 4), UiTheme.Text, 2);
    }
}
