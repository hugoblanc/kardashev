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
    private VBoxContainer _messages = null!;
    private readonly List<CommandButton> _buttons = new();
    private string _selectionSignature = "";
    private readonly Dictionary<string, double> _messageThrottle = new();
    private Control? _endScreen;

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
        input.HotkeyHandler = TryHotkey;
        input.Message += ShowMessage;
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
        row.AddThemeConstantOverride("separation", 26);
        bar.AddChild(row);
        _food = Resource(row, "Nourriture", UiTheme.Food);
        _materials = Resource(row, "Matériaux", UiTheme.Materials);
        _credits = Resource(row, "Crédits", UiTheme.Credits);
        row.AddChild(Separator());
        _pop = Resource(row, "Population", new Color(0.8f, 0.85f, 0.95f));
        _energy = Resource(row, "Énergie", UiTheme.Energy);
        _climate = Resource(row, "Climat", new Color(1f, 0.55f, 0.35f));
        row.AddChild(Separator());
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

    private static Label Resource(HBoxContainer row, string name, Color color)
    {
        var box = new HBoxContainer();
        box.AddThemeConstantOverride("separation", 7);
        var dot = new Panel { CustomMinimumSize = new Vector2(10, 10), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var ds = new StyleBoxFlat { BgColor = color };
        ds.SetCornerRadiusAll(5);
        dot.AddThemeStyleboxOverride("panel", ds);
        box.AddChild(dot);
        box.AddChild(UiTheme.Label(name, 14, UiTheme.TextDim));
        var value = UiTheme.Label("0", 16, UiTheme.Text, true);
        box.AddChild(value);
        row.AddChild(box);
        return value;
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
        var minimap = new Minimap();
        miniPanel.AddChild(minimap);
        minimap.Init(_sim, world, camera, _player);

        var infoPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bottom.AddChild(infoPanel);
        _info = new VBoxContainer();
        _info.AddThemeConstantOverride("separation", 6);
        infoPanel.AddChild(_info);

        var cmdPanel = new PanelContainer { CustomMinimumSize = new Vector2(5 * 60 + 4 * 6 + 26, 0) };
        bottom.AddChild(cmdPanel);
        _commands = new GridContainer { Columns = 5 };
        _commands.AddThemeConstantOverride("h_separation", 6);
        _commands.AddThemeConstantOverride("v_separation", 6);
        cmdPanel.AddChild(_commands);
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
        _speed.Text = _driver.Speed > 1.01 ? $"x{_driver.Speed:0}" : "";
        _speed.Visible = _speed.Text.Length > 0;
    }

    private string SelectionSignature()
    {
        var sb = new StringBuilder();
        sb.Append((int)_input.Mode);
        foreach (var e in _input.SelectedEntities)
        {
            sb.Append(e.Id).Append(e.IsComplete ? 'c' : 'u');
            if (e.Kind == EntityKind.Building) sb.Append('q').Append(e.ProductionQueue.Count).Append(string.Join(",", e.ProductionQueue));
            sb.Append(';');
        }
        return sb.ToString();
    }

    // Info panel ------------------------------------------------------------------------------------

    private void RebuildInfo()
    {
        foreach (var c in _info.GetChildren()) { _info.RemoveChild(c); c.QueueFree(); }
        _refreshInfo = null;
        var list = _input.SelectedEntities.ToList();
        if (list.Count == 0)
        {
            var hint = UiTheme.Label("Clic gauche pour sélectionner, glisser pour un groupe.\nClic droit pour donner un ordre. A + clic : attaque-déplacement.\nCtrl + 1..9 : créer un groupe. Espace : centrer la vue.", 14, UiTheme.TextDim);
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

        HBoxContainer? queue = null;
        if (e.Kind == EntityKind.Building && e.Owner == _player && e.ProductionQueue.Count > 0)
        {
            queue = new HBoxContainer();
            queue.AddThemeConstantOverride("separation", 6);
            _info.AddChild(queue);
            for (int i = 0; i < e.ProductionQueue.Count; i++)
            {
                var unit = _sim.Content.Units[e.ProductionQueue[i]];
                var slot = new Button { CustomMinimumSize = new Vector2(46, 46), FocusMode = FocusModeEnum.None, TooltipText = $"{unit.Name}\nClic : annuler le dernier de la file" };
                var tr = new TextureRect { Texture = _icons.Get(unit.Key, _player), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
                tr.SetAnchorsPreset(LayoutPreset.FullRect);
                slot.AddChild(tr);
                int id = e.Id;
                slot.Pressed += () => _input.CancelTrain(id);
                queue.AddChild(slot);
            }
            var prog = Bar(UiTheme.Accent, 160);
            prog.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            queue.AddChild(prog);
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
            if (queue != null && cur.ProductionQueue.Count > 0)
            {
                var unit = _sim.Content.Units[cur.ProductionQueue[0]];
                ((ProgressBar)queue.GetChild(queue.GetChildCount() - 1)).Value = 100.0 * SimBridge.ToFloat(cur.ProductionProgress) / unit.TrainTicks;
            }
        };
        _refreshInfo();
    }

    private string Details(Entity e)
    {
        var lines = new List<string>();
        switch (e.Kind)
        {
            case EntityKind.Unit:
                var u = _sim.UnitDef(e);
                if (e.Owner == _player) lines.Add(Texts.Order(e));
                if (e.CarryAmount > Kardashev.Sim.Math.Fix.Zero) lines.Add($"Transporte {e.CarryAmount.ToIntFloor()} {Texts.Resource(e.CarryKind)}");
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
                if (e.Owner == _player && e.IsComplete && b.Trains.Length > 0) lines.Add("Clic droit sur la carte : point de ralliement");
                break;
            default:
                lines.Add($"Réserve : {e.Amount} {Texts.Resource(_sim.NodeDef(e).Gives)}");
                break;
        }
        return string.Join("\n", lines);
    }

    private void MultiInfo(List<Entity> list)
    {
        var title = UiTheme.Label($"{list.Count} unités sélectionnées", 16, UiTheme.Text, true);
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
        _buttons.Clear();
        _slots = 0;
        var list = _input.SelectedEntities.Where(e => e.Owner == _player).ToList();
        if (list.Count == 0) return;
        var me = _sim.Players[_player];

        if (_input.Mode == InputMode.Build)
        {
            AddButton(new CommandButton(null, "✕", Key.Escape, "", "Annuler la construction (Échap ou clic droit)", _input.CancelMode));
            return;
        }

        bool hasBuilder = list.Any(e => e.Kind == EntityKind.Unit && _sim.UnitDef(e).CanBuild);
        bool hasUnits = list.Any(e => e.Kind == EntityKind.Unit);
        if (hasBuilder)
            foreach (var def in _sim.Content.Buildings.All)
            {
                var d = def;
                var btn = new CommandButton(_icons.Get(d.Key, _player), "", HotkeyOf(d.Key), ShortCost(d.Cost), BuildTooltip(d), () => _input.StartBuild(d.Index))
                {
                    Blocker = () => !_sim.MeetsRequirements(_player, d) ? "Prérequis manquant" : !me.CanAfford(d.Cost) ? "Ressources insuffisantes" : null,
                };
                AddButton(btn);
            }

        if (list.Count == 1 && list[0].Kind == EntityKind.Building)
        {
            var b = list[0];
            var bdef = _sim.BuildingDef(b);
            foreach (var key in bdef.Trains)
            {
                var u = _sim.Content.Units[key];
                var btn = new CommandButton(_icons.Get(u.Key, _player), "", HotkeyOf(u.Key), ShortCost(u.Cost), TrainTooltip(u), () => _input.Train(b.Id, u.Index))
                {
                    Blocker = () => !b.IsComplete ? "Bâtiment en construction" : b.ProductionQueue.Count >= Simulation.MaxQueue ? "File pleine"
                        : !me.CanAfford(u.Cost) ? "Ressources insuffisantes" : null,
                };
                AddButton(btn);
            }
            if (b.ProductionQueue.Count > 0)
                AddButton(new CommandButton(null, "✕", Key.None, "", "Annuler le dernier ordre de la file (remboursé)", () => _input.CancelTrain(b.Id)));
        }

        if (hasUnits)
        {
            while (_slots % 5 != 0) AddSpacer();
            AddButton(new CommandButton(null, "■", Key.S, "", "Arrêter (S)", _input.StopSelected));
            if (list.Any(e => e.Kind == EntityKind.Unit && _sim.UnitDef(e).Damage > 0))
                AddButton(new CommandButton(null, "⌖", Key.A, "", "Attaque-déplacement (A puis clic) : avance et combat tout ce qui croise sa route", _input.BeginAttackMove));
        }
    }

    private void AddButton(CommandButton b)
    {
        _commands.AddChild(b);
        _buttons.Add(b);
        _slots++;
    }

    private void AddSpacer()
    {
        _commands.AddChild(new Control { CustomMinimumSize = new Vector2(60, 60), MouseFilter = MouseFilterEnum.Ignore });
        _slots++;
    }

    private int _slots;

    private static Key HotkeyOf(string key) => Texts.Hotkeys.TryGetValue(key, out var k) ? k : Key.None;

    private static string ShortCost(Cost c)
    {
        var parts = new List<string>();
        if (c.Food > 0) parts.Add($"[color=#{UiTheme.Food.ToHtml(false)}]{c.Food}[/color]");
        if (c.Materials > 0) parts.Add($"[color=#{UiTheme.Materials.ToHtml(false)}]{c.Materials}[/color]");
        if (c.Credits > 0) parts.Add($"[color=#{UiTheme.Credits.ToHtml(false)}]{c.Credits}[/color]");
        return string.Join(" ", parts);
    }

    private string BuildTooltip(BuildingDef d)
    {
        var sb = new StringBuilder();
        sb.Append(d.Name).Append(" (").Append(OS.GetKeycodeString(HotkeyOf(d.Key))).Append(")\n");
        sb.Append("Coût : ").Append(Texts.CostText(d.Cost)).Append('\n');
        if (d.EnergyDelta != 0) sb.Append(d.EnergyDelta > 0 ? $"Produit {d.EnergyDelta} MW\n" : $"Consomme {-d.EnergyDelta} MW\n");
        if (d.PopProvided > 0) sb.Append($"Population +{d.PopProvided}\n");
        if (d.RequiresBuildings.Length > 0)
            sb.Append("Nécessite : ").Append(string.Join(", ", d.RequiresBuildings.Select(k => _sim.Content.Buildings[k].Name))).Append('\n');
        if (Texts.Blurb.TryGetValue(d.Key, out var blurb)) sb.Append(blurb);
        return sb.ToString().TrimEnd();
    }

    private string TrainTooltip(UnitDef u)
    {
        var sb = new StringBuilder();
        sb.Append(u.Name).Append(" (").Append(OS.GetKeycodeString(HotkeyOf(u.Key))).Append(")\n");
        sb.Append("Coût : ").Append(Texts.CostText(u.Cost)).Append('\n');
        sb.Append($"Points de vie {u.Hp}   Dégâts {u.Damage}   Population {u.Pop}\n");
        if (u.EnergyUpkeep > 0) sb.Append($"Consomme {u.EnergyUpkeep} MW\n");
        if (Texts.Blurb.TryGetValue(u.Key, out var blurb)) sb.Append(blurb);
        return sb.ToString().TrimEnd();
    }

    private bool TryHotkey(InputEventKey key)
    {
        foreach (var b in _buttons)
        {
            if (b.Hotkey == Key.None || b.Hotkey != key.Keycode || b.Hotkey == Key.Escape) continue;
            string? reason = b.Blocker?.Invoke();
            if (reason != null) { ShowMessage(reason); return true; }
            b.OnUse();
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
                        ShowMessage("Nous sommes attaqués !", 20);
                    break;
            }
        }
        var me = _sim.Players[_player];
        if (me.EnergyConsumed > me.EnergyProduced) ShowMessage("Déficit d'énergie : la production ralentit", 30);
    }

    public void ShowMessage(string text) => ShowMessage(text, 1.5);

    private void ShowMessage(string text, double throttleSeconds)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (_messageThrottle.TryGetValue(text, out var last) && now - last < throttleSeconds) return;
        _messageThrottle[text] = now;
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        var st = UiTheme.Panel(6);
        st.ContentMarginTop = st.ContentMarginBottom = 5;
        st.ContentMarginLeft = st.ContentMarginRight = 14;
        panel.AddThemeStyleboxOverride("panel", st);
        var l = UiTheme.Label(text, 15, text.Contains("attaqués") || text.Contains("insuffisantes") || text.Contains("Déficit") || text.Contains("maximale") || text.Contains("impossible") ? new Color(1f, 0.7f, 0.6f) : UiTheme.Text);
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

        var title = UiTheme.Label(won ? "Victoire" : "Défaite", 46, won ? UiTheme.Good : UiTheme.Warning, true);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(title);
        int secs = _sim.Tick / Simulation.TicksPerSecond;
        var sub = UiTheme.Label(won ? "Le gouvernement adverse est tombé." : "Votre gouvernement est tombé.", 16, UiTheme.TextDim);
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
