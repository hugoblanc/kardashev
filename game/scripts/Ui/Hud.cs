using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Kardashev.Client.Game;
using Kardashev.Client.Match;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>In-match interface: resource bar, selection panel, command grid, minimap, messages.</summary>
public sealed partial class Hud : Control
{
    public const int BottomHeight = 214;

    private Simulation _sim = null!;
    private MatchDriver _driver = null!;
    private PlayerInput _input = null!;
    private Kardashev.Client.Render.TheatreViews _views = null!;
    private IconFactory _icons = null!;
    private int _player;

    private Label _food = null!, _materials = null!, _credits = null!, _pop = null!, _energy = null!, _clock = null!, _speed = null!;
    private VBoxContainer _info = null!;
    private GridContainer _commands = null!;
    private HBoxContainer _orders = null!;
    private Control _ordersRule = null!;
    private Control _foodBox = null!, _materialsBox = null!, _creditsBox = null!, _popBox = null!, _energyBox = null!;
    private readonly ResourceRates _rates = new();
    private double _tooltipTimer;
    private VBoxContainer _messages = null!;
    private readonly List<CommandButton> _buttons = new();
    private string _selectionSignature = "";
    private readonly Dictionary<string, double> _messageThrottle = new();
    private Minimap _minimap = null!;
    private IdleButton _idleWorkers = null!, _idleArmy = null!;
    /// <summary>Top-left column: idle counters, then the Government button.</summary>
    private VBoxContainer _leftColumn = null!;
    private Control _pauseBanner = null!;
    private Control? _help;
    private double _lastAlertTime = -100;

    /// <summary>Range rings on the ground (Render/RangeRings.cs).</summary>
    public Kardashev.Client.Render.RangeRings Rings { get; private set; } = null!;

    // Dynamic widgets of the info panel, refreshed every frame.
    private Action? _refreshInfo;

    public void Init(Simulation sim, MatchDriver driver, PlayerInput input, TheatreViews world, RtsCamera camera, IconFactory icons, int player)
    {
        _sim = sim;
        _driver = driver;
        _input = input;
        _views = world;
        _icons = icons;
        _player = player;
        Theme = UiTheme.Theme;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        // Under the health bars: the ranges on the ground (RangeRings.cs).
        Rings = new Kardashev.Client.Render.RangeRings { Name = "RangeRings" };
        AddChild(Rings);
        Rings.Init(sim, world, camera, input, player);
        var overlay = new WorldOverlay();
        AddChild(overlay);
        overlay.Init(sim, world, camera, input, player);
        BuildObjectives(world, camera, input);
        BuildSignals();

        BuildTopBar();
        BuildBottom(world, camera);
        BuildMessages();
        BuildIdleButtons();
        BuildWorkforce();
        BuildTopColumn();
        BuildPauseBanner();
        BuildGovernment(icons);
        BuildGovernmentButton();
        BuildMarket();
        BuildAi();
        BuildPlayersPanel();
        BuildGuide();
        input.HotkeyHandler = TryHotkey;
        input.SlotInUse = physical => _buttons.Any(b => b.Slot >= 0 && CommandGrid.PhysicalKeys[b.Slot] == physical);
        input.Message += ShowMessage;
        input.HelpToggled += ToggleHelp;
        input.GovernmentToggled += ToggleGovernment;
        input.CloseOverlay = CloseOverlay;
    }

    // Layout -------------------------------------------------------------------------------------

    private void BuildBottom(TheatreViews world, RtsCamera camera)
    {
        var bottom = _bottom = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        bottom.AddThemeConstantOverride("separation", 8);
        bottom.SetAnchorsPreset(LayoutPreset.BottomWide);
        bottom.OffsetTop = -BottomHeight - 10;
        bottom.OffsetBottom = -10;
        bottom.OffsetLeft = 10;
        bottom.OffsetRight = -10;
        AddChild(bottom);

        var miniPanel = new PanelContainer { CustomMinimumSize = new Vector2(MinimapPanelWidth, BottomHeight) };
        var ms = UiTheme.Panel();
        ms.ContentMarginLeft = ms.ContentMarginRight = ms.ContentMarginTop = ms.ContentMarginBottom = MinimapPanelMargin;
        miniPanel.AddThemeStyleboxOverride("panel", ms);
        bottom.AddChild(miniPanel);
        var minimap = _minimap = BuildMinimap(miniPanel, world, camera);
        minimap.RightClickOrder = (ground, shift) => _input.OrderAt(ground, shift);

        var infoPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bottom.AddChild(infoPanel);
        _info = new VBoxContainer();
        _info.AddThemeConstantOverride("separation", 6);
        infoPanel.AddChild(_info);

        // Constructions and production on top, unit orders below a rule. Everything fits the panel at
        // 1600 x 900 virtual pixels (the canvas never gets smaller); the scroll is only a last resort.
        float gridWidth = CommandGrid.Columns * CommandGrid.ButtonSize.X + (CommandGrid.Columns - 1) * CommandGrid.Gap;
        var cmdPanel = new PanelContainer { CustomMinimumSize = new Vector2(gridWidth + 24, 0) };
        bottom.AddChild(cmdPanel);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Auto };
        cmdPanel.AddChild(scroll);
        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        col.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(col);
        _commands = new GridContainer { Columns = CommandGrid.Columns };
        _commands.AddThemeConstantOverride("h_separation", CommandGrid.Gap);
        _commands.AddThemeConstantOverride("v_separation", CommandGrid.Gap);
        col.AddChild(_commands);
        _ordersRule = new ColorRect { Color = new Color(1, 1, 1, 0.10f), CustomMinimumSize = new Vector2(gridWidth, 1) };
        col.AddChild(_ordersRule);
        _orders = new HBoxContainer();
        _orders.AddThemeConstantOverride("separation", CommandGrid.Gap);
        col.AddChild(_orders);
    }

    private void BuildMessages()
    {
        _messages = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        _messages.SetAnchorsPreset(LayoutPreset.CenterBottom);
        _messages.AnchorLeft = 0.5f; _messages.AnchorRight = 0.5f;
        _messages.OffsetLeft = -300; _messages.OffsetRight = 300;
        _messages.OffsetBottom = -BottomHeight - 30;
        _messages.OffsetTop = -BottomHeight - 170;
        AddChild(_messages);
    }

    /// <summary>Idle worker and idle army counters, in the top-left corner where the eye looks for them (see <see cref="IdleButton"/>).</summary>
    private void BuildIdleButtons()
    {
        // Stacked, not side by side: the resource bar in the middle grows with the numbers.
        var row = _leftColumn = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 6);
        row.SetAnchorsPreset(LayoutPreset.TopLeft);
        row.Position = new Vector2(10, 8);
        AddChild(row);
        _idleWorkers = new IdleButton(_icons.Get("worker", _player), "ouvriers inactifs", "Ouvriers inactifs (touche . point)\nClic : le suivant, caméra dessus\nDouble-clic ou Maj + clic : tous", new Vector2(IdleButtonWidth, 48), all => _input.SelectIdle(false, all));
        _idleArmy = new IdleButton(_icons.Get("infantry", _player), "militaires inactifs", "Unités militaires inactives (touche , virgule)\nClic : la suivante   Double-clic ou Maj + clic : toutes", new Vector2(IdleButtonWidth, 36), all => _input.SelectIdle(true, all));
        row.AddChild(_idleWorkers);
        row.AddChild(_idleArmy);
        BuildStoppedProduction();
    }

    private void UpdateIdleButtons()
    {
        _idleWorkers.SetCount(_input.IdleWorkers().Count);
        _idleArmy.SetCount(_input.IdleMilitary().Count);
    }

    public int IdleWorkersShown => _idleWorkers.Count;
    public IdleButton IdleWorkersButton => _idleWorkers;
    public bool HelpVisible => _help is { Visible: true };
    public Minimap MinimapControl => _minimap;
    public bool PauseBannerVisible => _pauseBanner.Visible;
    public IReadOnlyList<CommandButton> Buttons => _buttons;

    private void BuildPauseBanner()
    {
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        var st = UiTheme.Panel(8);
        st.ContentMarginLeft = st.ContentMarginRight = 26;
        st.ContentMarginTop = st.ContentMarginBottom = 8;
        st.BorderColor = new Color(UiTheme.Accent, 0.6f);
        panel.AddThemeStyleboxOverride("panel", st);
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 0);
        var title = UiTheme.Label("PAUSE", 24, UiTheme.Text, true);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(title);
        var sub = UiTheme.Label("F3 pour reprendre", 13, UiTheme.TextDim);
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(sub);
        panel.AddChild(col);
        panel.Visible = false;
        _topColumn.AddChild(panel);
        _pauseBanner = panel;
    }

    private void ToggleHelp()
    {
        _government.Visible = false;
        if (_help != null) { _help.Visible = !_help.Visible; return; }
        var holder = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        holder.SetAnchorsPreset(LayoutPreset.FullRect);
        holder.OffsetBottom = -BottomHeight - 20;
        holder.OffsetTop = TopBarHeight + 8;
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        var st = UiTheme.Panel(12);
        st.ContentMarginLeft = st.ContentMarginRight = 28;
        st.ContentMarginTop = st.ContentMarginBottom = 18;
        panel.AddThemeStyleboxOverride("panel", st);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 10);
        col.AddChild(UiTheme.Label("Raccourcis", 22, UiTheme.Text, true));
        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 18);
        grid.AddThemeConstantOverride("v_separation", 5);
        foreach (var (k, what) in Shortcuts())
        {
            grid.AddChild(UiTheme.Label(k, 14, UiTheme.Accent, true));
            grid.AddChild(UiTheme.Label(what, 14, UiTheme.Text));
        }
        col.AddChild(grid);
        var foot = UiTheme.Label("Les boutons suivent la position des touches : constructions sur " + RowLabel(0) + " et " + RowLabel(CommandGrid.Columns) + ", ordres sur " + string.Join(" ", Enumerable.Range(CommandGrid.OrdersRow, CommandGrid.RepairSlot - CommandGrid.OrdersRow + 1).Select(CommandGrid.Label)) + ".\nOuvrier sélectionné : ces touches construisent, la caméra défile aux flèches, aux bords ou au clic molette.   F1 : fermer", 13, UiTheme.TextDim);
        col.AddChild(foot);
        panel.AddChild(col);
        holder.AddChild(panel);
        AddChild(holder);
        _help = holder;
    }

    private static string RowLabel(int first) => string.Join(" ", Enumerable.Range(first, CommandGrid.Columns).Select(CommandGrid.Label));

    public static IEnumerable<(string Key, string What)> Shortcuts() =>
    [
        ("Maj + clic droit", "Ajouter un ordre à la file (drapeaux)"),
        ("Alt + clic droit", "Chacun à sa vitesse (poursuite, repli) au lieu de marcher groupés"),
        (string.Join(" ", StanceButtons.Select(b => CommandGrid.Label(b.Slot))), "Postures : agressif, défensif, tenir, passif"),
        ("Maj + pose", "Enchaîner plusieurs chantiers"),
        (CommandGrid.Label(CommandGrid.AttackMoveSlot) + " (A pour une armée)", "Attaque-déplacement"),
        (CommandGrid.Label(CommandGrid.PatrolSlot) + " (ou P)", "Patrouille"),
        (CommandGrid.Label(CommandGrid.StopSlot) + " (S pour une armée)", "Stop (vide la file)"),
        ("Ctrl + 0..9", "Créer un groupe"),
        ("0..9", "Rappeler (deux fois : centrer)"),
        ("Maj + 0..9", "Ajouter au groupe"),
        (". (point)", "Ouvrier inactif suivant"),
        ("Ctrl + .", "Tous les ouvriers inactifs"),
        (", (virgule)", "Militaire inactif suivant"),
        ("Ctrl + ,", "Tous les militaires inactifs"),
        ("F2", "Toute l'armée"),
        ("H", "Centre de gouvernement"),
        ("Tab", "Bâtiment de production suivant"),
        ("Ctrl + clic", "Tous ceux du même type"),
        ("Double-clic", "Même type à l'écran"),
        ("Maj + production", "Former 5 unités"),
        ("Clic sur la file", "Annuler cette unité"),
        (CommandGrid.Label(CommandGrid.CancelSiteSlot) + " / " + CommandGrid.Label(CommandGrid.LoopSlot), "Annuler un chantier (remboursé) / production en boucle"),
        ("Espace", "Centrer sur la sélection"),
        ("Origine (Fn + ←)", "Aller à la dernière alerte"),
        ("Retour arrière", "Vue précédente"),
        ("Clic molette", "Faire glisser la carte"),
        ("Clic droit minicarte", "Déplacement, ou l'ordre du mode attaque ou patrouille"),
        ("Alt maintenu", "Portées de tous les types sélectionnés, et leur vision en pointillé"),
        ("Alt + 1 à 4", "Minicarte : tout, militaire, économie, terrain"),
        ("Alt + C", "Minicarte : couleurs des joueurs ou moi, alliés, ennemis"),
        ("Alt + clic (ou Alt + F)", "Signal aux alliés sur la carte ou la minicarte"),
        ("F7 / F8", "Alerte générale : ouvriers aux abris / retour au travail"),
        ("F3", "Pause (solo)"),
        ("F4", "Gouvernement : décrets, génie"),
        ("+ / - (AZERTY : = / ))", "Vitesse du jeu (solo)"),
        (CommandGrid.Label(CommandGrid.RepairSlot) + " puis clic", "Réparer (ou clic droit sur un bâtiment ou un véhicule endommagé)"),
        ("Bouton en haut à gauche", "Ouvrier inactif (double-clic : tous)"),
        ("Suppr (Mac : Cmd + Retour arr.)", "Supprimer la sélection (deux fois pour un bâtiment ou un groupe)"),
        ("Échap", "Annuler / désélectionner"),
        ("F1", "Cette aide"),
    ];

    // Per frame -----------------------------------------------------------------------------------

    public override void _Process(double delta)
    {
        if (_sim == null) return;
        UpdateTopBar();
        _resign.Visible = !_sim.IsOver && !Watching;
        UpdateWatch();
        SyncBuildPage();
        var sig = SelectionSignature();
        if (sig != _selectionSignature)
        {
            _selectionSignature = sig;
            RebuildInfo();
            RebuildCommands();
        }
        _refreshInfo?.Invoke();
        foreach (var b in _buttons) b.Refresh();
        UpdateIdleButtons();
        UpdateSystemsUi();
        WatchStars();
        _pauseBanner.Visible = _driver.Paused && _watchCard is not { Visible: true };
        _rates.Sample(_sim, _player);
        _tooltipTimer -= delta;
        if (_tooltipTimer <= 0)
        {
            _tooltipTimer = 0.5;
            AlertResearchDeficit();
            UpdateSurplus();
            RefreshAiButton();
            // The hovered box keeps its text: Godot closes a tooltip whose text changes under the mouse.
            var hovered = GetViewport().GuiGetHoveredControl();
            var tips = new ResourceTips(_sim, _player, _rates);
            SetTip(_foodBox, hovered, () => ShortageTip(ResourceKind.Food, tips.Food()));
            SetTip(_materialsBox, hovered, () => ShortageTip(ResourceKind.Materials, tips.Materials()));
            SetTip(_creditsBox, hovered, () => ShortageTip(ResourceKind.Credits, tips.Credits()));
            SetTip(_popBox, hovered, MapTip(tips.Population, false));
            SetTip(_energyBox, hovered, () => EnergyDeficitTip() + MapTip(tips.Energy, true)());
            SetTip(_cohesionBox, hovered, CohesionTip);
            SetTip(_kardashevBox, hovered, KardashevTip);
            if (_starsBox.Visible) SetTip(_starsBox, hovered, StarsTooltip);
            // The live Flux balance (lot 6a) once the match has the system; before, the static text of where it comes from.
            if (SystemsInfo.HasSolarSystem(_sim)) SetTip(_laterStocks[ResourceKind.Flux].Box, hovered, () => ShortageTip(ResourceKind.Flux, tips.Flux()));
            foreach (var kind in LaterKinds)
                if (kind != ResourceKind.Flux || !SystemsInfo.HasSolarSystem(_sim)) SetTip(_laterStocks[kind].Box, hovered, () => ShortageTip(kind, LaterTip(kind, SystemsInfo.HasSolarSystem(_sim))));
            if (_othersBox.Visible) SetTip(_othersBox, hovered, OthersTip);
        }
        FadeMessages(delta);
    }

    private void UpdateTopBar()
    {
        var me = _sim.Players[_player];
        _food.Text = me.Food.ToIntFloor().ToString();
        _materials.Text = me.Materials.ToIntFloor().ToString();
        _credits.Text = me.Credits.ToIntFloor().ToString();
        UpdateLaterStocks(me);
        var eco = ShownEconomy;
        _pop.Text = $"{eco.PopUsed} / {eco.PopCap}";
        _pop.AddThemeColorOverride("font_color", eco.PopUsed >= eco.PopCap ? UiTheme.Warning : UiTheme.Text);
        var grid = EnergyShown;
        _energy.Text = $"{grid.EnergyProduced} / {grid.EnergyConsumed} MW";
        _energy.AddThemeColorOverride("font_color", grid.EnergyConsumed > grid.EnergyProduced ? UiTheme.Warning : UiTheme.Text);
        ShowEnergyDeficit();
        int secs = _sim.Tick / Simulation.TicksPerSecond;
        _clock.Text = $"{secs / 60:00}:{secs % 60:00}";
        _speed.Text = System.Math.Abs(_driver.Speed - 1) > 0.01 ? "x" + _driver.Speed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') : "";
        _speed.Visible = _speed.Text.Length > 0;
    }

    private string SelectionSignature()
    {
        var sb = new StringBuilder();
        sb.Append((int)_input.Mode);
        foreach (var e in _input.SelectedEntities)
        {
            sb.Append(e.Id).Append(e.IsComplete ? 'c' : 'u');
            if (e.Kind == EntityKind.Building && e.Owner == _player)
                sb.Append('q').Append(string.Join(",", e.ProductionQueue)).Append('r').Append(string.Join(",", e.ResearchQueue))
                  .Append(e.LoopsProduction ? 'l' : 'n').Append(string.Join(",", e.LoopWaiting));
            sb.Append(';');
        }
        return sb.Append(SystemsSignature()).ToString();
    }

    // Info panel ------------------------------------------------------------------------------------

    private void RebuildInfo()
    {
        foreach (var c in _info.GetChildren()) { _info.RemoveChild(c); c.QueueFree(); }
        _refreshInfo = null;
        UnitSheetText = "";
        var list = _input.SelectedEntities.ToList();
        if (list.Count == 0)
        {
            var hint = UiTheme.Label("Clic gauche pour sélectionner, glisser pour un groupe. Clic droit pour donner un ordre.\nMaj + clic droit : ajouter des points de passage. A + clic : attaque-déplacement.\nPoint : ouvrier inactif   H : Centre de gouvernement   F4 : Gouvernement   F1 : tous les raccourcis", 14, UiTheme.TextDim);
            _info.AddChild(hint);
            return;
        }
        if (list.Count == 1) SingleInfo(list[0]); else MultiInfo(list);
    }

    private (string Name, string Key, int MaxHp) Describe(Entity e) => e.Kind switch
    {
        EntityKind.Unit => (_sim.UnitDef(e).Name, _sim.UnitDef(e).Key, _sim.MaxHp(e)),
        EntityKind.Building => (_sim.BuildingDef(e).Name, _sim.BuildingDef(e).Key, _sim.MaxHp(e)),
        _ => (_sim.NodeDef(e).Name, _sim.NodeDef(e).Key, 1),
    };

    private void SingleInfo(Entity e)
    {
        var (name, key, maxHp) = Describe(e);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        _info.AddChild(row);

        var portrait = new PanelContainer { CustomMinimumSize = new Vector2(112, 112) };
        var ps = UiTheme.ButtonBox(new Color(0.09f, 0.13f, 0.17f, 1f), new Color(Palette.TeamColor(e.Owner), 0.6f));
        ps.SetBorderWidthAll(2);
        portrait.AddThemeStyleboxOverride("panel", ps);
        portrait.AddChild(new TextureRect { Texture = _icons.Get(key, Math.Max(0, e.Owner)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
        row.AddChild(portrait);

        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", 4);
        row.AddChild(col);
        col.AddChild(UiTheme.Label(name, 20, UiTheme.Text, true));
        string owner = Simulation.IsRogue(e.Owner) ? $"Ennemi - {Texts.RogueName(_sim, e.Owner, _player)}"
            : e.Owner < 0 ? "Ressource naturelle" : e.Owner == _player ? Texts.Nation(_sim.Players[e.Owner].Nation)
            : $"{(_sim.AreEnemies(_player, e.Owner) ? "Ennemi" : "Allié")} - {Texts.PlayerName(_sim, e.Owner, _player)}";
        col.AddChild(UiTheme.Label(owner, 13, e.Owner == _player || e.Owner == Simulation.NatureOwner ? UiTheme.TextDim : _sim.AreEnemies(_player, e.Owner) ? UiTheme.Warning : WorldView.AllyColor));

        Label? hpText = null;
        ProgressBar? hpBar = null;
        if (e.Kind != EntityKind.ResourceNode)
        {
            var hpRow = new HBoxContainer();
            hpRow.AddThemeConstantOverride("separation", 10);
            hpBar = Bar(new Color(0.35f, 0.95f, 0.45f), 220);
            hpRow.AddChild(hpBar);
            hpText = UiTheme.Label("", 13, UiTheme.Text);
            hpRow.AddChild(hpText);
            col.AddChild(hpRow);
        }
        if (e.Kind == EntityKind.Unit) AddUnitSheet(col, e);
        var details = UiTheme.Label("", 13, UiTheme.TextDim);
        // Wraps: a long description (an enemy unit's, without the command grid beside it) must not push the panel off screen.
        details.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(details);
        AddUpgradesLine(col, e);
        AddArmyTiersLine(col, e);

        RichTextLabel? checklist = null;
        Label? planetary = null;
        bool ownSpaceport = e.Kind == EntityKind.Building && e.Owner == _player && key == _sim.Content.Rules.SpaceportKey && e.IsComplete;
        if (ownSpaceport)
        {
            // Both wrap: a long line must never widen the info panel and push the command grid.
            checklist = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore };
            checklist.AddThemeFontSizeOverride("normal_font_size", 13);
            col.AddChild(checklist);
            planetary = UiTheme.Label("", 13, UiTheme.Text);
            planetary.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            col.AddChild(planetary);
        }

        // Production and research queues side by side: one row keeps the panel within its height.
        var queues = new List<QueueView>();
        if (e.Kind == EntityKind.Building && e.Owner == _player && (Simulation.QueueLength(e) > 0 || e.ResearchQueue.Count > 0))
        {
            var row2 = new HBoxContainer();
            row2.AddThemeConstantOverride("separation", 6);
            _info.AddChild(row2);
            bool both = Simulation.QueueLength(e) > 0 && e.ResearchQueue.Count > 0;
            if (Simulation.QueueLength(e) > 0)
            {
                var items = e.ProductionQueue.Select(u => _sim.Content.Units[u]).Select(u => ((Texture2D?)_icons.Get(u.Key, _player), (Control?)null, $"{u.Name}\nClic : annuler (remboursé)"))
                    .Concat(e.LoopWaiting.Select(u => _sim.Content.Units[u]).Select(u => ((Texture2D?)_icons.Get(u.Key, _player), (Control?)null, $"{u.Name}\nEn attente de ressources pour la boucle\nClic : retirer de la boucle"))).ToList();
                int id = e.Id;
                var shown = e.ProductionQueue.Concat(e.LoopWaiting).ToArray();
                queues.Add(AddQueue(row2, items, i => _input.CancelTrainAt(id, i, shown[i]), !both, cur =>
                {
                    if (Simulation.QueueLength(cur) == 0) return (false, 0f, "", null);
                    if (cur.ProductionQueue.Count == 0) return (true, 0f, LoopLabel(cur).TrimStart(), null);
                    var unit = _sim.Content.Units[cur.ProductionQueue[0]];
                    float frac = Mathf.Clamp(SimBridge.ToFloat(cur.ProductionProgress) / unit.TrainTicks, 0f, 1f);
                    var pace = QueuePace.Production(_sim, cur);
                    return (true, frac, $"{unit.Name} : {pace.LeftText}   ({Simulation.QueueLength(cur)}/{Simulation.MaxQueue}){LoopLabel(cur)}", pace);
                }, dimFrom: e.ProductionQueue.Count));
            }
            if (both) row2.AddChild(new ColorRect { Color = new Color(1, 1, 1, 0.12f), CustomMinimumSize = new Vector2(1, 40), SizeFlagsVertical = SizeFlags.ShrinkCenter });
            if (e.ResearchQueue.Count > 0)
            {
                var items = e.ResearchQueue.Select(t => { var (icon, art) = TechArt(t); return (icon, art, $"{_sim.Content.Techs[t].Name}\nClic : annuler (remboursé)"); }).ToList();
                int id = e.Id;
                queues.Add(AddQueue(row2, items, i => _input.CancelResearchAt(id, i), !both, cur =>
                {
                    if (cur.ResearchQueue.Count == 0) return (false, 0f, "", null);
                    var tech = _sim.Content.Techs[cur.ResearchQueue[0]];
                    float frac = Mathf.Clamp(SimBridge.ToFloat(cur.ResearchProgress) / tech.ResearchTicks, 0f, 1f);
                    var pace = QueuePace.Research(_sim, cur);
                    return (true, frac, $"{tech.Name} : {pace.LeftText}", pace);
                }));
            }
        }

        int entityId = e.Id;
        _refreshInfo = () =>
        {
            var cur = _sim.Get(entityId);
            if (cur == null) return;
            if (hpBar != null && hpText != null)
            {
                hpBar.Value = 100.0 * cur.Hp / maxHp;
                hpText.Text = $"{cur.Hp} / {maxHp}";
            }
            details.Text = Details(cur);
            foreach (var q in queues) q.Refresh(cur);
            if (checklist != null && planetary != null)
            {
                // RichTextLabel parses its text again on every assignment, even an identical one.
                string bbcode = ChecklistBbcode();
                if (checklist.Text != bbcode) checklist.Text = bbcode;
                planetary.Text = GovernmentPanel.PlanetaryStatus(_sim, _player);
                planetary.AddThemeColorOverride("font_color", _sim.Players[_player].PlanetaryActive ? UiTheme.Accent : UiTheme.Text);
            }
        };
        _refreshInfo();
    }

    /// <summary>A queue of the info panel: its slots, the fill of the one under way, an optional bar and a label.</summary>
    private sealed record QueueView(Action<Entity> Refresh);

    /// <summary>
    /// One queue as clickable slots (a click cancels that item, refunded). <paramref name="progress"/> gives,
    /// for the current entity, whether the queue still runs, the progress of its first item and the label.
    /// </summary>
    private QueueView AddQueue(HBoxContainer into, List<(Texture2D? Icon, Control? Art, string Tooltip)> items, Action<int> cancelAt, bool withBar,
                               Func<Entity, (bool Running, float Progress, string Label, QueuePace? Pace)> progress, int dimFrom = int.MaxValue)
    {
        ColorRect? firstFill = null;
        Button? firstSlot = null;
        for (int i = 0; i < items.Count; i++)
        {
            var (icon, art, tooltip) = items[i];
            var slot = new Button { CustomMinimumSize = new Vector2(46, 46), FocusMode = FocusModeEnum.None, TooltipText = tooltip };
            if (i == 0)
            {
                // The item under way: its progress fills the slot from the bottom.
                var fill = new ColorRect { Color = new Color(UiTheme.Accent, 0.30f), MouseFilter = MouseFilterEnum.Ignore };
                fill.SetAnchorsPreset(LayoutPreset.BottomWide);
                fill.OffsetLeft = 3; fill.OffsetRight = -3; fill.OffsetBottom = -3; fill.OffsetTop = -3;
                slot.AddChild(fill);
                firstFill = fill;
                firstSlot = slot;
            }
            Control content = art ?? new TextureRect { Texture = icon, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
            content.MouseFilter = MouseFilterEnum.Ignore;
            content.SetAnchorsPreset(LayoutPreset.FullRect);
            if (art != null) { content.OffsetLeft = content.OffsetTop = 6; content.OffsetRight = content.OffsetBottom = -6; }
            slot.AddChild(content);
            // Units of a loop waiting for stocks (M14): not paid yet, drawn faded.
            if (i >= dimFrom) slot.Modulate = new Color(1, 1, 1, 0.45f);
            int index = i;
            slot.Pressed += () => cancelAt(index);
            into.AddChild(slot);
        }
        ProgressBar? bar = null;
        if (withBar)
        {
            bar = Bar(UiTheme.Accent, 160);
            bar.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            into.AddChild(bar);
        }
        var label = UiTheme.Label("", 13, UiTheme.TextDim);
        label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        into.AddChild(label);
        return new QueueView(cur =>
        {
            var (running, frac, text, pace) = progress(cur);
            if (!running) return;
            if (bar != null) bar.Value = 100.0 * frac;
            if (firstFill != null) firstFill.OffsetTop = -3 - 40 * frac;
            label.Text = text;
            if (pace is { } p) ShowPace(p, bar, label, firstSlot, firstFill);
        });
    }

    private string Details(Entity e)
    {
        var lines = new List<string>();
        switch (e.Kind)
        {
            case EntityKind.Unit:
                var u = _sim.UnitDef(e);
                if (e.Owner == _player) lines.Add((RuinWorkLine(e) ?? Texts.Order(e)) + (e.OrderQueue.Count > 0 ? $"  (+{e.OrderQueue.Count} en file)" : ""));
                if (e.CarryAmount > Kardashev.Sim.Math.Fix.Zero) lines.Add($"Transporte {e.CarryAmount.ToIntFloor()} {Texts.Resource(e.CarryKind)}");
                if (e.Owner == _player && u.CanBuild) lines.Add("Clic droit sur un chantier : aider   sur un bâtiment ou un véhicule endommagé : réparer");
                // Damage, range and the rest: the unit sheet below (Hud.UnitSheet.cs).
                if (_sim.NeedsMachineRepair(_player, e)) lines.Add("Endommagé : réparable par un ouvrier (clic droit), " + StockStyle.Flow(_sim.MachineRepairCost(e)));
                if (u.EnergyUpkeep > 0) lines.Add($"Énergie -{u.EnergyUpkeep} MW");
                if (Texts.BlurbOf(_sim.Content, u.Key) is { } unitBlurb) lines.Add(unitBlurb);
                break;
            case EntityKind.Building:
                var b = _sim.BuildingDef(e);
                if (!e.IsComplete) lines.Add($"En construction : {(int)(100 * SimBridge.ToFloat(e.BuildProgress) / b.BuildTicks)} %");
                var stats = new List<string>();
                // Our own buildings show their upgrades; an enemy's never reveal the opponent's research.
                int energy = e.Owner == _player ? _sim.BuildingEnergy(_player, b) : b.EnergyDelta;
                int pop = e.Owner == _player ? _sim.BuildingPop(_player, b) : b.PopProvided;
                if (energy != 0) stats.Add(energy > 0 ? $"Énergie +{energy} MW" : $"Énergie {energy} MW");
                if (pop > 0) stats.Add($"Population +{pop}");
                if (b.CreditsPerSecond > 0) stats.Add($"Crédits +{b.CreditsPerSecond}/s");
                if (b.FluxPerMinute > 0) stats.Add(FluxLine(e, b));
                if (b.EmissionsMilliDegPerMinute > 0) stats.Add("Émet du CO2");
                if (stats.Count > 0) lines.Add(string.Join("   ", stats));
                if (ShelterLine(e) is { } shelter) lines.Add(shelter);
                if (Texts.BlurbOf(_sim.Content, b.Key) is { } blurb) lines.Add(blurb);
                if (e.Owner == _player && e.IsComplete && b.DrawsLargestStock) lines.Add(DrawingNow(b));
                else if (e.Owner == _player && e.IsComplete && b.ConsumesPerMinute.Flux > 0 && !_sim.ConverterFed(_player, b)) lines.Add("À l'arrêt : plus de Flux");
                if (e.Owner == _player && e.IsComplete && Age3BuildingLine(b) is { } age3) lines.Add(age3);
                if (e.Owner == _player && e.IsComplete && BuildingPaceLine(e, b) is { } pace) lines.Add(pace);
                if (e.Owner == _player && e.IsComplete && Game.PlayerInput.Rallies(_sim, b))
                    lines.Add($"Clic droit : point de ralliement (sur une ressource, les {Gatherers(e.Theatre)} iront la récolter)");
                break;
            default:
                lines.Add($"Réserve : {e.Amount} {Texts.Resource(_sim.NodeDef(e).Gives)}");
                if (Texts.BlurbOf(_sim.Content, _sim.NodeDef(e).Key) is { } nodeBlurb) lines.Add(nodeBlurb);
                break;
        }
        return string.Join("\n", lines);
    }

    /// <summary>Who gathers on a map, for the rally hint: workers on the Earth, Cargos in orbit, Essaims in the solar system.</summary>
    private string Gatherers(int theatre) => _sim.Theatres[theatre].Def.Key switch
    {
        GameContent.SolarTheatre => "Essaims",
        GameContent.OrbitTheatre => "Cargos",
        GameContent.GroundTheatre => "ouvriers",
        // A map without its own words yet (the galaxy's Réplicateurs come with lot 3 of plan-technique-age4.md).
        _ => "récolteurs",
    };

    private void MultiInfo(List<Entity> list)
    {
        var title = UiTheme.Label(list.All(e => e.Kind == EntityKind.Building) ? $"{list.Count} bâtiments sélectionnés" : $"{list.Count} unités sélectionnées", 16, UiTheme.Text, true);
        _info.AddChild(title);
        // A mixed group: one chip per type first (Hud.UnitSheet.cs), and fewer rows of portraits.
        int cells = AddTypeSummary(list) is > 0 and var left ? left : 36;
        var flow = new HFlowContainer();
        flow.AddThemeConstantOverride("h_separation", 5);
        flow.AddThemeConstantOverride("v_separation", 5);
        _info.AddChild(flow);
        var bars = new List<(int Id, ProgressBar Bar, int Max)>();
        foreach (var e in list.Take(cells))
        {
            var (name, key, maxHp) = Describe(e);
            var cell = new Button { CustomMinimumSize = new Vector2(46, 50), FocusMode = FocusModeEnum.None, TooltipText = name };
            var tr = new TextureRect { Texture = _icons.Get(key, Math.Max(0, e.Owner)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
            tr.SetAnchorsPreset(LayoutPreset.FullRect);
            tr.OffsetBottom = -6;
            cell.AddChild(tr);
            var bar = Bar(new Color(0.35f, 0.95f, 0.45f), 0);
            bar.SetAnchorsPreset(LayoutPreset.BottomWide);
            bar.OffsetTop = -6; bar.OffsetBottom = -2; bar.OffsetLeft = 4; bar.OffsetRight = -4;
            bar.MouseFilter = MouseFilterEnum.Ignore;
            cell.AddChild(bar);
            int id = e.Id;
            cell.Pressed += () =>
            {
                if (Input.IsKeyPressed(Key.Shift)) _input.Selection.Remove(id);
                else _input.Select(new[] { id });
            };
            flow.AddChild(cell);
            bars.Add((id, bar, maxHp));
        }
        _refreshInfo = () =>
        {
            foreach (var (id, bar, max) in bars)
                if (_sim.Get(id) is { } cur) bar.Value = 100.0 * cur.Hp / max;
        };
        _refreshInfo();
    }

    private static ProgressBar Bar(Color fill, float width)
    {
        var bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(width, 8), MaxValue = 100, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var bg = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.6f) };
        bg.SetCornerRadiusAll(3);
        var fg = new StyleBoxFlat { BgColor = fill };
        fg.SetCornerRadiusAll(3);
        bar.AddThemeStyleboxOverride("background", bg);
        bar.AddThemeStyleboxOverride("fill", fg);
        return bar;
    }

    // Commands ---------------------------------------------------------------------------------------

    private void RebuildCommands()
    {
        foreach (var c in _commands.GetChildren()) { _commands.RemoveChild(c); c.QueueFree(); }
        foreach (var c in _orders.GetChildren()) { _orders.RemoveChild(c); c.QueueFree(); }
        _ordersRule.Visible = false;
        _buttons.Clear();
        var list = _input.SelectedEntities.Where(e => e.Owner == _player).ToList();
        if (list.Count == 0) return;
        var me = _sim.Players[_player];
        var grid = new CommandButton?[CommandGrid.Slots];

        if (_input.Mode == InputMode.Build)
        {
            var cancel = new CommandButton(null, "✕", -1, "", "Annuler la construction (Échap ou clic droit)\nMaj + clic : poser plusieurs chantiers à la suite", _ => _input.CancelMode(), "Échap");
            _commands.AddChild(cancel);
            _buttons.Add(cancel);
            return;
        }

        bool hasBuilder = list.Any(e => e.Kind == EntityKind.Unit && _sim.UnitDef(e).CanBuild);
        var units = list.Where(e => e.Kind == EntityKind.Unit).ToList();
        if (hasBuilder)
            foreach (var def in _sim.Content.Buildings.All)
            {
                var d = def;
                if (d.Theatre != _sim.Theatres[_input.Theatre].Def.Key) continue;
                if (!OnBuildPage(d) || !Mine(d.Nation)) continue;
                if (!CommandGrid.SlotOf.TryGetValue(d.Key, out int slot) || grid[slot] != null) continue;
                var cost = _sim.BuildingCost(_player, d);
                bool petal = d.Key == GameContent.PetalKey, beam = d.Key == GameContent.GreatBeamKey;
                grid[slot] = new CommandButton(_icons.Get(d.Key, _player), "", slot, ShortCost(cost), BuildTooltip(d, slot),
                    _ => { if (petal) _input.BuildPetal(d.Index); else if (beam) _input.BuildGreatBeam(d.Index); else _input.StartBuild(d.Index); })
                {
                    Blocker = () => petal && _sim.PetalBlocker(_player) is { } why ? why : beam && _sim.GreatBeamBlocker(_player) is { } notYet ? notYet
                        : d.Key == GameContent.LayeredBrainKey && _sim.LayeredBrainBlocker(_player) is { } brain ? brain
                        : !_sim.MeetsRequirements(_player, d) ? MissingRequirement(d) : _sim.BuildLimitBlocker(_player, d) is { } limit ? limit
                        : SystemsInfo.Unaffordable(me, _sim.BuildingCost(_player, d)),
                    Price = () => _sim.BuildingCost(_player, d), Payer = me,
                };
            }
        if (hasBuilder) AddBuildPageButton(grid);

        // One building, or several of the same type (Ctrl + clic): production goes to the shortest queue.
        var buildings = list.Where(e => e.Kind == EntityKind.Building).ToList();
        if (units.Count == 0 && buildings.Count > 0 && buildings.All(b => b.DefIndex == buildings[0].DefIndex))
        {
            var bdef = _sim.BuildingDef(buildings[0]);
            AddResearchButtons(grid, buildings);
            foreach (var key in _sim.Trains(buildings[0]))
            {
                var u = _sim.Content.Units[key];
                int slot = CommandGrid.TrainSlot(u, grid);
                if (slot < 0 || !_sim.HasDeliveryMap(u)) continue;
                grid[slot] = new CommandButton(_icons.Get(u.Key, _player), "", slot, ShortCost(_sim.UnitCost(_player, u)), TrainTooltip(u, slot), shift => TrainFrom(buildings, u.Index, shift ? 5 : 1))
                {
                    Blocker = () => !buildings.Any(b => b.IsComplete) ? "Bâtiment en construction" : buildings.All(b => Simulation.QueueLength(b) >= Simulation.MaxQueue) ? "File pleine"
                        : _sim.TrainBlocker(_player, u) ?? SystemsInfo.Unaffordable(me, _sim.UnitCost(_player, u)),
                    Price = () => _sim.UnitCost(_player, u), Payer = me,
                    Badge = () => buildings.Sum(b => b.ProductionQueue.Count(q => q == u.Index) + b.LoopWaiting.Count(q => q == u.Index)) is > 0 and var n ? n.ToString() : "",
                    TooltipSource = u.Delivers != Delivery.None ? () => DeliveryTooltip(u, slot) : null,
                };
            }
            if (buildings.Count == 1 && Simulation.QueueLength(buildings[0]) > 0)
            {
                var b = buildings[0];
                grid[CommandGrid.CancelTrainSlot] = new CommandButton(null, "✕", CommandGrid.CancelTrainSlot, UiTheme.Caption("unité"), $"Annuler le dernier de la file, remboursé ({CommandGrid.Label(CommandGrid.CancelTrainSlot)})", _ => _input.CancelTrain(b.Id));
            }
            AddShelterButton(grid, buildings);
            AddAiPanelButton(grid, bdef);
            AddProductionLoopButtons(grid, buildings);
        }

        if (units.Count > 0)
        {
            string a = CommandGrid.Label(CommandGrid.AttackMoveSlot), st = CommandGrid.Label(CommandGrid.StopSlot), p = CommandGrid.Label(CommandGrid.PatrolSlot);
            // Medics too: they advance with the army and tend whoever falls (Simulation.Medics.cs).
            if (units.Any(e => _sim.UnitDef(e).Damage > 0 || _sim.UnitDef(e).Heal > 0))
                grid[CommandGrid.AttackMoveSlot] = new CommandButton(null, "⌖", CommandGrid.AttackMoveSlot, "", $"Attaque-déplacement ({a} ou A, puis clic) : avance et combat tout ce qui croise sa route\nMaj + clic : enchaîner les points", _ => _input.BeginAttackMove());
            grid[CommandGrid.StopSlot] = new CommandButton(null, "■", CommandGrid.StopSlot, "", $"Arrêter ({st} ou S) : annule aussi les ordres en file", _ => _input.StopSelected());
            grid[CommandGrid.PatrolSlot] = new CommandButton(null, "⇄", CommandGrid.PatrolSlot, "", $"Patrouille ({p} ou P, puis clic) : va-et-vient entre ici et le point, en combattant", _ => _input.BeginPatrol());
            if (hasBuilder) grid[CommandGrid.RepairSlot] = RepairButton();
            AddRuinButtons(grid, units);
            AddStanceButtons(grid, units, hasBuilder);
        }

        Fill(_commands, grid, 0, CommandGrid.OrdersRow);
        Fill(_orders, grid, CommandGrid.OrdersRow, CommandGrid.Slots);
        _ordersRule.Visible = _commands.GetChildCount() > 0 && _orders.GetChildCount() > 0;
    }

    private static void SetTip(Control box, Control? hovered, Func<string> text)
    {
        if (hovered != null && (hovered == box || box.IsAncestorOf(hovered)) && box.TooltipText.Length > 0) return;
        box.TooltipText = text();
    }

    /// <summary>Lays out slots [from, to) up to the last used one, with blanks so each button stays under its key.</summary>
    private void Fill(Container into, CommandButton?[] grid, int from, int to)
    {
        int last = -1;
        for (int i = from; i < to; i++) if (grid[i] != null) last = i;
        for (int i = from; i <= last; i++)
        {
            if (grid[i] is { } b) { into.AddChild(b); _buttons.Add(b); }
            else into.AddChild(new Control { CustomMinimumSize = CommandGrid.ButtonSize, MouseFilter = MouseFilterEnum.Ignore });
        }
    }

    /// <summary>Queues <paramref name="count"/> units, each in the building with the shortest queue.</summary>
    private void TrainFrom(List<Entity> buildings, int unitDef, int count) => _input.TrainSpread(buildings, unitDef, count);

    private string ShortCost(Cost c) => CommandButton.CostLine(c, _sim.Players[_player]);

    /// <summary>Hover text of a build button: role, cost, energy, income, prerequisites.</summary>
    private string BuildTooltip(BuildingDef d, int slot)
    {
        var sb = new StringBuilder();
        sb.Append(d.Name).Append("   (touche ").Append(CommandGrid.Label(slot)).Append(", Maj + clic : en poser plusieurs)\n");
        if (Texts.BlurbOf(_sim.Content, d.Key) is { } blurb) sb.Append(blurb).Append('\n');
        sb.Append("Coût : ").Append(Texts.CostText(_sim.BuildingCost(_player, d))).Append('\n');
        // With the player's upgrades, as the selection panel shows them (a Captive Star's output, a mine's lighter bill).
        int energy = _sim.BuildingEnergy(_player, d);
        if (energy != 0) sb.Append(energy > 0 ? $"Énergie : produit {energy} MW\n" : $"Énergie : consomme {-energy} MW\n");
        if (d.CreditsPerSecond > 0) sb.Append($"Crédits : +{d.CreditsPerSecond}/s\n");
        if (d.FluxPerMinute > 0) sb.Append($"Flux : +{d.FluxPerMinute}/min\n");
        if (d.Key == GameContent.GreatBeamKey) sb.Append(GreatBeamRules()).Append('\n');
        if (d.Key == GameContent.LayeredBrainKey) sb.Append(LayeredBrainRules()).Append('\n');
        if (d.DropOff.Length > 0 && d.Theatre is GameContent.SolarTheatre or GameContent.GalaxyTheatre) sb.Append($"Dépôt : {string.Join(" et ", d.DropOff.Select(StockStyle.Lower))}\n");
        if (d.FuelCentiPerSecond > 0) sb.Append($"Combustible : -{Texts.Number(d.FuelCentiPerSecond / 100.0)} Crédit/s\n");
        if (d.PopProvided > 0) sb.Append($"Population : +{d.PopProvided}\n");
        if (d.MaxPerPlayer > 0) sb.Append($"{d.MaxPerPlayer} au plus par joueur\n");
        if (d.EmissionsMilliDegPerMinute > 0) sb.Append("Émet du CO2 : réchauffe le climat\n");
        if (d.ProducesPerMinute != Cost.None || d.ConsumesPerMinute != Cost.None) sb.Append(Age2FlowText(d)).Append('\n');
        var reqs = d.RequiresBuildings.Select(k => _sim.Content.Buildings[k].Name).ToList();
        if (d.RequiresTech != null) reqs.Add("technologie " + _sim.Content.Techs[d.RequiresTech].Name);
        if (reqs.Count > 0) sb.Append("Nécessite : ").Append(string.Join(", ", reqs)).Append('\n');
        return sb.ToString().TrimEnd();
    }

    private string MissingRequirement(BuildingDef d)
    {
        foreach (var k in d.RequiresBuildings)
            if (!_sim.HasCompletedBuilding(_player, k)) return $"Nécessite : {_sim.Content.Buildings[k].Name}";
        return d.RequiresTech != null ? $"Nécessite la technologie {_sim.Content.Techs[d.RequiresTech].Name}" : "Prérequis manquant";
    }

    internal string TrainTooltip(UnitDef u, int slot)
    {
        if (u.Delivers != Delivery.None) return DeliveryTooltip(u, slot);
        var sb = new StringBuilder();
        sb.Append(u.Name).Append(" (").Append(CommandGrid.Label(slot)).Append(", Maj : 5 d'un coup)\n");
        sb.Append("Coût : ").Append(Texts.CostText(_sim.UnitCost(_player, u))).Append('\n');
        sb.Append(UnitSheet.Plain(UnitSheet.Entries(_sim, _player, _player, u))).Append('\n');
        if (u.EnergyUpkeep > 0) sb.Append($"Consomme {u.EnergyUpkeep} MW\n");
        foreach (var line in Matchups.Lines(_sim.Content, u)) sb.Append(line).Append('\n');
        if (u.Nation != null) sb.Append(NationCatalog.UnitOrigin(u)).Append('\n');
        if (Texts.BlurbOf(_sim.Content, u.Key) is { } blurb) sb.Append(blurb);
        return sb.ToString().TrimEnd();
    }

    private bool TryHotkey(InputEventKey key)
    {
        if (TryAlertKey(key)) return true;
        int slot = CommandGrid.SlotOfEvent(key);
        if (slot < 0) return false;
        // A held key repeats: holding it must not queue five paid orders.
        if (key.Echo) return _buttons.Any(b => b.Slot == slot);
        foreach (var b in _buttons)
        {
            if (b.Slot != slot) continue;
            string? reason = b.Blocker?.Invoke();
            if (reason != null) { ShowMessage(reason); return true; }
            b.OnUse(key.ShiftPressed);
            return true;
        }
        return false;
    }

    // Messages ---------------------------------------------------------------------------------------

    public void HandleEvents(List<SimEvent> events)
    {
        _shortages.Read(events);
        foreach (var ev in events)
        {
            switch (ev.Type)
            {
                case SimEventType.NotEnoughResources when ev.B == _player:
                    ShowMessage("Ressources insuffisantes");
                    break;
                case SimEventType.PopulationCapped when ev.B == _player:
                    PopulationCapped(_sim.Get(ev.A));
                    break;
                case SimEventType.BuildingCompleted when ev.B == _player:
                    if (_sim.Get(ev.A) is { } b) BuildingDone(b);
                    break;
                case SimEventType.Attack:
                    if (_sim.Get(ev.B) is { } target && target.Owner == _player && _sim.Get(ev.A) is { } attacker && attacker.Owner != _player)
                        RaiseAlert(target);
                    break;
            }
        }
        foreach (var ev in events)
        {
            HandleSystemsEvent(ev); HandleTheatreEvent(ev); OfferGovernor(ev);
            if (ev.Type is SimEventType.RuinStudied or SimEventType.RuinPillaged) OnRuinEvent(ev);
            if (ev.Type is SimEventType.StarSiphoned or SimEventType.StarExtinguished) OnSiphonEvent(ev);
            OnSiteCancelled(ev);
            OnObjectiveEvent(ev);
            OnAiEvent(ev);
        }
        EnergyDeficits();
    }

    public void ShowMessage(string text) => ShowMessage(text, 1.5);

    /// <summary>An attack on us: remembered for the Home key, pinged on the minimap, announced at most every 20 s.</summary>
    public void RaiseAlert(Vector3 at, string? map = null)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        // A new fight elsewhere pings again; the same fight only refreshes the spot.
        if (_input.LastAlert is not { } last || last.DistanceTo(at) > 12f || now - _lastAlertTime > 5) _minimap.Ping(at);
        _input.LastAlert = at;
        _lastAlertTime = now;
        ShowMessage(map == null ? "Nous sommes attaqués !  Clic ou Origine : y aller" : $"{map} : nous sommes attaqués !  Clic ou Origine : y aller", 20, () => _input.JumpToLastAlert(),
            key: AttackKey(map));
    }

    /// <param name="key">Replaces a message of the same key still on screen; the throttle stays by text, so a new wording shows at once.</param>
    /// <param name="count">Events the message stands for, read back by <see cref="OnScreen"/>.</param>
    private void ShowMessage(string text, double throttleSeconds, Action? onClick = null, Color? color = null, string? key = null, int count = 1)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (_messageThrottle.TryGetValue(text, out var last) && now - last < throttleSeconds) return;
        _messageThrottle[text] = now;
        if (key != null && Keyed(key) is { } old) { _messages.RemoveChild(old); old.QueueFree(); }
        var panel = new PanelContainer { MouseFilter = onClick != null ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        if (onClick != null)
        {
            panel.MouseDefaultCursorShape = CursorShape.PointingHand;
            panel.GuiInput += ev => { if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) onClick(); };
        }
        var st = UiTheme.Panel(6);
        st.ContentMarginTop = st.ContentMarginBottom = 5;
        st.ContentMarginLeft = st.ContentMarginRight = 14;
        panel.AddThemeStyleboxOverride("panel", st);
        var l = UiTheme.Label(text, 15, color ?? (text.Contains("attaqués") || text.Contains("insuffisantes") || text.Contains("Déficit") || text.Contains("maximale") || text.Contains("impossible") ? new Color(1f, 0.7f, 0.6f) : UiTheme.Text));
        l.HorizontalAlignment = HorizontalAlignment.Center;
        panel.AddChild(l);
        panel.SetMeta("born", now);
        if (key != null) { panel.SetMeta("key", key); panel.SetMeta("count", count); }
        _messages.AddChild(panel);
        while (_messages.GetChildCount() > 3) { var first = _messages.GetChild(0); _messages.RemoveChild(first); first.QueueFree(); }
    }

    private void FadeMessages(double delta)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        foreach (var c in _messages.GetChildren())
        {
            if (c is not Control ctl) continue;
            double age = now - (double)ctl.GetMeta("born");
            ctl.Modulate = new Color(1, 1, 1, (float)Mathf.Clamp(3.5 - age, 0, 1));
            if (age > 3.6) ctl.QueueFree();
        }
    }

    /// <summary>Repair order of the worker grid: the next click on a damaged building sends the workers there.</summary>
    private CommandButton RepairButton() =>
        new(null, "⚒", CommandGrid.RepairSlot, "", $"Réparer ({CommandGrid.Label(CommandGrid.RepairSlot)}, puis clic sur un bâtiment ou un véhicule endommagé)\nCoûte des matériaux. Raccourci : clic droit dessus", _ => _input.BeginRepair());
}
