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

/// <summary>In-match interface: resource bar, selection panel, command grid, minimap, messages, end screen.</summary>
public sealed partial class Hud : Control
{
    public const int BottomHeight = 214;

    public event Action? BackToMenu;

    private Simulation _sim = null!;
    private MatchDriver _driver = null!;
    private PlayerInput _input = null!;
    private IconFactory _icons = null!;
    private int _player;

    private Label _food = null!, _materials = null!, _credits = null!, _pop = null!, _energy = null!, _climate = null!, _clock = null!, _speed = null!;
    private VBoxContainer _info = null!;
    private GridContainer _commands = null!;
    private HBoxContainer _orders = null!;
    private Control _ordersRule = null!;
    private Control _foodBox = null!, _materialsBox = null!, _creditsBox = null!, _popBox = null!, _energyBox = null!, _climateBox = null!;
    private readonly ResourceRates _rates = new();
    private double _tooltipTimer;
    private VBoxContainer _messages = null!;
    private readonly List<CommandButton> _buttons = new();
    private string _selectionSignature = "";
    private readonly Dictionary<string, double> _messageThrottle = new();
    private Control? _endScreen;
    private Minimap _minimap = null!;
    private Button _idleWorkers = null!, _idleArmy = null!;
    private Label _idleWorkersCount = null!, _idleArmyCount = null!;
    private Control _pauseBanner = null!;
    private Control? _help;
    private double _lastAlertTime = -100;

    // Dynamic widgets of the info panel, refreshed every frame.
    private Action? _refreshInfo;

    public void Init(Simulation sim, MatchDriver driver, PlayerInput input, WorldView world, RtsCamera camera, IconFactory icons, int player)
    {
        _sim = sim;
        _driver = driver;
        _input = input;
        _icons = icons;
        _player = player;
        Theme = UiTheme.Theme;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        var overlay = new WorldOverlay();
        AddChild(overlay);
        overlay.Init(sim, world, camera, input, player);

        BuildTopBar();
        BuildBottom(world, camera);
        BuildMessages();
        BuildIdleButtons();
        BuildTopColumn();
        BuildPauseBanner();
        BuildGovernment(icons);
        BuildGovernmentButton();
        BuildGuide();
        input.HotkeyHandler = TryHotkey;
        input.SlotInUse = physical => _buttons.Any(b => b.Slot >= 0 && CommandGrid.PhysicalKeys[b.Slot] == physical);
        input.Message += ShowMessage;
        input.HelpToggled += ToggleHelp;
        input.GovernmentToggled += ToggleGovernment;
        input.CloseOverlay = CloseOverlay;
    }

    // Layout -------------------------------------------------------------------------------------

    private void BuildTopBar()
    {
        var bar = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        var style = UiTheme.Panel(0);
        style.SetCornerRadiusAll(0);
        style.CornerRadiusBottomLeft = style.CornerRadiusBottomRight = 10;
        style.BorderWidthTop = style.BorderWidthLeft = style.BorderWidthRight = 0;
        style.ContentMarginLeft = style.ContentMarginRight = 18;
        style.ContentMarginTop = style.ContentMarginBottom = 7;
        bar.AddThemeStyleboxOverride("panel", style);
        var holder = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        holder.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        holder.AddChild(bar);
        AddChild(holder);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        bar.AddChild(row);
        (_food, _foodBox) = Resource(row, "Nourriture", UiTheme.Food);
        (_materials, _materialsBox) = Resource(row, "Matériaux", UiTheme.Materials);
        (_credits, _creditsBox) = Resource(row, "Crédits", UiTheme.Credits);
        row.AddChild(Separator());
        (_pop, _popBox) = Resource(row, "Population", new Color(0.8f, 0.85f, 0.95f));
        (_energy, _energyBox) = Resource(row, "Énergie", UiTheme.Energy);
        (_climate, _climateBox) = Resource(row, "Climat", new Color(1f, 0.55f, 0.35f));
        row.AddChild(Separator());
        AddSystemsToTopBar(row);
        _clock = UiTheme.Label("00:00", 16, UiTheme.Text, true);
        row.AddChild(_clock);
        _speed = UiTheme.Label("", 13, UiTheme.Accent, true);
        row.AddChild(_speed);

        // Two clicks to resign: the first one arms the button for three seconds.
        var resign = new Button { Text = "Abandonner", FocusMode = FocusModeEnum.None, TooltipText = "Quitter la partie (compte comme une défaite)" };
        resign.AddThemeFontSizeOverride("font_size", 13);
        double armedAt = -10;
        resign.Pressed += () =>
        {
            double now = Time.GetTicksMsec() / 1000.0;
            if (now - armedAt < 3) { _driver.Submit(Kardashev.Sim.Commands.Command.Resign(_player)); return; }
            armedAt = now;
            resign.Text = "Confirmer ?";
            GetTree().CreateTimer(3).Timeout += () => { if (IsInstanceValid(resign)) resign.Text = "Abandonner"; };
        };
        row.AddChild(resign);
    }

    private static Control Separator()
    {
        var s = new ColorRect { Color = new Color(1, 1, 1, 0.12f), CustomMinimumSize = new Vector2(1, 22) };
        return s;
    }

    /// <summary>One resource of the top bar; the whole box shows a tooltip (see <see cref="ResourceTips"/>).</summary>
    private static (Label, Control) Resource(HBoxContainer row, string name, Color color)
    {
        var box = new HBoxContainer { MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.Help };
        box.AddThemeConstantOverride("separation", 7);
        var dot = new Panel { CustomMinimumSize = new Vector2(10, 10), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        var ds = new StyleBoxFlat { BgColor = color };
        ds.SetCornerRadiusAll(5);
        dot.AddThemeStyleboxOverride("panel", ds);
        box.AddChild(dot);
        box.AddChild(UiTheme.Label(name, 14, UiTheme.TextDim));
        var value = UiTheme.Label("0", 16, UiTheme.Text, true);
        box.AddChild(value);
        row.AddChild(box);
        return (value, box);
    }

    private void BuildBottom(WorldView world, RtsCamera camera)
    {
        var bottom = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        bottom.AddThemeConstantOverride("separation", 8);
        bottom.SetAnchorsPreset(LayoutPreset.BottomWide);
        bottom.OffsetTop = -BottomHeight - 10;
        bottom.OffsetBottom = -10;
        bottom.OffsetLeft = 10;
        bottom.OffsetRight = -10;
        AddChild(bottom);

        var miniPanel = new PanelContainer { CustomMinimumSize = new Vector2(BottomHeight, BottomHeight) };
        var ms = UiTheme.Panel();
        ms.ContentMarginLeft = ms.ContentMarginRight = ms.ContentMarginTop = ms.ContentMarginBottom = 6;
        miniPanel.AddThemeStyleboxOverride("panel", ms);
        bottom.AddChild(miniPanel);
        var minimap = _minimap = new Minimap();
        miniPanel.AddChild(minimap);
        minimap.Init(_sim, world, camera, _player);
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

    /// <summary>Idle worker and idle army counters, sitting on top of the minimap like in the classics.</summary>
    private void BuildIdleButtons()
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 6);
        row.SetAnchorsPreset(LayoutPreset.BottomLeft);
        row.OffsetLeft = 10;
        row.OffsetTop = -BottomHeight - 10 - 6 - 44;
        row.OffsetBottom = -BottomHeight - 10 - 6;
        AddChild(row);
        (_idleWorkers, _idleWorkersCount) = IdleButton(row, "worker", "Ouvriers inactifs", ". (point)", military: false);
        (_idleArmy, _idleArmyCount) = IdleButton(row, "infantry", "Unités militaires inactives", ", (virgule)", military: true);
    }

    private (Button, Label) IdleButton(HBoxContainer row, string icon, string name, string key, bool military)
    {
        var b = new Button { CustomMinimumSize = new Vector2(74, 44), FocusMode = FocusModeEnum.None, TooltipText = $"{name} ({key})\nClic : la suivante   Ctrl + clic : toutes" };
        var tr = new TextureRect { Texture = _icons.Get(icon, _player), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
        tr.Position = new Vector2(6, 5);
        tr.Size = new Vector2(34, 34);
        b.AddChild(tr);
        var count = UiTheme.Label("0", 18, UiTheme.Text, true);
        count.Position = new Vector2(42, 9);
        count.MouseFilter = MouseFilterEnum.Ignore;
        b.AddChild(count);
        b.Pressed += () => _input.SelectIdle(military, Input.IsKeyPressed(Key.Ctrl) || Input.IsKeyPressed(Key.Meta));
        row.AddChild(b);
        return (b, count);
    }

    private void UpdateIdleButtons()
    {
        int workers = _input.IdleWorkers().Count, army = _input.IdleMilitary().Count;
        _idleWorkersCount.Text = workers.ToString();
        _idleWorkersCount.AddThemeColorOverride("font_color", workers > 0 ? UiTheme.Warning : UiTheme.TextDim);
        _idleWorkers.Modulate = workers > 0 ? Colors.White : new Color(1, 1, 1, 0.6f);
        _idleArmyCount.Text = army.ToString();
        _idleArmy.Modulate = army > 0 ? Colors.White : new Color(1, 1, 1, 0.6f);
    }

    public int IdleWorkersShown => int.Parse(_idleWorkersCount.Text);
    public Button IdleWorkersButton => _idleWorkers;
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
        holder.OffsetTop = 50;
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
        var foot = UiTheme.Label("Les boutons suivent la position des touches : constructions sur " + RowLabel(0) + " et " + RowLabel(CommandGrid.Columns) + ", ordres sur " + string.Join(" ", Enumerable.Range(CommandGrid.OrdersRow, 3).Select(CommandGrid.Label)) + ".\nOuvrier sélectionné : ces touches construisent, la caméra défile aux flèches, aux bords ou au clic molette.   F1 : fermer", 13, UiTheme.TextDim);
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
        ("Espace", "Centrer sur la sélection"),
        ("Origine (Fn + ←)", "Aller à la dernière alerte"),
        ("Retour arrière", "Vue précédente"),
        ("Clic molette", "Faire glisser la carte"),
        ("Clic droit minicarte", "Déplacement, ou l'ordre du mode attaque ou patrouille"),
        ("F3", "Pause (solo)"),
        ("F4", "Gouvernement : décrets, génie"),
        ("+ / - (AZERTY : = / ))", "Vitesse du jeu (solo)"),
        ("Échap", "Annuler / désélectionner"),
        ("F1", "Cette aide"),
    ];

    // Per frame -----------------------------------------------------------------------------------

    public override void _Process(double delta)
    {
        if (_sim == null) return;
        UpdateTopBar();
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
        _pauseBanner.Visible = _driver.Paused;
        _rates.Sample(_sim, _player);
        _tooltipTimer -= delta;
        if (_tooltipTimer <= 0)
        {
            _tooltipTimer = 0.5;
            // The hovered box keeps its text: Godot closes a tooltip whose text changes under the mouse.
            var hovered = GetViewport().GuiGetHoveredControl();
            var tips = new ResourceTips(_sim, _player, _rates);
            SetTip(_foodBox, hovered, tips.Food);
            SetTip(_materialsBox, hovered, tips.Materials);
            SetTip(_creditsBox, hovered, tips.Credits);
            SetTip(_popBox, hovered, tips.Population);
            SetTip(_energyBox, hovered, tips.Energy);
            SetTip(_climateBox, hovered, tips.Climate);
            SetTip(_cohesionBox, hovered, CohesionTip);
            SetTip(_kardashevBox, hovered, KardashevTip);
        }
        FadeMessages(delta);
        if (_sim.IsOver && _endScreen == null) ShowEndScreen();
    }

    private void UpdateTopBar()
    {
        var me = _sim.Players[_player];
        _food.Text = me.Food.ToIntFloor().ToString();
        _materials.Text = me.Materials.ToIntFloor().ToString();
        _credits.Text = me.Credits.ToIntFloor().ToString();
        _pop.Text = $"{me.PopUsed} / {me.PopCap}";
        _pop.AddThemeColorOverride("font_color", me.PopUsed >= me.PopCap ? UiTheme.Warning : UiTheme.Text);
        _energy.Text = $"{me.EnergyProduced} / {me.EnergyConsumed} MW";
        _energy.AddThemeColorOverride("font_color", me.EnergyConsumed > me.EnergyProduced ? UiTheme.Warning : UiTheme.Text);
        double climate = _sim.ClimateNanoDeg / 1e9;
        _climate.Text = $"+{climate.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',')} °C";
        _climate.AddThemeColorOverride("font_color", climate >= 2.0 ? UiTheme.Warning : climate >= 1.5 ? new Color(1f, 0.75f, 0.4f) : UiTheme.Text);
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
                sb.Append('q').Append(string.Join(",", e.ProductionQueue)).Append('r').Append(string.Join(",", e.ResearchQueue));
            sb.Append(';');
        }
        return sb.Append(SystemsSignature()).ToString();
    }

    // Info panel ------------------------------------------------------------------------------------

    private void RebuildInfo()
    {
        foreach (var c in _info.GetChildren()) { _info.RemoveChild(c); c.QueueFree(); }
        _refreshInfo = null;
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
        EntityKind.Unit => (_sim.UnitDef(e).Name, _sim.UnitDef(e).Key, _sim.UnitDef(e).Hp),
        EntityKind.Building => (_sim.BuildingDef(e).Name, _sim.BuildingDef(e).Key, _sim.BuildingDef(e).Hp),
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
        string owner = e.Owner < 0 ? "Ressource naturelle" : e.Owner == _player ? Texts.Nation(_sim.Players[e.Owner].Nation) : $"Ennemi - {Texts.Nation(_sim.Players[e.Owner].Nation)}";
        col.AddChild(UiTheme.Label(owner, 13, e.Owner == _player || e.Owner < 0 ? UiTheme.TextDim : UiTheme.Warning));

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
        var details = UiTheme.Label("", 13, UiTheme.TextDim);
        col.AddChild(details);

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
        if (e.Kind == EntityKind.Building && e.Owner == _player && (e.ProductionQueue.Count > 0 || e.ResearchQueue.Count > 0))
        {
            var row2 = new HBoxContainer();
            row2.AddThemeConstantOverride("separation", 6);
            _info.AddChild(row2);
            bool both = e.ProductionQueue.Count > 0 && e.ResearchQueue.Count > 0;
            if (e.ProductionQueue.Count > 0)
            {
                var items = e.ProductionQueue.Select(u => _sim.Content.Units[u]).Select(u => ((Texture2D?)_icons.Get(u.Key, _player), (Control?)null, $"{u.Name}\nClic : annuler (remboursé)")).ToList();
                int id = e.Id;
                queues.Add(AddQueue(row2, items, i => _input.CancelTrainAt(id, i), !both, cur =>
                {
                    if (cur.ProductionQueue.Count == 0) return (false, 0f, "");
                    var unit = _sim.Content.Units[cur.ProductionQueue[0]];
                    float frac = Mathf.Clamp(SimBridge.ToFloat(cur.ProductionProgress) / unit.TrainTicks, 0f, 1f);
                    int left = (int)Mathf.Ceil((1 - frac) * unit.TrainTicks / Simulation.TicksPerSecond);
                    return (cur.ProductionQueue.Count > 0, frac, $"{unit.Name} : {left} s   ({cur.ProductionQueue.Count}/{Simulation.MaxQueue})");
                }));
            }
            if (both) row2.AddChild(new ColorRect { Color = new Color(1, 1, 1, 0.12f), CustomMinimumSize = new Vector2(1, 40), SizeFlagsVertical = SizeFlags.ShrinkCenter });
            if (e.ResearchQueue.Count > 0)
            {
                var items = e.ResearchQueue.Select(t => { var (icon, art) = TechArt(t); return (icon, art, $"{_sim.Content.Techs[t].Name}\nClic : annuler (remboursé)"); }).ToList();
                int id = e.Id;
                queues.Add(AddQueue(row2, items, i => _input.CancelResearchAt(id, i), !both, cur =>
                {
                    if (cur.ResearchQueue.Count == 0) return (false, 0f, "");
                    var tech = _sim.Content.Techs[cur.ResearchQueue[0]];
                    float frac = Mathf.Clamp(SimBridge.ToFloat(cur.ResearchProgress) / tech.ResearchTicks, 0f, 1f);
                    int left = (int)Mathf.Ceil((1 - frac) * tech.ResearchTicks / Simulation.TicksPerSecond);
                    return (true, frac, $"{tech.Name} : {left} s");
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
                               Func<Entity, (bool Running, float Progress, string Label)> progress)
    {
        ColorRect? firstFill = null;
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
            }
            Control content = art ?? new TextureRect { Texture = icon, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
            content.MouseFilter = MouseFilterEnum.Ignore;
            content.SetAnchorsPreset(LayoutPreset.FullRect);
            if (art != null) { content.OffsetLeft = content.OffsetTop = 6; content.OffsetRight = content.OffsetBottom = -6; }
            slot.AddChild(content);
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
            var (running, frac, text) = progress(cur);
            if (!running) return;
            if (bar != null) bar.Value = 100.0 * frac;
            if (firstFill != null) firstFill.OffsetTop = -3 - 40 * frac;
            label.Text = text;
        });
    }

    private string Details(Entity e)
    {
        var lines = new List<string>();
        switch (e.Kind)
        {
            case EntityKind.Unit:
                var u = _sim.UnitDef(e);
                if (e.Owner == _player) lines.Add(Texts.Order(e) + (e.OrderQueue.Count > 0 ? $"  (+{e.OrderQueue.Count} en file)" : ""));
                if (e.CarryAmount > Kardashev.Sim.Math.Fix.Zero) lines.Add($"Transporte {e.CarryAmount.ToIntFloor()} {Texts.Resource(e.CarryKind)}");
                if (e.Owner == _player && u.CanBuild) lines.Add("Clic droit sur un chantier : aider   sur un bâtiment endommagé : réparer");
                lines.Add($"Dégâts {u.Damage}   Portée {SimBridge.ToFloat(u.Range):0.#}   Vision {u.SightTiles}" + (u.EnergyUpkeep > 0 ? $"   Énergie -{u.EnergyUpkeep} MW" : ""));
                break;
            case EntityKind.Building:
                var b = _sim.BuildingDef(e);
                if (!e.IsComplete) lines.Add($"En construction : {(int)(100 * SimBridge.ToFloat(e.BuildProgress) / b.BuildTicks)} %");
                var stats = new List<string>();
                if (b.EnergyDelta != 0) stats.Add(b.EnergyDelta > 0 ? $"Énergie +{b.EnergyDelta} MW" : $"Énergie {b.EnergyDelta} MW");
                if (b.PopProvided > 0) stats.Add($"Population +{b.PopProvided}");
                if (b.CreditsPerSecond > 0) stats.Add($"Crédits +{b.CreditsPerSecond}/s");
                if (b.EmissionsMilliDegPerMinute > 0) stats.Add("Émet du CO2");
                if (stats.Count > 0) lines.Add(string.Join("   ", stats));
                if (Texts.Blurb.TryGetValue(b.Key, out var blurb)) lines.Add(blurb);
                if (e.Owner == _player && e.IsComplete && b.Trains.Length > 0) lines.Add("Clic droit : point de ralliement (sur une ressource, les ouvriers iront la récolter)");
                break;
            default:
                lines.Add($"Réserve : {e.Amount} {Texts.Resource(_sim.NodeDef(e).Gives)}");
                break;
        }
        return string.Join("\n", lines);
    }

    private void MultiInfo(List<Entity> list)
    {
        var title = UiTheme.Label(list.All(e => e.Kind == EntityKind.Building) ? $"{list.Count} bâtiments sélectionnés" : $"{list.Count} unités sélectionnées", 16, UiTheme.Text, true);
        _info.AddChild(title);
        var flow = new HFlowContainer();
        flow.AddThemeConstantOverride("h_separation", 5);
        flow.AddThemeConstantOverride("v_separation", 5);
        _info.AddChild(flow);
        var bars = new List<(int Id, ProgressBar Bar, int Max)>();
        foreach (var e in list.Take(36))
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
                if (!CommandGrid.SlotOf.TryGetValue(d.Key, out int slot) || grid[slot] != null) continue;
                var cost = _sim.BuildingCost(_player, d);
                grid[slot] = new CommandButton(_icons.Get(d.Key, _player), "", slot, ShortCost(cost), BuildTooltip(d, slot), _ => _input.StartBuild(d.Index))
                {
                    Blocker = () => !_sim.MeetsRequirements(_player, d) ? MissingRequirement(d) : !me.CanAfford(cost) ? "Ressources insuffisantes" : null,
                };
            }

        // One building, or several of the same type (Ctrl + clic): production goes to the shortest queue.
        var buildings = list.Where(e => e.Kind == EntityKind.Building).ToList();
        if (units.Count == 0 && buildings.Count > 0 && buildings.All(b => b.DefIndex == buildings[0].DefIndex))
        {
            var bdef = _sim.BuildingDef(buildings[0]);
            AddResearchButtons(grid, buildings);
            foreach (var key in bdef.Trains)
            {
                var u = _sim.Content.Units[key];
                if (!CommandGrid.SlotOf.TryGetValue(u.Key, out int slot) || grid[slot] != null) continue;
                grid[slot] = new CommandButton(_icons.Get(u.Key, _player), "", slot, ShortCost(u.Cost), TrainTooltip(u, slot), shift => TrainFrom(buildings, u.Index, shift ? 5 : 1))
                {
                    Blocker = () => !buildings.Any(b => b.IsComplete) ? "Bâtiment en construction" : buildings.All(b => b.ProductionQueue.Count >= Simulation.MaxQueue) ? "File pleine"
                        : !me.CanAfford(u.Cost) ? "Ressources insuffisantes" : null,
                };
            }
            if (buildings.Count == 1 && buildings[0].ProductionQueue.Count > 0)
            {
                var b = buildings[0];
                grid[CommandGrid.CancelTrainSlot] = new CommandButton(null, "✕", CommandGrid.CancelTrainSlot, "", $"Annuler le dernier de la file, remboursé ({CommandGrid.Label(CommandGrid.CancelTrainSlot)})", _ => _input.CancelTrain(b.Id));
            }
        }

        if (units.Count > 0)
        {
            string a = CommandGrid.Label(CommandGrid.AttackMoveSlot), st = CommandGrid.Label(CommandGrid.StopSlot), p = CommandGrid.Label(CommandGrid.PatrolSlot);
            if (units.Any(e => _sim.UnitDef(e).Damage > 0))
                grid[CommandGrid.AttackMoveSlot] = new CommandButton(null, "⌖", CommandGrid.AttackMoveSlot, "", $"Attaque-déplacement ({a} ou A, puis clic) : avance et combat tout ce qui croise sa route\nMaj + clic : enchaîner les points", _ => _input.BeginAttackMove());
            grid[CommandGrid.StopSlot] = new CommandButton(null, "■", CommandGrid.StopSlot, "", $"Arrêter ({st} ou S) : annule aussi les ordres en file", _ => _input.StopSelected());
            grid[CommandGrid.PatrolSlot] = new CommandButton(null, "⇄", CommandGrid.PatrolSlot, "", $"Patrouille ({p} ou P, puis clic) : va-et-vient entre ici et le point, en combattant", _ => _input.BeginPatrol());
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
    private void TrainFrom(List<Entity> buildings, int unitDef, int count)
    {
        var planned = buildings.Where(b => b.IsComplete).Select(b => (b.Id, Count: b.ProductionQueue.Count)).ToList();
        for (int i = 0; i < count; i++)
        {
            int best = -1;
            for (int j = 0; j < planned.Count; j++)
                if (planned[j].Count < Simulation.MaxQueue && (best < 0 || planned[j].Count < planned[best].Count)) best = j;
            if (best < 0) break;
            _input.Train(planned[best].Id, unitDef);
            planned[best] = (planned[best].Id, planned[best].Count + 1);
        }
    }

    private static string ShortCost(Cost c)
    {
        var parts = new List<string>();
        if (c.Food > 0) parts.Add($"[color=#{UiTheme.Food.ToHtml(false)}]{c.Food}[/color]");
        if (c.Materials > 0) parts.Add($"[color=#{UiTheme.Materials.ToHtml(false)}]{c.Materials}[/color]");
        if (c.Credits > 0) parts.Add($"[color=#{UiTheme.Credits.ToHtml(false)}]{c.Credits}[/color]");
        return string.Join(" ", parts);
    }

    /// <summary>Hover text of a build button: role, cost, energy, income, prerequisites.</summary>
    private string BuildTooltip(BuildingDef d, int slot)
    {
        var sb = new StringBuilder();
        sb.Append(d.Name).Append("   (touche ").Append(CommandGrid.Label(slot)).Append(", Maj + clic : en poser plusieurs)\n");
        if (Texts.Blurb.TryGetValue(d.Key, out var blurb)) sb.Append(blurb).Append('\n');
        sb.Append("Coût : ").Append(Texts.CostText(_sim.BuildingCost(_player, d))).Append('\n');
        if (d.EnergyDelta != 0) sb.Append(d.EnergyDelta > 0 ? $"Énergie : produit {d.EnergyDelta} MW\n" : $"Énergie : consomme {-d.EnergyDelta} MW\n");
        if (d.CreditsPerSecond > 0) sb.Append($"Crédits : +{d.CreditsPerSecond}/s\n");
        if (d.FuelCentiPerSecond > 0) sb.Append($"Combustible : -{Texts.Number(d.FuelCentiPerSecond / 100.0)} Crédit/s\n");
        if (d.PopProvided > 0) sb.Append($"Population : +{d.PopProvided}\n");
        if (d.EmissionsMilliDegPerMinute > 0) sb.Append("Émet du CO2 : réchauffe le climat\n");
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

    private string TrainTooltip(UnitDef u, int slot)
    {
        var sb = new StringBuilder();
        sb.Append(u.Name).Append(" (").Append(CommandGrid.Label(slot)).Append(", Maj : 5 d'un coup)\n");
        sb.Append("Coût : ").Append(Texts.CostText(u.Cost)).Append('\n');
        sb.Append($"Points de vie {u.Hp}   Dégâts {u.Damage}   Population {u.Pop}\n");
        if (u.EnergyUpkeep > 0) sb.Append($"Consomme {u.EnergyUpkeep} MW\n");
        if (Texts.Blurb.TryGetValue(u.Key, out var blurb)) sb.Append(blurb);
        return sb.ToString().TrimEnd();
    }

    private bool TryHotkey(InputEventKey key)
    {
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
        foreach (var ev in events)
        {
            switch (ev.Type)
            {
                case SimEventType.NotEnoughResources when ev.B == _player:
                    ShowMessage("Ressources insuffisantes");
                    break;
                case SimEventType.PopulationCapped when ev.B == _player:
                    ShowMessage("Population maximale : construisez des logements", 6);
                    break;
                case SimEventType.BuildingCompleted when ev.B == _player:
                    if (_sim.Get(ev.A) is { } b) ShowMessage($"Construction terminée : {_sim.BuildingDef(b).Name}", 0);
                    break;
                case SimEventType.Attack:
                    if (_sim.Get(ev.B) is { } target && target.Owner == _player && _sim.Get(ev.A) is { } attacker && attacker.Owner != _player)
                        RaiseAlert(SimBridge.ToWorld(target.Position));
                    break;
            }
        }
        var me = _sim.Players[_player];
        foreach (var ev in events) HandleSystemsEvent(ev);
        if (me.EnergyConsumed > me.EnergyProduced) ShowMessage("Déficit d'énergie : la production ralentit", 30);
    }

    public void ShowMessage(string text) => ShowMessage(text, 1.5);

    /// <summary>An attack on us: remembered for the Home key, pinged on the minimap, announced at most every 20 s.</summary>
    public void RaiseAlert(Vector3 at)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        // A new fight elsewhere pings again; the same fight only refreshes the spot.
        if (_input.LastAlert is not { } last || last.DistanceTo(at) > 12f || now - _lastAlertTime > 5) _minimap.Ping(at);
        _input.LastAlert = at;
        _lastAlertTime = now;
        ShowMessage("Nous sommes attaqués !  Clic ou Origine : y aller", 20, () => _input.JumpToLastAlert());
    }

    private void ShowMessage(string text, double throttleSeconds, Action? onClick = null, Color? color = null)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (_messageThrottle.TryGetValue(text, out var last) && now - last < throttleSeconds) return;
        _messageThrottle[text] = now;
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

    // End of match -----------------------------------------------------------------------------------

    private void ShowEndScreen()
    {
        bool won = _sim.WinningTeam == _sim.Players[_player].Team;
        var root = new Control { MouseFilter = MouseFilterEnum.Stop };
        root.SetAnchorsPreset(LayoutPreset.FullRect);
        root.AddChild(new ColorRect { Color = new Color(0.01f, 0.02f, 0.03f, 0.72f), AnchorRight = 1, AnchorBottom = 1 });
        var center = new CenterContainer { AnchorRight = 1, AnchorBottom = 1 };
        root.AddChild(center);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(560, 0) };
        var ps = UiTheme.Panel(14);
        ps.ContentMarginLeft = ps.ContentMarginRight = 36;
        ps.ContentMarginTop = ps.ContentMarginBottom = 28;
        ps.BorderColor = won ? new Color(UiTheme.Good, 0.6f) : new Color(UiTheme.Warning, 0.6f);
        panel.AddThemeStyleboxOverride("panel", ps);
        center.AddChild(panel);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 14);
        panel.AddChild(col);

        bool planetary = _sim.Victory == VictoryKind.Planetary;
        var title = UiTheme.Label(won ? (planetary ? "Victoire planétaire" : "Victoire") : "Défaite", 46, won ? UiTheme.Good : UiTheme.Warning, true);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(title);
        int secs = _sim.Tick / Simulation.TicksPerSecond;
        string winner = Texts.Nation(_sim.Players.FirstOrDefault(p => p.Team == _sim.WinningTeam)?.Nation ?? "");
        string story = planetary
            ? won ? "Le Projet planétaire est achevé : votre pays fait passer l'humanité au type I de Kardashev." : $"L'adversaire ({winner}) a achevé son Projet planétaire : l'humanité passe au type I sans vous."
            : won ? "Le gouvernement adverse est tombé." : "Votre gouvernement est tombé.";
        var sub = UiTheme.Label(story, 16, UiTheme.TextDim);
        sub.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(sub);

        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 40);
        grid.AddThemeConstantOverride("v_separation", 8);
        col.AddChild(grid);
        var me = _sim.Players[_player];
        var foe = _sim.Players.First(p => p.Index != _player);
        void Row(string label, string a, string b, bool header = false)
        {
            grid.AddChild(UiTheme.Label(label, 15, UiTheme.TextDim));
            var la = UiTheme.Label(a, 15, header ? Palette.TeamColor(me.Index).Lightened(0.3f) : UiTheme.Text, true);
            var lb = UiTheme.Label(b, 15, header ? Palette.TeamColor(foe.Index).Lightened(0.3f) : UiTheme.Text, true);
            la.HorizontalAlignment = lb.HorizontalAlignment = HorizontalAlignment.Right;
            la.SizeFlagsHorizontal = lb.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            grid.AddChild(la);
            grid.AddChild(lb);
        }
        Row("", Texts.Nation(me.Nation), Texts.Nation(foe.Nation), true);
        Row("Ressources récoltées", me.TotalGathered.ToIntFloor().ToString(), foe.TotalGathered.ToIntFloor().ToString());
        Row("Unités éliminées", me.UnitsKilled.ToString(), foe.UnitsKilled.ToString());
        Row("Unités perdues", me.UnitsLost.ToString(), foe.UnitsLost.ToString());
        Row("Population finale", me.PopUsed.ToString(), foe.PopUsed.ToString());
        Row("Indice Kardashev", SystemsInfo.Kardashev(_sim, me.Index), SystemsInfo.Kardashev(_sim, foe.Index));
        Row("Satellites lancés", me.Launches.ToString(), foe.Launches.ToString());

        var extra = UiTheme.Label($"Durée {secs / 60} min {secs % 60:00} s   ·   Climat final +{(_sim.ClimateNanoDeg / 1e9).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',')} °C", 14, UiTheme.TextDim);
        extra.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(extra);

        var back = new Button { Text = "Retour au menu", CustomMinimumSize = new Vector2(240, 44), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        back.AddThemeFontSizeOverride("font_size", 17);
        back.Pressed += () => BackToMenu?.Invoke();
        col.AddChild(back);
        AddChild(root);
        _endScreen = root;
    }
}
