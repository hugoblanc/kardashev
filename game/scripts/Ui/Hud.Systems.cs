using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The age 1 systems in the HUD: research and launch buttons, the Planetary project, the Government panel,
/// the countdown banners and the "Prochaine étape" objective. Everything shown is the local player's own
/// state, except a running Planetary project, which the rules announce to every player.
/// </summary>
public sealed partial class Hud
{
    private Label _cohesion = null!, _kardashev = null!;
    private Control _cohesionBox = null!, _kardashevBox = null!;
    private Button _govButton = null!;
    private VBoxContainer _topColumn = null!;
    private GovernmentPanel _government = null!;
    private PanelContainer _guide = null!;
    private Label _guideHeader = null!, _guideText = null!, _guideDetail = null!;
    private GuideStep? _guideStep;
    private readonly Dictionary<int, (PanelContainer Panel, Label Text, ProgressBar Bar)> _countdowns = new();

    public bool GovernmentVisible => _government.Visible;
    public GovernmentPanel Government => _government;
    public Button GovernmentButton => _govButton;
    public GuideStep? GuideShown => _guideStep;
    public Control GuideCard => _guide;
    /// <summary>Countdown banners on screen, by player (read by the self-test).</summary>
    public IReadOnlyCollection<int> CountdownsShown => _countdowns.Where(c => c.Value.Panel.Visible).Select(c => c.Key).ToList();

    // Top bar ---------------------------------------------------------------------------------------

    /// <summary>Top left, under the idle counters, facing the objective card: always in sight, never in the way.</summary>
    private void BuildGovernmentButton()
    {
        _govButton = new Button { Text = "Gouvernement (F4)", FocusMode = FocusModeEnum.None, TooltipText = "Décrets, génie, cohésion, indice Kardashev et Projet planétaire (F4)" };
        _govButton.AddThemeFontSizeOverride("font_size", 14);
        _govButton.CustomMinimumSize = new Vector2(IdleButtonWidth, 36);
        _govButton.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _govButton.Pressed += ToggleGovernment;
        _leftColumn.AddChild(_govButton);
    }

    private void UpdateSystemsTopBar()
    {
        var me = _sim.Players[_player];
        int c = SystemsInfo.Cohesion(me), t = SystemsInfo.CohesionTarget(me);
        _cohesion.Text = t == c ? c.ToString() : $"{c} {(t > c ? "↗" : "↘")} {t}";
        _cohesion.AddThemeColorOverride("font_color", SystemsInfo.CohesionColor(_sim, c));
        _kardashev.Text = SystemsInfo.Kardashev(_sim, _player);
        // The genius waits for the player: the button says so.
        bool genius = _sim.GeniusCanBeHosted(_player);
        _govButton.Text = genius ? "Gouvernement (F4) : génie prêt !" : "Gouvernement (F4)";
        _govButton.AddThemeColorOverride("font_color", genius ? UiTheme.Credits : UiTheme.Text);
    }

    private string CohesionTip()
    {
        var me = _sim.Players[_player];
        var sources = string.Join(", ", SystemsInfo.CohesionSources(_sim, _player).Select(s => $"{s.Source} {(s.Source == "Base" ? s.Points.ToString() : Texts.Signed(s.Points))}"));
        return "Cohésion nationale (0 à 100)\n" +
               $"Actuelle {SystemsInfo.Cohesion(me)}, cible {SystemsInfo.CohesionTarget(me)} : elle s'en approche de {_sim.Content.Rules.CohesionPointsPerMinute} points par minute.\n" +
               $"Cible = {sources}.\n" +
               SystemsInfo.CohesionEffect(_sim, _player) + "\n" +
               $"Sous {_sim.Content.Rules.StrikesBelow} : grèves et fuite des cerveaux (génie bloqué). Sous {_sim.Content.Rules.RiotsBelow} : émeutes.\nDécrets dans Gouvernement (F4).";
    }

    private string KardashevTip()
    {
        var me = _sim.Players[_player];
        var rules = _sim.Content.Rules;
        // Age 4: the stars the team holds decide it alone (lot 4 of plan-technique-age4.md, section 3.4), the total and the
        // threshold only here, never in the bar (design-age4-galactique.md, section 3.3).
        if (_sim.StarsHeld(_player) is var stars and > 0)
            return "Indice Kardashev (échelle de la civilisation)\n" +
                   $"Calculé sur les étoiles tenues par votre camp : {stars} sur {_sim.GalaxyStars} étoiles du bras galactique donnent {SystemsInfo.Kardashev(_sim, _player)}.\n" +
                   $"{_sim.TypeIIIThreshold} étoiles tenues donnent 3,00 : le type III. L'échelle est logarithmique, chaque étoile de plus compte peu.";
        // Age 3: the Segments decide the index alone, one of them outweighs every MW of the Earth (plan-technique-age3.md, section 3.4).
        if (OwnSegments() is var segments and > 0)
            return "Indice Kardashev (échelle de la civilisation)\n" +
                   $"Calculé sur la part du Soleil captée : {segments} Segment{(segments > 1 ? "s" : "")} d'essaim, {segments * SystemsInfo.SunPercentPerSegment} %, donnent {SystemsInfo.Kardashev(_sim, _player)}.\n" +
                   "Un seul Segment capte bien plus que toute l'énergie de la Terre et de l'orbite : leurs MW ne comptent plus.";
        return "Indice Kardashev (échelle de la civilisation)\n" +
               $"Calculé sur les MW produits (formule de Sagan) : {me.EnergyProduced} MW donnent {SystemsInfo.Kardashev(_sim, _player)}.\n" +
               $"{rules.RequiredMegawatts} MW donnent {SystemsInfo.RequiredIndex(_sim)} : requis pour le Projet planétaire, le passage au type I" + (SystemsInfo.ProjectOpensOrbit(_sim) ? " qui ouvre l'orbite.\n" : " qui donne la victoire.\n") +
               $"Énergie propre (solaire, fusion) : {me.CleanEnergyPercent} %. À {rules.TransitionCleanPercent} %, le projet coûte {Texts.CostText(rules.TransitionCost)} au lieu de {Texts.CostText(rules.PowerCost)}.";
    }

    // Overlays: countdowns, pause, government, guide ---------------------------------------------------

    /// <summary>Banners and the Government panel stack under the top bar, so they never overlap each other.</summary>
    private void BuildTopColumn()
    {
        _topColumn = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _topColumn.SetAnchorsPreset(LayoutPreset.TopWide);
        _topColumn.OffsetTop = TopBarHeight + 8;
        _topColumn.AddThemeConstantOverride("separation", 8);
        AddChild(_topColumn);
    }

    private void BuildGovernment(IconFactory icons)
    {
        _government = new GovernmentPanel(_sim, _driver, icons, _player) { Visible = false, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        _government.CloseRequested += ToggleGovernment;
        _topColumn.AddChild(_government);
    }

    private int _systemsTick = -1, _guideTheatre = -1;

    private void OpenGovernment()
    {
        if (!_government.Visible) ToggleGovernment();
    }

    public void ToggleGovernment()
    {
        _government.Visible = !_government.Visible;
        if (_government.Visible && _help != null) _help.Visible = false;
        if (_government.Visible && GovernorPanel != null) GovernorPanel.Visible = false;
        if (_government.Visible) { CloseMarket(); CloseAi(); }
        if (_government.Visible) _government.Refresh();
        _systemsTick = -1;
    }

    private bool CloseOverlay()
    {
        if (_government.Visible) { _government.Visible = false; return true; }
        if (GovernorPanel is { Visible: true }) { GovernorPanel.Visible = false; return true; }
        if (_help is { Visible: true }) { _help.Visible = false; return true; }
        if (_donate is { Visible: true }) { _donate.Close(); return true; }
        if (_market.Visible) { CloseMarket(); return true; }
        if (_ai.Visible) { CloseAi(); return true; }
        return false;
    }

    /// <summary>The discreet objective card in the top right corner. A click goes where the step is done.</summary>
    private void BuildGuide()
    {
        _guide = new PanelContainer { MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand, CustomMinimumSize = new Vector2(330, 0) };
        _guide.SetAnchorsPreset(LayoutPreset.TopRight);
        _guide.GrowHorizontal = GrowDirection.Begin;
        _guide.OffsetRight = -12;
        _guide.OffsetLeft = -12 - 330;
        _guide.OffsetTop = TopBarHeight + 8;
        var st = UiTheme.Panel(8);
        st.BgColor = new Color(UiTheme.PanelBg, 0.78f);
        st.ContentMarginLeft = st.ContentMarginRight = 12;
        st.ContentMarginTop = st.ContentMarginBottom = 8;
        _guide.AddThemeStyleboxOverride("panel", st);
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 2);
        _guide.AddChild(col);
        _guideHeader = UiTheme.Label("", 13, UiTheme.Accent, true);
        col.AddChild(_guideHeader);
        _guideText = UiTheme.Label("", 14, UiTheme.Text, true);
        _guideText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(_guideText);
        _guideDetail = UiTheme.Label("", 13, UiTheme.TextDim);
        _guideDetail.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(_guideDetail);
        foreach (var l in new[] { _guideHeader, _guideText, _guideDetail }) l.MouseFilter = MouseFilterEnum.Ignore;
        _guide.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) FollowGuide();
        };
        AddChild(_guide);
    }

    private void UpdateGuide()
    {
        ProgressionGuide.RuinSeenGone = i => _views.Views.Any(v => v.Ruins?.SeenGone(i) == true);
        _guideStep = ProgressionGuide.Next(_sim, _player, _input.Theatre, (t, x, y) => _views.Views[t].Fog.IsExplored(x, y));
        _guide.Visible = _guideStep != null && !GuideCovered && !_sim.IsOver;
        FollowGuideToPage(_guideStep);
        if (_guideStep is not { } s) return;
        _guideHeader.Text = s.Total > 0 ? $"PROCHAINE ÉTAPE   ·   Projet planétaire {s.Done}/{s.Total}" : $"PROCHAINE ÉTAPE   ·   {MapName(s.Map >= 0 ? s.Map : _input.Theatre)}";
        _guideText.Text = s.Text;
        _guideDetail.Text = s.Detail;
        _guide.TooltipText = s.Action switch
        {
            GuideAction.Build when s.Key == GameContent.PetalKey => "Clic : envoyer vos Cargos bâtir le Premier Pétale",
            GuideAction.Build when s.Key == GameContent.GreatBeamKey => "Clic : placer le Grand Faisceau dans le disque de captage avec vos Essaims inactifs",
            GuideAction.Build => "Clic : choisir un ouvrier et poser le bâtiment",
            GuideAction.SelectBuilding => "Clic : sélectionner le bâtiment",
            GuideAction.OpenGovernment => "Clic : ouvrir le Gouvernement (F4)",
            GuideAction.OpenMarket => "Clic : ouvrir le Marché",
            GuideAction.OpenAi => "Clic : ouvrir le Programme d'IA",
            GuideAction.ShowMap => $"Clic : afficher la carte « {MapName(s.Map)} »",
            _ => "",
        };
        if (s.Map >= 0 && s.Map != _input.Theatre && s.Action is GuideAction.Build or GuideAction.SelectBuilding)
            _guide.TooltipText += $" (sur la carte « {MapName(s.Map)} »)";
        // A wrapped label keeps its old height until the next layout: shrink the card to its content.
        _guide.ResetSize();
        _guide.OffsetLeft = _guide.OffsetRight - 330;
    }

    /// <summary>A step on another map: shown first, the step is followed once the map is on screen (<see cref="UpdateSystemsUi"/>).</summary>
    private GuideStep? _guideAfterSwitch;

    private void FollowGuide()
    {
        if (_guideStep is not { } s) return;
        if (s.Map >= 0 && s.Map != _input.Theatre && s.Action != GuideAction.None)
        {
            if (_showMap?.Invoke(s.Map, null) == true && s.Action != GuideAction.ShowMap) _guideAfterSwitch = s;
            return;
        }
        switch (s.Action)
        {
            case GuideAction.OpenGovernment:
                OpenGovernment();
                break;
            case GuideAction.OpenMarket:
                OpenMarket();
                break;
            case GuideAction.OpenAi:
                OpenAi();
                break;
            case GuideAction.SelectBuilding when s.Key != null:
                if (SystemsInfo.OwnBuilding(_sim, _player, s.Key, complete: false) is { } b) { _input.Select(new[] { b.Id }); if (_input.OnShownMap(b)) _input.CenterOnSelection(); }
                break;
            case GuideAction.Build when s.Key != null:
                var workers = _input.IdleWorkers();
                var worker = workers.FirstOrDefault() ?? _sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == _player && _input.OnShownMap(e) && _input.IsWorker(e));
                if (worker == null) { ShowMessage("Aucun ouvrier : formez-en au Centre de gouvernement"); break; }
                var def = _sim.Content.Buildings[s.Key];
                // The Petal has one slot: every idle builder of the map goes, with no footprint to aim. The Grand Faisceau is aimed
                // in the capture disk, by every idle builder too.
                bool petal = def.Key == GameContent.PetalKey, beam = def.Key == GameContent.GreatBeamKey;
                if (IsEarthAge2(def.Key)) _age2Page = true;
                _input.Select((petal || beam) && workers.Count > 0 ? workers.Select(w => w.Id).ToArray() : new[] { worker.Id });
                _input.CenterOnSelection();
                if (petal) _input.BuildPetal(def.Index);
                else if (beam) _input.BuildGreatBeam(def.Index);
                else if (_sim.MeetsRequirements(_player, def)) _input.StartBuild(def.Index);
                break;
        }
    }

    /// <summary>One banner per running Planetary project: ours in the accent colour, an opponent's in red.</summary>
    private void UpdateCountdowns()
    {
        foreach (var p in _sim.Players)
        {
            bool active = Shown(p);
            if (!_countdowns.TryGetValue(p.Index, out var c))
            {
                if (!active) continue;
                c = CountdownBanner(p.Index);
                _countdowns[p.Index] = c;
            }
            // The open panel takes the room under the bar: it shows the countdown in its own header instead.
            c.Panel.Visible = active && !_government.Visible;
            if (!active) continue;
            string remaining = SystemsInfo.Clock(_sim.PlanetaryTicksRemaining(p.Index));
            bool orbit = SystemsInfo.ProjectOpensOrbit(_sim);
            c.Text.Text = p.Index == _player
                ? orbit ? $"Projet planétaire en cours : l'orbite s'ouvre dans {remaining}. Défendez votre Centre spatial !"
                        : $"Projet planétaire en cours : victoire dans {remaining}. Défendez votre Centre spatial !"
                : orbit ? $"ALERTE : l'adversaire ({Texts.Nation(p.Nation)}) entre en orbite dans {remaining}. Détruisez son Centre spatial !"
                        : $"ALERTE : l'adversaire ({Texts.Nation(p.Nation)}) achève son Projet planétaire dans {remaining}. Détruisez son Centre spatial !";
            c.Bar.Value = _sim.PlanetaryProgressPercent(p.Index);
        }
        var running = _sim.Players.Where(Shown).ToList();
        var shown = running.FirstOrDefault(p => p.Index != _player) ?? running.FirstOrDefault();
        _government.SetAlert(shown == null ? "" : _countdowns[shown.Index].Text.Text, shown != null && shown.Index != _player);
    }

    /// <summary>A running project gets a banner when it is ours or an enemy's: an ally's is no threat.</summary>
    private bool Shown(PlayerState p) => p.PlanetaryActive && !_sim.IsOver && (p.Index == _player || _sim.AreEnemies(_player, p.Index));

    private (PanelContainer, Label, ProgressBar) CountdownBanner(int player)
    {
        bool mine = player == _player;
        var color = mine ? UiTheme.Accent : UiTheme.Warning;
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(720, 0) };
        var st = UiTheme.Panel(8);
        st.BorderColor = new Color(color, 0.8f);
        st.SetBorderWidthAll(2);
        st.ContentMarginLeft = st.ContentMarginRight = 18;
        panel.AddThemeStyleboxOverride("panel", st);
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 5);
        panel.AddChild(col);
        var text = UiTheme.Label("", 15, mine ? UiTheme.Text : new Color(1f, 0.8f, 0.75f), true);
        text.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(text);
        var bar = Bar(color, 0);
        bar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        col.AddChild(bar);
        _topColumn.AddChild(panel);
        _topColumn.MoveChild(panel, 0);
        return (panel, text, bar);
    }

    private void UpdateSystemsUi()
    {
        UpdateSystemsTopBar();
        UpdateCountdowns();
        UpdatePetalCountdowns();
        UpdateGreatBeamCountdowns();
        UpdateGalaxyCountdowns();
        UpdateDisasterBanner();
        _guide.Visible = _guideStep != null && !GuideCovered && !_sim.IsOver;
        if (_guideAfterSwitch is { } pending && pending.Map == _input.Theatre)
        {
            _guideAfterSwitch = null;
            if (_guideStep == pending) FollowGuide();
        }
        // The guide scans every entity and the panel restyles its buttons: only when the simulation moved or the map changed.
        if (_sim.Tick == _systemsTick && _guideTheatre == _input.Theatre) return;
        _systemsTick = _sim.Tick;
        _guideTheatre = _input.Theatre;
        UpdateGuide();
        if (_government.Visible) _government.Refresh();
    }

    /// <summary>Part of the selection signature: what makes research and planetary buttons appear or change.</summary>
    private string SystemsSignature()
    {
        var me = _sim.Players[_player];
        int researched = Enumerable.Range(0, _sim.Content.Techs.Count).Count(me.HasTech);
        return $"|t{researched}l{me.Launches}g{me.GeniusHosted}p{(int)me.PlanetaryPath}{(int)_sim.PlanetaryPathFor(_player)}a{me.Age}{(_age2Page ? "II" : "I")}";
    }

    // Research and launch buttons ---------------------------------------------------------------------

    /// <summary>Research of the selected buildings (all of one type), the Planetary project at the spaceport, and cancel.</summary>
    private void AddResearchButtons(CommandButton?[] grid, List<Entity> buildings)
    {
        var bdef = _sim.BuildingDef(buildings[0]);
        var me = _sim.Players[_player];
        AddUpgradeButtons(grid, buildings);
        AddArmyTierButtons(grid, buildings);
        AddSiphonButton(grid, buildings);
        foreach (var t in _sim.Content.Techs.All.Where(t => t.Building == bdef.Key && !t.IsUpgrade && t.Tier == 0 && Mine(t.Nation)))
        {
            var tech = t;
            if (!CommandGrid.TechSlotOf.TryGetValue(tech.Key, out int slot) || grid[slot] != null) continue;
            if (!tech.Repeatable && me.HasTech(tech.Index)) continue; // done: off the grid, like in the classics
            if (_sim.DisasterCounterUseless(tech.Key)) continue;
            var art = tech.IsLaunch ? new VectorIcon(VectorGlyph.Rocket) : null;
            var icon = tech.IsLaunch ? null : _icons.Get(SystemsInfo.IconKey(tech), _player);
            grid[slot] = new CommandButton(icon, "", slot, ShortCost(_sim.TechCost(_player, tech)), tech.Name, _ => ResearchFrom(buildings, tech), art: art,
                stripe: tech.Tag == EthicsTag.Neutral ? UiTheme.Accent : SystemsInfo.TagColor(tech.Tag))
            {
                Blocker = () => ResearchBlocker(buildings, tech),
                TooltipSource = () => ResearchTooltip(buildings, tech, slot),
                Badge = tech.IsLaunch ? () => SystemsInfo.LaunchBadge(_sim, _player) : null,
                Price = () => _sim.TechCost(_player, tech), Payer = me,
            };
        }
        if (bdef.Key == _sim.Content.Rules.SpaceportKey) grid[CommandGrid.PlanetarySlot] = PlanetaryButton(buildings);
        if (buildings.Count == 1 && buildings[0].ResearchQueue.Count > 0)
        {
            var b = buildings[0];
            grid[CommandGrid.CancelResearchSlot] = new CommandButton(null, "✕", CommandGrid.CancelResearchSlot, UiTheme.Caption("recherche"),
                $"Annuler la dernière recherche de la file, remboursée ({CommandGrid.Label(CommandGrid.CancelResearchSlot)})", _ => _input.CancelResearch(b.Id));
        }
    }

    /// <summary>Null when one of the buildings can queue it; else the reason, worded for the player.</summary>
    private string? ResearchBlocker(List<Entity> buildings, TechDef tech)
    {
        if (!tech.Repeatable && SystemsInfo.QueuedCount(_sim, _player, tech.Index) > 0) return "Recherche déjà en cours";
        string? first = null;
        foreach (var b in buildings)
        {
            var reason = _sim.ResearchBlocker(_player, b, tech);
            if (reason == null) return null;
            first ??= reason;
        }
        if (first == "Bâtiment indisponible" && buildings.All(b => !b.IsComplete)) return "Bâtiment en construction";
        if (first == "Ressources insuffisantes") return $"Ressources insuffisantes : {SystemsInfo.Missing(_sim.Players[_player], _sim.TechCost(_player, tech))}";
        return first;
    }

    /// <summary>Queues in the building with the shortest research queue that accepts it.</summary>
    private void ResearchFrom(List<Entity> buildings, TechDef tech)
    {
        var target = buildings.Where(b => _sim.ResearchBlocker(_player, b, tech) == null).OrderBy(b => b.ResearchQueue.Count).FirstOrDefault();
        if (target != null) _input.Research(target.Id, tech.Index);
    }

    private string ResearchTooltip(List<Entity> buildings, TechDef tech, int slot)
    {
        var sb = new StringBuilder();
        var rules = _sim.Content.Rules;
        sb.Append(tech.Name).Append("   (touche ").Append(CommandGrid.Label(slot)).Append(")\n");
        if (!tech.IsLaunch) sb.Append(SystemsInfo.TagText(tech.Tag)).Append(" : ");
        sb.Append(tech.Description).Append('\n');
        sb.Append("Coût : ").Append(Texts.CostText(_sim.TechCost(_player, tech))).Append("   Durée : ").Append(SystemsInfo.Seconds(tech.ResearchTicks)).Append('\n');
        if (tech.IsLaunch) sb.Append(SystemsInfo.NextLaunchText(_sim, _player)).Append('\n');
        if (tech.Key == rules.RequiredTech) sb.Append("Requise pour le Projet planétaire.\n");
        if (SystemsInfo.Researching(_sim, _player, tech.Index) is { } r) sb.Append($"En cours : {(int)(r.Progress * 100)} %\n");
        var blocker = ResearchBlocker(buildings, tech);
        sb.Append(blocker != null ? $"Impossible : {blocker}" : $"Clic : mettre en file (une recherche à la fois par bâtiment, file de {Simulation.MaxQueue}).");
        return sb.ToString();
    }

    private CommandButton PlanetaryButton(List<Entity> spaceports)
    {
        int slot = CommandGrid.PlanetarySlot;
        var cost = _sim.PlanetaryCost(_player, _sim.PlanetaryPathFor(_player));
        return new CommandButton(null, "", slot, ShortCost(cost), "Projet planétaire", _ => StartPlanetary(spaceports), art: new VectorIcon(VectorGlyph.Planet))
        {
            Blocker = () => spaceports.Any(b => b.IsComplete) ? PlanetaryButtonBlocker() : "Centre spatial en construction",
            TooltipSource = () => PlanetaryTooltip(slot),
            Price = () => _sim.PlanetaryCost(_player, _sim.PlanetaryPathFor(_player)), Payer = _sim.Players[_player],
        };
    }

    /// <summary>The first missing prerequisite (<see cref="Simulation.PlanetaryBlocker"/>), then the cost.</summary>
    public string? PlanetaryButtonBlocker()
    {
        if (_sim.PlanetaryBlocker(_player) is { } blocker) return blocker;
        var cost = _sim.PlanetaryCost(_player, _sim.PlanetaryPathFor(_player));
        string missing = SystemsInfo.Missing(_sim.Players[_player], cost);
        return missing.Length > 0 ? $"Ressources insuffisantes : {missing}" : null;
    }

    private void StartPlanetary(List<Entity> spaceports)
    {
        if (spaceports.FirstOrDefault(b => b.IsComplete) is { } port) _input.StartPlanetaryProject(port.Id);
    }

    private TheatreDef OrbitDef => _sim.Content.Theatres[GameContent.OrbitTheatre];

    private string PlanetaryTooltip(int slot)
    {
        var sb = new StringBuilder();
        sb.Append("Projet planétaire   (touche ").Append(CommandGrid.Label(slot)).Append(")\n");
        sb.Append(SystemsInfo.ProjectOpensOrbit(_sim)
            ? $"Le pays passe au type I de Kardashev au bout de {SystemsInfo.Duration(_sim.Content.Rules.PlanetaryTicks)} : l'orbite s'ouvre, avec un Dock orbital, {OrbitDef.ArrivalUnitCount} Cargos et un stock de départ ({Texts.CostText(OrbitDef.ArrivalStock)}).\n"
            : $"Victoire : le pays passe au type I de Kardashev au bout de {SystemsInfo.Duration(_sim.Content.Rules.PlanetaryTicks)}.\n");
        foreach (var item in SystemsInfo.PlanetaryChecklist(_sim, _player))
            sb.Append(item.Done ? "  ✓ " : "  ✗ ").Append(item.Label).Append(item.Done || item.Progress.Length == 0 ? "" : $"   ({item.Progress})").Append('\n');
        sb.Append(GovernmentPanel.PlanetaryStatus(_sim, _player));
        if (PlanetaryButtonBlocker() is { } b && b.StartsWith("Ressources")) sb.Append('\n').Append(b);
        return sb.ToString();
    }

    // Info panel: research queue and planetary checklist ---------------------------------------------

    /// <summary>The checklist on one line, ticks in green, missing items in red, for the spaceport's panel.</summary>
    private string ChecklistBbcode()
    {
        string good = UiTheme.Good.ToHtml(false), bad = UiTheme.Warning.ToHtml(false);
        return string.Join("    ", SystemsInfo.PlanetaryChecklist(_sim, _player).Select(i =>
            i.Done ? $"[color=#{good}]✓ {i.Short}[/color]" : $"[color=#{bad}]✗ {i.Short}{(i.Progress.Length > 0 ? " " + i.Progress.Replace("jauge ", "") : "")}[/color]"));
    }

    private (Texture2D? Icon, Control? Art) TechArt(int techIndex)
    {
        var tech = _sim.Content.Techs[techIndex];
        if (tech.Tier > 0) return (null, new VectorIcon(tech.Modifiers[0].Stat == Stat.UnitDamage ? VectorGlyph.Crosshair : VectorGlyph.Shield));
        return tech.IsLaunch ? (null, new VectorIcon(VectorGlyph.Rocket)) : (_icons.Get(SystemsInfo.IconKey(tech), _player), null);
    }

    // Events -----------------------------------------------------------------------------------------

    private void HandleSystemsEvent(SimEvent ev)
    {
        if (ev.Type is SimEventType.PetalStarted or SimEventType.PetalCountdownStarted or SimEventType.PetalCancelled) { HandlePetalEvent(ev); return; }
        if (ev.Type is SimEventType.GreatBeamStarted or SimEventType.GreatBeamCountdownStarted or SimEventType.GreatBeamCancelled) { HandleGreatBeamEvent(ev); return; }
        if (ev.Type is SimEventType.TypeIIIStarted or SimEventType.TypeIIICancelled or SimEventType.LayeredBrainStarted
            or SimEventType.LayeredBrainCountdownStarted or SimEventType.LayeredBrainCancelled) { HandleGalaxyVictoryEvent(ev); return; }
        if (ev.Type == SimEventType.Donated) { OnDonation(ev); return; }
        bool mine = ev.B == _player;
        switch (ev.Type)
        {
            case SimEventType.ResearchCompleted when mine:
                var done = _sim.Content.Techs[ev.C];
                ShowMessage(done.IsUpgrade ? $"Amélioration acquise : {done.Name} ({UpgradeScope(done)})"
                    : done.Tier > 0 ? $"Palier d'armée acquis : {done.Name}" : $"Recherche terminée : {done.Name}", 0);
                break;
            case SimEventType.SatelliteLaunched when mine:
                int orbit = _sim.TheatreIndex(GameContent.OrbitTheatre);
                if (orbit >= 0 && _sim.Players[_player].InTheatre(orbit)) ShowMessage("Satellite lancé : une Constellation rejoint votre Dock orbital", 0);
                else ShowMessage($"Satellite en orbite : {System.Math.Min(ev.C, _sim.Content.Rules.RequiredLaunches)}/{_sim.Content.Rules.RequiredLaunches}", 0);
                break;
            case SimEventType.GeniusReady when mine:
                ShowMessage($"Votre génie {_sim.GeniusOf(_player)?.Name} est prêt : Gouvernement (F4) pour l'accueillir", 0, OpenGovernment);
                break;
            // A start that comes with the genius already welcomed ("fin-age1", "orbite", "systeme") does not announce it.
            case SimEventType.GeniusArrived when mine && ev.Tick > 0:
                ShowMessage($"{_sim.Content.Geniuses[ev.C].Name} rejoint votre pays", 0);
                break;
            case SimEventType.Strike when mine:
                if (_sim.Get(ev.A) is { } struck) ShowMessage($"Grève : {_sim.BuildingDef(struck).Name} à l'arrêt {SystemsInfo.Duration(_sim.Content.Rules.StrikeTicks)}", 0, null, UiTheme.Warning);
                break;
            case SimEventType.RiotsStarted when mine:
                ShowMessage("Émeutes : plus aucune unité ne sort. Remontez la Cohésion (F4)", 0, OpenGovernment, UiTheme.Warning);
                break;
            case SimEventType.RiotsEnded when mine:
                ShowMessage("Fin des émeutes", 0);
                break;
            case SimEventType.DisasterKilled or SimEventType.DisasterEnded:
                OnDisasterEvent(ev);
                break;
            case SimEventType.ClimateTierCrossed:
                var tier = _sim.Content.ClimateTiers[ev.C];
                ShowMessage($"Climat : palier franchi, {tier.Name}. {tier.Description}", 0, null, new Color(1f, 0.75f, 0.4f));
                break;
            case SimEventType.PlanetaryProjectStarted:
                if (mine) { ShowMessage($"Projet planétaire lancé : tenez {SystemsInfo.Duration(_sim.Content.Rules.PlanetaryTicks)}" + (SystemsInfo.ProjectOpensOrbit(_sim) ? " pour ouvrir l'orbite" : ""), 0); break; }
                if (_sim.AreEnemies(_player, ev.B)) ForeignProjectAlert(ev);
                break;
            case SimEventType.PlanetaryProjectCancelled:
                ShowMessage(mine ? "Centre spatial détruit : Projet planétaire annulé" : "Projet planétaire adverse annulé : son Centre spatial est tombé", 0, null, mine ? UiTheme.Warning : UiTheme.Good);
                break;
            // Seasons of the tundra and the Pangaea (docs/design/rapport-biomes.md): B is 1 for a freeze, 2 for a winter too warm to freeze, 0 for the thaw.
            case SimEventType.SeasonChanged:
                ShowMessage(ev.B switch
                {
                    1 => $"L'hiver arrive : les lacs gèlent, traversables pendant {SystemsInfo.Duration(_sim.Content.WinterTicks)}",
                    2 => "Hiver sans glace : le réchauffement dépasse 2 °C, les lacs ne gèlent plus",
                    _ => "Dégel : les lacs sont de nouveau infranchissables",
                }, 0, null, ev.B == 2 ? new Color(1f, 0.75f, 0.4f) : null);
                break;
            case SimEventType.ThawComing:
                ShowMessage($"Dégel dans {SystemsInfo.Duration(ev.B)} : quittez la glace, qui y reste rejoint la rive à la nage, ou se noie au large", 0, null, UiTheme.Warning);
                break;
        }
    }

    /// <summary>
    /// An opponent started its Planetary project. The rules warn every player so they can destroy the spaceport,
    /// so the alert points at it, as Age of Empires reveals a Wonder.
    /// </summary>
    private void ForeignProjectAlert(SimEvent ev)
    {
        string nation = Texts.Nation(_sim.Players[ev.B].Nation);
        if (_sim.Get(ev.A) is { } port && _input.OnShownMap(port))
        {
            var at = SimBridge.ToWorld(port.Position);
            _minimap.Ping(at);
            _input.LastAlert = at;
        }
        ShowMessage($"ALERTE : l'adversaire ({nation}) lance son Projet planétaire. Clic ou Origine : son Centre spatial", 0, () => _input.JumpToLastAlert(), UiTheme.Warning);
    }
}
