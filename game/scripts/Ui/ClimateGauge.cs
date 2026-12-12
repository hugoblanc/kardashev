using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The shared climate in the top bar: a gauge with the three tiers, a detail panel on hover (what warms,
/// what each tier does to everyone, when the next one comes, who is to blame) and an alert when a tier falls.
/// Of the opponents it only shows their share of the warming, as the design wants (GDD, "Climat partagé").
/// </summary>
public sealed partial class ClimateGauge : HBoxContainer
{
    public static readonly Color Hot = new(1f, 0.56f, 0.30f);
    private static readonly Color[] TierColorsByTier = [new(1f, 0.82f, 0.45f), Hot, new(1f, 0.42f, 0.32f), new(0.95f, 0.25f, 0.25f)];
    private const double ScaleMin = 1.0, ScaleMax = 3.0;
    private const int RateWindowTicks = 60 * Simulation.TicksPerSecond;
    private const int AlertTicks = 12 * Simulation.TicksPerSecond;
    private const float DetailsWidth = 470;

    private static Color TierColor(int tier) => TierColorsByTier[System.Math.Min(tier, TierColorsByTier.Length - 1)];

    private Simulation _sim = null!;
    private int _player;
    private Label _value = null!, _tierName = null!;
    private Control _bar = null!;
    private PanelContainer _details = null!;
    private VBoxContainer _detailsBody = null!;
    private Control _alert = null!;
    private Label _alertTitle = null!, _alertEffect = null!;
    private readonly Queue<(int Tick, long Nano)> _history = new();
    private int _shownTier;
    private int _lastTracked = -1;
    private int _alertTick = -AlertTicks;
    private bool _hovered;
    private double _refresh;

    /// <summary>Keeps the detail panel open without the mouse (captures, tests).</summary>
    public bool DetailsPinned { get; set; }
    public bool DetailsVisible => _details.Visible;
    public bool AlertVisible => _alert.Visible;

    /// <summary><paramref name="host"/> is a full-screen control that receives the detail panel and the alert.</summary>
    public void Init(Simulation sim, int player, Control host)
    {
        _sim = sim;
        _player = player;
        _shownTier = sim.ClimateTier;
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.Help;
        AddThemeConstantOverride("separation", 7);
        MouseEntered += () => _hovered = true;
        MouseExited += () => _hovered = false;

        var dot = new Panel { CustomMinimumSize = new Vector2(10, 10), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        var ds = new StyleBoxFlat { BgColor = Hot };
        ds.SetCornerRadiusAll(5);
        dot.AddThemeStyleboxOverride("panel", ds);
        AddChild(dot);
        AddChild(UiTheme.Label("Climat", 14, UiTheme.TextDim));
        _value = UiTheme.Label("", 16, UiTheme.Text, true);
        _value.CustomMinimumSize = new Vector2(70, 0);
        AddChild(_value);
        _bar = new Control { CustomMinimumSize = new Vector2(118, 14), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        _bar.Draw += DrawBar;
        AddChild(_bar);
        _tierName = UiTheme.Label("", 13, Hot, true);
        AddChild(_tierName);

        BuildDetails(host);
        BuildAlert(host);
        UpdateBar();
    }

    public override void _Process(double delta)
    {
        if (_sim == null) return;
        Track();
        UpdateBar();
        if (_sim.ClimateTier > _shownTier)
        {
            _shownTier = _sim.ClimateTier;
            ShowAlert(_shownTier - 1);
        }
        UpdateAlert();
        _details.Visible = _hovered || DetailsPinned;
        // The panel says it all, and the alert would sit on top of it.
        if (_details.Visible) _alert.Visible = false;
        if (!_details.Visible) { _refresh = 0; return; }
        _refresh -= delta;
        if (_refresh <= 0)
        {
            _refresh = 0.5;
            FillDetails();
        }
        PlaceDetails();
    }

    private double Degrees => _sim.ClimateNanoDeg / 1e9;

    private void Track()
    {
        if (_lastTracked == _sim.Tick) return;
        _lastTracked = _sim.Tick;
        _history.Enqueue((_sim.Tick, _sim.ClimateNanoDeg));
        while (_history.Count > 2 && _sim.Tick - _history.Peek().Tick > RateWindowTicks) _history.Dequeue();
    }

    /// <summary>Degrees per minute over the last minute of game, or null while the window is too short.</summary>
    private double? RatePerMinute()
    {
        if (_history.Count < 2) return null;
        var a = _history.Peek();
        int ticks = _sim.Tick - a.Tick;
        if (ticks < 10 * Simulation.TicksPerSecond) return null;
        return (_sim.ClimateNanoDeg - a.Nano) / 1e9 / ticks * Simulation.TicksPerSecond * 60;
    }

    // Gauge ------------------------------------------------------------------------------------------------

    private void UpdateBar()
    {
        int tier = _sim.ClimateTier;
        _value.Text = StatChart.Degrees(Degrees);
        _value.AddThemeColorOverride("font_color", tier == 0 ? UiTheme.Text : TierColor(tier));
        _tierName.Text = tier == 0 ? "" : _sim.Content.ClimateTiers[tier - 1].Name;
        _tierName.AddThemeColorOverride("font_color", TierColor(tier));
        _tierName.Visible = tier > 0;
        _bar.QueueRedraw();
    }

    private static float Fraction(double deg) => (float)Mathf.Clamp((deg - ScaleMin) / (ScaleMax - ScaleMin), 0, 1);

    private void DrawBar()
    {
        var size = _bar.Size;
        var track = new Rect2(0, 3, size.X, size.Y - 6);
        var bg = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.55f), BorderColor = new Color(1, 1, 1, 0.14f) };
        bg.SetBorderWidthAll(1);
        bg.SetCornerRadiusAll(4);
        _bar.DrawStyleBox(bg, track);
        int tier = _sim.ClimateTier;
        float fill = Fraction(Degrees) * track.Size.X;
        if (fill > 1)
        {
            var fs = new StyleBoxFlat { BgColor = TierColor(tier) };
            fs.SetCornerRadiusAll(4);
            _bar.DrawStyleBox(fs, new Rect2(track.Position, new Vector2(fill, track.Size.Y)));
        }
        for (int t = 0; t < _sim.Content.ClimateTiers.Count; t++)
        {
            float x = Fraction(_sim.Content.ClimateTiers[t].ThresholdNanoDeg / 1e9) * size.X;
            var c = t < tier ? Colors.White : new Color(1, 1, 1, 0.45f);
            _bar.DrawLine(new Vector2(x, 0), new Vector2(x, size.Y), c, 2);
        }
        // A tier just fell: the gauge blinks while the alert is up.
        if (!_sim.IsOver && _sim.Tick - _alertTick < AlertTicks && (_sim.Tick / 8) % 2 == 0)
            _bar.DrawRect(new Rect2(-1, 1, size.X + 2, size.Y - 2), new Color(Hot, 0.9f), false, 2);
    }

    // Detail panel -------------------------------------------------------------------------------------------

    private void BuildDetails(Control host)
    {
        _details = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false, CustomMinimumSize = new Vector2(DetailsWidth, 0) };
        var st = UiTheme.Panel(10);
        st.ContentMarginLeft = st.ContentMarginRight = 18;
        st.ContentMarginTop = st.ContentMarginBottom = 14;
        st.BorderColor = new Color(Hot, 0.55f);
        st.BgColor = new Color(0.045f, 0.065f, 0.09f, 0.97f);
        _details.AddThemeStyleboxOverride("panel", st);
        _detailsBody = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _detailsBody.AddThemeConstantOverride("separation", 5);
        _details.AddChild(_detailsBody);
        // Built with the top bar, before the rest of the HUD: drawn above the panels and messages added later.
        _details.ZIndex = 10;
        host.AddChild(_details);
    }

    private void PlaceDetails()
    {
        var vp = GetViewportRect().Size;
        var rect = GetGlobalRect();
        float w = _details.Size.X;
        float x = Mathf.Clamp(rect.GetCenter().X - w / 2, 8, vp.X - w - 8);
        _details.GlobalPosition = new Vector2(x, rect.End.Y + 16);
    }

    private void FillDetails()
    {
        foreach (var c in _detailsBody.GetChildren()) { _detailsBody.RemoveChild(c); c.QueueFree(); }
        int tier = _sim.ClimateTier;
        var tiers = _sim.Content.ClimateTiers;

        Add(UiTheme.Label($"Climat mondial : {StatChart.Degrees(Degrees)}", 18, tier == 0 ? UiTheme.Text : TierColor(tier), true));
        Add(Wrapped("Une seule jauge pour toute la planète : chaque pays subit les paliers franchis, qu'il ait pollué ou non.", 13, UiTheme.TextDim));

        Add(Section("Paliers"));
        for (int t = 0; t < tiers.Count; t++) Add(TierRow(t, t < tier));
        Add(Wrapped(Outlook(), 13, UiTheme.Text));

        if (Disasters() is { } disasters)
        {
            Add(Section("Catastrophes de cette carte"));
            Add(Wrapped(disasters, 13, UiTheme.Text));
            Add(Wrapped(DisasterInfo.LiabilityRule(_sim), 13, UiTheme.TextDim));
        }

        Add(Section("Ce qui le fait monter"));
        Add(Wrapped(Causes(), 13, UiTheme.TextDim));
        Add(Wrapped(MyEmissions(), 13, UiTheme.Text));

        Add(Section("Part du réchauffement depuis le début"));
        foreach (var p in _sim.Players) Add(BlameRow(p));
        Add(Wrapped("Celui qui pollue garde seul le gain ; tout le monde paie la facture, lui plus que les autres.", 13, UiTheme.TextDim));
    }

    /// <summary>A country's share of the warming, and of the disasters' harm where they strike (the polluter pays); read by the self-test.</summary>
    public string BlameText(int player) =>
        $"{_sim.ClimateResponsibilityPercent(player)} %" + (_sim.DisastersOfMap.Any() ? $"  ·  dégâts {_sim.DisasterLiabilityPercent(player)} %" : "");

    private void Add(Control c) => _detailsBody.AddChild(c);

    /// <summary>The disasters of this map, how often and how hard at the climate reached, and the next one (biomes v2).</summary>
    private string? Disasters()
    {
        var kinds = System.Linq.Enumerable.ToList(_sim.DisastersOfMap);
        if (kinds.Count == 0) return null;
        var rules = _sim.Content.DisasterRules;
        int tier = _sim.ClimateTier;
        string names = string.Join(", ", System.Linq.Enumerable.Select(kinds, d => d.Name.ToLowerInvariant()));
        string next = _sim.Disaster is { } now ? $"{now.Name} en cours." : _sim.NextDisasterTick > _sim.Tick
            ? $"Prochaine alerte dans {SystemsInfo.Duration(_sim.NextDisasterTick - _sim.Tick)} environ." : "";
        return $"{char.ToUpperInvariant(names[0])}{names[1..]} : une toutes les {SystemsInfo.Duration(rules.Interval(tier))}, gravité x{Texts.Number(rules.Severity(tier) / 100.0)} à ce climat"
               + $" (x{Texts.Number(rules.Severity(rules.SeverityPercent.Length - 1) / 100.0)} au dernier palier). Une alerte prévient {SystemsInfo.Seconds(rules.WarningTicks)} avant. {next}";
    }

    private static Label Section(string title)
    {
        var l = UiTheme.Label(title, 14, UiTheme.Accent, true);
        l.CustomMinimumSize = new Vector2(0, 26);
        l.VerticalAlignment = VerticalAlignment.Bottom;
        return l;
    }

    private static Label Wrapped(string text, int size, Color color)
    {
        var l = UiTheme.Label(text, size, color);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(DetailsWidth - 36, 0);
        return l;
    }

    private Control TierRow(int t, bool reached)
    {
        var def = _sim.Content.ClimateTiers[t];
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 10);
        var mark = UiTheme.Label(reached ? "✓" : "○", 15, reached ? TierColor(t + 1) : UiTheme.TextDim, true);
        mark.CustomMinimumSize = new Vector2(16, 0);
        mark.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        row.AddChild(mark);
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 0);
        string head = $"{TierDegrees(def)}  {def.Name}" + (reached ? "  (franchi)" : "");
        col.AddChild(UiTheme.Label(head, 14, reached ? TierColor(t + 1) : UiTheme.Text, true));
        var effect = UiTheme.Label(TierEffect(t), 13, UiTheme.TextDim);
        effect.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        effect.CustomMinimumSize = new Vector2(DetailsWidth - 62, 0);
        col.AddChild(effect);
        row.AddChild(col);
        return row;
    }

    public static string TierDegrees(ClimateTierDef def) => "+" + Texts.Number(def.ThresholdNanoDeg / 1e9, "0.0") + " °C";

    /// <summary>
    /// The content's description without its "+1,5 °C :" prefix, plus the way to soften farm losses
    /// when this tier makes them worse.
    /// </summary>
    private string TierEffect(int t)
    {
        var tiers = _sim.Content.ClimateTiers;
        var def = tiers[t];
        string text = def.Description;
        int colon = text.IndexOf(": ", System.StringComparison.Ordinal);
        if (colon >= 0) text = text[(colon + 2)..];
        if (text.Length > 0) text = char.ToUpperInvariant(text[0]) + text[1..];
        bool worseFarms = def.FarmPenalty > (t > 0 ? tiers[t - 1].FarmPenalty : 0);
        if (worseFarms && Resilience() is { } tech) text += $" Atténuation : {tech}.";
        return text;
    }

    private string? Resilience()
    {
        // What this player still has or can get: a rival upgrade it ruled out is not an option any more.
        var parts = _sim.Content.Techs.All.Where(t => _sim.ExcludedBy(_player, t) == null)
            .Select(t => (t.Name, Value: t.Modifiers.Where(m => m.Stat == Stat.ClimateFarmResilience).Sum(m => m.Value)))
            .Where(t => t.Value > 0).Select(t => $"{t.Name} -{t.Value} %").ToList();
        return parts.Count == 0 ? null : string.Join(", ", parts) + " sur ces pertes";
    }

    private string Outlook()
    {
        int tier = _sim.ClimateTier;
        var tiers = _sim.Content.ClimateTiers;
        string reached = tier == 0 ? "Aucun palier atteint." : $"Palier atteint : {tiers[tier - 1].Name} ({tier} sur {tiers.Count}).";
        if (tier >= tiers.Count) return reached + " Tous les paliers sont franchis.";
        if (RatePerMinute() is not { } rate) return reached + " Prochain palier : estimation en cours.";
        if (rate < 0.0005) return reached + " Le climat est stable : aucun nouveau palier en vue tant que personne n'émet de CO2.";
        var next = tiers[tier];
        double minutes = (next.ThresholdNanoDeg / 1e9 - Degrees) / rate;
        return reached + $" Au rythme mondial actuel, prochain palier ({next.Name}) dans {Duration(minutes)}.";
    }

    /// <summary>
    /// Rounded on purpose: the exact world rate minus the player's own would count the opponent's power plants,
    /// and the design only shows each country's share of the blame.
    /// </summary>
    private static string Duration(double minutes) =>
        minutes < 2 ? "moins de 2 min" : minutes < 10 ? $"environ {System.Math.Round(minutes)} min"
        : minutes < 90 ? $"environ {System.Math.Round(minutes / 5) * 5} min" : "plus d'une heure de jeu";

    private string Causes()
    {
        var emitters = _sim.Content.Buildings.All.Where(b => b.EmissionsMilliDegPerMinute > 0).ToList();
        var parts = emitters.Select(b => $"chaque {b.Name.ToLowerInvariant()} en service ajoute +{Texts.Number(b.EmissionsMilliDegPerMinute / 1000.0, "0.00#")} °C par minute");
        string text = "Les combustibles brûlés : " + string.Join(", ", parts) + ".";
        var boosters = _sim.Content.Techs.All.Where(t => t.Modifiers.Any(m => m.Stat == Stat.Emissions && m.Value > 0)).ToList();
        foreach (var t in boosters)
            text += $" {t.Name} : émissions +{t.Modifiers.First(m => m.Stat == Stat.Emissions).Value} %.";
        return text + " Parcs solaires et fusion n'émettent rien.";
    }

    /// <summary>The player's own emitting buildings right now (never the opponent's: those stay hidden).</summary>
    private string MyEmissions()
    {
        int count = 0;
        long milli = 0;
        var me = _sim.Players[_player];
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || e.Owner != _player || e.Kind != EntityKind.Building || !e.IsComplete || e.IsOnStrike(_sim.Tick)) continue;
            int m = _sim.BuildingDef(e).EmissionsMilliDegPerMinute;
            if (m <= 0) continue;
            count++;
            milli += m;
        }
        if (count == 0) return "Vous : aucune installation émettrice en service.";
        double perMinute = milli * System.Math.Max(0, 100 + me.Modifier(Stat.Emissions)) / 100.0 / 1000.0;
        return $"Vous : {count} installation{(count > 1 ? "s" : "")} émettrice{(count > 1 ? "s" : "")} en service, +{Texts.Number(perMinute, "0.000")} °C par minute.";
    }

    private Control BlameRow(PlayerState p)
    {
        int share = _sim.ClimateResponsibilityPercent(p.Index);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 10);
        var color = Palette.TeamColor(p.Index).Lightened(0.3f);
        var name = UiTheme.Label(Texts.Nation(p.Nation) + (p.Index == _player ? " (vous)" : ""), 14, color, true);
        name.CustomMinimumSize = new Vector2(150, 0);
        row.AddChild(name);
        var bar = new Control { CustomMinimumSize = new Vector2(_sim.DisastersOfMap.Any() ? 120 : 220, 12), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        bar.Draw += () =>
        {
            bar.DrawRect(new Rect2(Vector2.Zero, bar.Size), new Color(0, 0, 0, 0.5f));
            bar.DrawRect(new Rect2(Vector2.Zero, new Vector2(bar.Size.X * share / 100f, bar.Size.Y)), Palette.TeamColor(p.Index));
        };
        row.AddChild(bar);
        row.AddChild(UiTheme.Label(BlameText(p.Index), 14, UiTheme.Text, true));
        return row;
    }

    // Alert --------------------------------------------------------------------------------------------------

    private void BuildAlert(Control host)
    {
        var holder = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        holder.SetAnchorsPreset(LayoutPreset.TopWide);
        holder.OffsetTop = 128;
        holder.OffsetBottom = 220;
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        var st = UiTheme.Panel(10);
        st.ContentMarginLeft = st.ContentMarginRight = 26;
        st.ContentMarginTop = st.ContentMarginBottom = 10;
        st.BorderColor = Hot;
        st.SetBorderWidthAll(2);
        panel.AddThemeStyleboxOverride("panel", st);
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 2);
        _alertTitle = UiTheme.Label("", 20, Hot, true);
        _alertTitle.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(_alertTitle);
        _alertEffect = UiTheme.Label("", 14, UiTheme.Text);
        _alertEffect.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(_alertEffect);
        var hint = UiTheme.Label("Survolez la jauge Climat en haut de l'écran pour tout comprendre.", 13, UiTheme.TextDim);
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(hint);
        panel.AddChild(col);
        holder.AddChild(panel);
        holder.ZIndex = 5;
        host.AddChild(holder);
        _alert = holder;
    }

    private void ShowAlert(int tierIndex)
    {
        var def = _sim.Content.ClimateTiers[tierIndex];
        _alertTitle.Text = $"Palier climatique franchi : {TierDegrees(def)}, {def.Name}";
        _alertEffect.Text = TierEffect(tierIndex).Replace(" Atténuation", "\nAtténuation");
        _alertTick = _sim.Tick;
    }

    /// <summary>The alert lasts in game time, so a pause keeps it on screen.</summary>
    private void UpdateAlert()
    {
        int age = _sim.Tick - _alertTick;
        _alert.Visible = age < AlertTicks && !_sim.IsOver;
        if (_alert.Visible) _alert.Modulate = new Color(1, 1, 1, Mathf.Clamp((AlertTicks - age) / (float)Simulation.TicksPerSecond, 0, 1));
    }
}
