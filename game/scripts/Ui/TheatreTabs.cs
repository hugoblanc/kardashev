using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// One tab per map of the match (plan-technique-age2.md, section 7), under the Government button: the map's name, a
/// dot per civilisation that holds it (announced to every player when it enters), and its state for the player:
/// shown, held, under attack while hidden, lost, or locked until the Planetary project opens it. A click shows the map;
/// F6 goes to the next one. Only built for a match with more than one map.
/// </summary>
public sealed partial class TheatreTabs : VBoxContainer
{
    /// <summary>A hit on one of ours on a hidden map lights its tab this long.</summary>
    public const double CombatSeconds = 6;

    private sealed record Tab(Button Button, Label State, GridContainer Dots, StyleBoxFlat Box);

    private Simulation _sim = null!;
    private int _player;
    private Func<int> _shown = null!;
    private Func<int, bool> _canShow = null!;
    private readonly List<Tab> _tabs = new();
    private readonly Dictionary<int, double> _hitAt = new();
    private double _refresh;

    public void Init(Simulation sim, int player, Func<int> shown, Func<int, bool> canShow, Action<int> show)
    {
        _sim = sim;
        _player = player;
        _shown = shown;
        _canShow = canShow;
        Name = "TheatreTabs";
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 4);
        for (int t = 0; t < sim.Theatres.Count; t++)
        {
            int theatre = t;
            var tab = NewTab(sim.Theatres[t].Def.Name);
            tab.Button.Pressed += () => show(theatre);
            _tabs.Add(tab);
            AddChild(tab.Button);
        }
        Refresh();
    }

    public Button TabButton(int theatre) => _tabs[theatre].Button;

    /// <summary>
    /// A control just right of the map's tab (the governor's gear), hung on the tab so that the column keeps the width of
    /// the buttons above it.
    /// </summary>
    public void AddBeside(int theatre, Control control, int gap)
    {
        var tab = _tabs[theatre].Button;
        control.Position = new Vector2(tab.CustomMinimumSize.X + gap, 0);
        tab.AddChild(control);
    }
    /// <summary>The state word under the map's name ("affichée", "perdue", "attaquée"...), read by the self-test.</summary>
    public string StateOf(int theatre)
    {
        Refresh();
        return _tabs[theatre].State.Text;
    }

    /// <summary>One of ours was hit on this map: its tab lights up at once while the map is hidden.</summary>
    public void NoteHit(int theatre)
    {
        _hitAt[theatre] = Now;
        Refresh();
    }

    public bool UnderAttack(int theatre) => theatre != _shown() && _hitAt.TryGetValue(theatre, out var at) && Now - at < CombatSeconds;

    private static double Now => Time.GetTicksMsec() / 1000.0;

    public override void _Process(double delta)
    {
        _refresh -= delta;
        if (_refresh > 0) return;
        _refresh = 0.2;
        Refresh();
    }

    private static Tab NewTab(string name)
    {
        var button = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(160, 40), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        var box = UiTheme.ButtonBox(new Color(0.06f, 0.09f, 0.12f, 0.92f), new Color(1, 1, 1, 0.12f));
        foreach (var style in new[] { "normal", "hover", "pressed", "disabled" }) button.AddThemeStyleboxOverride(style, box);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        row.OffsetLeft = 10;
        row.OffsetRight = -8;
        row.AddThemeConstantOverride("separation", 6);
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = AlignmentMode.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", -3);
        var title = UiTheme.Label(name, 15, UiTheme.Text, true);
        title.MouseFilter = MouseFilterEnum.Ignore;
        col.AddChild(title);
        var state = UiTheme.Label("", UiTheme.MinTextSize, UiTheme.TextDim);
        state.MouseFilter = MouseFilterEnum.Ignore;
        col.AddChild(state);
        row.AddChild(col);
        var dots = new GridContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(dots);
        button.AddChild(row);
        return new Tab(button, state, dots, box);
    }

    private void Refresh()
    {
        if (_sim == null) return;
        var me = _sim.Players[_player];
        for (int t = 0; t < _tabs.Count; t++)
        {
            var tab = _tabs[t];
            bool shown = t == _shown(), held = me.InTheatre(t), open = _canShow(t), attacked = held && UnderAttack(t);
            string e = Ending(t);
            string state = shown ? $"affiché{e}" : attacked ? $"attaqué{e} !" : !open ? $"verrouillé{e}" : held || _sim.IsSandbox || me.Defeated || _sim.IsOver ? "" : $"perdu{e}";
            if (shown && !held && !_sim.IsSandbox && !me.Defeated && !_sim.IsOver) state = $"perdu{e}, affiché{e}";
            tab.State.Text = state;
            tab.State.AddThemeColorOverride("font_color", attacked ? UiTheme.Warning : state.StartsWith("perdu") ? new Color(1f, 0.7f, 0.6f) : shown ? UiTheme.Accent : UiTheme.TextDim);
            tab.State.Visible = state.Length > 0;
            tab.Button.Disabled = !open;
            tab.Button.Modulate = open ? Colors.White : new Color(1, 1, 1, 0.55f);
            bool blink = attacked && (int)(Now * 2) % 2 == 0;
            tab.Box.BorderColor = shown ? UiTheme.Accent : blink ? UiTheme.Warning : attacked ? new Color(UiTheme.Warning, 0.6f) : new Color(1, 1, 1, 0.12f);
            tab.Box.SetBorderWidthAll(shown || attacked ? 2 : 1);
            UpdateDots(tab.Dots, t);
            tab.Button.TooltipText = Tooltip(t, held, open);
        }
    }

    /// <summary>Feminine ending of the words about a map: « Système solaire » and « Bras galactique » are masculine, the Earth and the orbit feminine.</summary>
    private string Ending(int theatre) => _sim.Theatres[theatre].Def.Key is GameContent.SolarTheatre or GameContent.GalaxyTheatre ? "" : "e";

    /// <summary>
    /// Civilisations holding the map: entering a map is announced to every player, so this reveals nothing. One row of
    /// squares up to three holders, two rows beyond (smaller past four), so that none runs under the governor's gear.
    /// </summary>
    private void UpdateDots(GridContainer dots, int theatre)
    {
        var holders = _sim.Players.Where(p => !p.Defeated && p.InTheatre(theatre)).Select(p => p.Index).ToList();
        bool twoRows = holders.Count > 3, small = holders.Count > 4;
        dots.Columns = Math.Max(1, twoRows ? (holders.Count + 1) / 2 : holders.Count);
        dots.AddThemeConstantOverride("h_separation", small ? 2 : 3);
        dots.AddThemeConstantOverride("v_separation", 2);
        while (dots.GetChildCount() < holders.Count)
            dots.AddChild(new ColorRect { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter });
        foreach (var square in dots.GetChildren().OfType<ColorRect>()) square.CustomMinimumSize = Vector2.One * (small ? 6 : 8);
        for (int i = 0; i < dots.GetChildCount(); i++)
        {
            var dot = (ColorRect)dots.GetChild(i);
            dot.Visible = i < holders.Count;
            if (dot.Visible) dot.Color = Palette.TeamColor(holders[i]).Lightened(0.15f);
        }
    }

    private string Tooltip(int theatre, bool held, bool open)
    {
        var def = _sim.Theatres[theatre].Def;
        var holders = _sim.Players.Where(p => !p.Defeated && p.InTheatre(theatre)).Select(p => Texts.PlayerName(_sim, p.Index, _player)).ToList();
        string who = holders.Count > 0 ? $"Présents : {string.Join(", ", holders)}." : "Personne n'y est encore.";
        string e = Ending(theatre), pronoun = e == "" ? "le" : "la";
        if (!open) return $"{def.Name} : verrouillé{e}.\n{UnlockHint(def.Key)}\n{who}";
        string anchor = _sim.Content.Buildings.Contains(def.AnchorBuilding) ? _sim.Content.Buildings[def.AnchorBuilding].Name : "ancre";
        string state = held || _sim.IsSandbox
            ? $"Vous {pronoun} tenez tant que votre {anchor} tient."
            : $"Perdu{e} : vous n'y avez plus de {anchor}. {ReturnHint(_sim, _player, def.Key)}";
        var eco = _sim.Players[_player].EconomyIn(theatre);
        string figures = held ? $"\nPopulation {eco.PopUsed} / {eco.PopCap}   Énergie {eco.EnergyProduced} / {eco.EnergyConsumed} MW" : "";
        return $"{def.Name}   (clic ou F6 : changer de carte)\n{state}\n{who}{figures}";
    }

    /// <summary>How a locked map opens: the Planetary project for the orbit, the First Petal for the solar system, the Grand Faisceau for the galaxy.</summary>
    public static string UnlockHint(string theatreKey) => theatreKey switch
    {
        GameContent.SolarTheatre => "Achevez le Premier Pétale en orbite pour y entrer avec une Forge stellaire et deux Essaims de construction.",
        GameContent.GalaxyTheatre => "Achevez le Grand Faisceau dans le système solaire pour y entrer.",
        _ => "Achevez le Projet planétaire au Centre spatial pour y entrer avec un Dock orbital et deux Cargos.",
    };

    /// <summary>
    /// How to come back to a lost map (section 3.7 of the age 2 plan, section 2.2 of the age 3 design), from the maps the
    /// player still holds: the orbit by a Station module from the Earth or a Return shuttle from the system; the system
    /// by a Swarm seed from the orbit or a Vaisseau de retour from the galaxy; the Earth by a Return capsule from the orbit;
    /// the galaxy by a Galactic seed from the system (lot 4 of plan-technique-age4.md). A player left with a farther map
    /// alone takes the nearer ones back first. The two-step hints break before « puis »: on one line the message reached
    /// the Great Beam label at 1280x720.
    /// </summary>
    public static string ReturnHint(Simulation sim, int player, string theatreKey)
    {
        var p = sim.Players[player];
        bool Holds(string key) => sim.TheatreIndex(key) is var t and >= 0 && p.InTheatre(t);
        bool earth = p.InTheatre(Simulation.Ground), orbit = Holds(GameContent.OrbitTheatre), system = Holds(GameContent.SolarTheatre);
        bool galaxy = Holds(GameContent.GalaxyTheatre);
        const string module = "un Module de station (Pas de tir, sur Terre)", shuttle = "une Navette de retour (Forge stellaire)";
        const string ship = "un Vaisseau de retour (Citadelle)", galacticSeed = "une Graine galactique (Forge stellaire)";
        return theatreKey switch
        {
            GameContent.GalaxyTheatre when system => $"Pour y revenir : {galacticSeed}.",
            GameContent.GalaxyTheatre when orbit => $"Pour y revenir : une Graine d'essaim (Dock orbital),\npuis {galacticSeed}.",
            GameContent.GalaxyTheatre => $"Pour y revenir : reprenez d'abord le système, puis {galacticSeed}.",
            GameContent.SolarTheatre when galaxy && orbit => $"Pour y revenir : une Graine d'essaim (Dock orbital) ou {ship}.",
            GameContent.SolarTheatre when galaxy => $"Pour y revenir : {ship}.",
            GameContent.OrbitTheatre when galaxy && !earth && !system => $"Pour y revenir : {ship},\npuis {shuttle}.",
            GameContent.GroundTheatre when galaxy && !orbit && !system => $"Pour y revenir : {ship},\npuis {shuttle}, puis une Capsule.",
            GameContent.OrbitTheatre when earth && system => $"Pour y revenir : {module} ou {shuttle}.",
            GameContent.OrbitTheatre when system => $"Pour y revenir : {shuttle}.",
            GameContent.OrbitTheatre => $"Pour y revenir : {module}.",
            GameContent.SolarTheatre when orbit || !earth => "Pour y revenir : une Graine d'essaim (Dock orbital).",
            GameContent.SolarTheatre => $"Pour y revenir : {module},\npuis une Graine d'essaim (Dock orbital).",
            GameContent.GroundTheatre when orbit || !system => "Pour y revenir : une Capsule de retour (Dock orbital).",
            GameContent.GroundTheatre => $"Pour y revenir : {shuttle},\npuis une Capsule de retour (Dock orbital).",
            _ => "",
        };
    }
}
