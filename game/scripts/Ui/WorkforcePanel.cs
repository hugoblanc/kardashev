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
/// Where the workers of the map shown are (element 12 of manques-genre.md): a bar split by activity, then one chip per
/// activity with its count. Food and Materials always show on the Earth, the other stocks once someone gathers them;
/// building sites and repairs; idle; the rest (walking, sheltering, fighting). A chip selects its workers.
/// Balancing Food and Materials is the core loop of age 1: this spares counting the workers by hand.
/// </summary>
public sealed partial class WorkforcePanel : PanelContainer
{
    /// <summary>What a worker is doing, in display order after the stocks.</summary>
    public enum Activity { Gathering, Building, Idle, Other }

    /// <summary>One chip: its activity (and stock, for gathering), its workers, its label.</summary>
    public sealed record Group(Activity Activity, ResourceKind Stock, List<int> Ids, string Caption, Color Color);

    private Simulation _sim = null!;
    private PlayerInput _input = null!;
    private Func<bool> _hidden = null!;
    private int _player;
    private Label _title = null!;
    private Control _bar = null!;
    private GridContainer _chips = null!;
    private double _refresh;
    private string _shown = "";

    /// <summary>The groups as last drawn (self-test).</summary>
    public IReadOnlyList<Group> Groups { get; private set; } = [];

    public void Init(Simulation sim, PlayerInput input, int player, Func<bool> hidden)
    {
        _sim = sim;
        _player = player;
        _input = input;
        _hidden = hidden;
        MouseFilter = MouseFilterEnum.Ignore;
        var st = UiTheme.Panel(8);
        st.BgColor = new Color(UiTheme.PanelBg, 0.78f);
        st.ContentMarginLeft = st.ContentMarginRight = 8;
        st.ContentMarginTop = st.ContentMarginBottom = 5;
        AddThemeStyleboxOverride("panel", st);
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 4);
        AddChild(col);
        _title = UiTheme.Label("", 13, UiTheme.TextDim, true);
        _title.MouseFilter = MouseFilterEnum.Ignore;
        col.AddChild(_title);
        _bar = new Control { CustomMinimumSize = new Vector2(0, 6), MouseFilter = MouseFilterEnum.Ignore };
        _bar.Draw += DrawBar;
        col.AddChild(_bar);
        _chips = new GridContainer { Columns = 2, MouseFilter = MouseFilterEnum.Ignore };
        _chips.AddThemeConstantOverride("h_separation", 2);
        _chips.AddThemeConstantOverride("v_separation", 0);
        col.AddChild(_chips);
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (_sim == null || (_refresh -= delta) > 0) return;
        _refresh = 0.25;
        Refresh();
    }

    private void Refresh()
    {
        Groups = Count();
        int total = Groups.Sum(g => g.Ids.Count);
        Visible = !_hidden() && total > 0;
        if (!Visible) return;
        string signature = string.Join(",", Groups.Select(g => $"{g.Caption}{g.Ids.Count}"));
        if (signature == _shown) return;
        _shown = signature;
        _title.Text = $"{total} {Gatherers()}";
        foreach (var c in _chips.GetChildren()) { _chips.RemoveChild(c); c.QueueFree(); }
        foreach (var g in Groups.Where(g => g.Ids.Count > 0 || g.Activity is Activity.Gathering)) _chips.AddChild(Chip(g));
        _bar.QueueRedraw();
    }

    private string Gatherers() => _sim.Theatres[_input.Theatre].Def.Key == GameContent.GroundTheatre ? "ouvriers" : "récolteurs";

    /// <summary>The own gatherers of the map shown, by activity.</summary>
    private List<Group> Count()
    {
        var stocks = new SortedDictionary<ResourceKind, List<int>>();
        if (_sim.Theatres[_input.Theatre].Def.Key == GameContent.GroundTheatre)
        {
            stocks[ResourceKind.Food] = new List<int>();
            stocks[ResourceKind.Materials] = new List<int>();
        }
        var building = new List<int>();
        var idle = new List<int>();
        var other = new List<int>();
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || e.Owner != _player || !_input.OnShownMap(e) || !_input.IsWorker(e)) continue;
            if (Gathered(e) is { } kind)
            {
                if (!stocks.TryGetValue(kind, out var list)) stocks[kind] = list = new List<int>();
                list.Add(e.Id);
            }
            else if (e.Order is OrderKind.Build or OrderKind.Repair) building.Add(e.Id);
            else if (_input.IsIdle(e)) idle.Add(e.Id);
            else other.Add(e.Id);
        }
        var groups = stocks.Select(s => new Group(Activity.Gathering, s.Key, s.Value, StockStyle.Title(s.Key), StockStyle.Color(s.Key))).ToList();
        groups.Add(new Group(Activity.Building, default, building, "Chantiers", UiTheme.Accent));
        groups.Add(new Group(Activity.Idle, default, idle, "Inactifs", UiTheme.Warning));
        groups.Add(new Group(Activity.Other, default, other, "Autres", UiTheme.TextDim));
        return groups;
    }

    /// <summary>The stock a worker gathers or carries back, or null.</summary>
    private ResourceKind? Gathered(Entity e)
    {
        if (e.Order == OrderKind.ReturnCargo) return e.CarryKind;
        if (e.Order != OrderKind.Gather) return null;
        return _sim.Get(e.GatherTargetId) switch
        {
            { Kind: EntityKind.ResourceNode } node => _sim.NodeDef(node).Gives,
            { Kind: EntityKind.Building } farm => _sim.BuildingDef(farm).IsFarm ? ResourceKind.Food : e.CarryKind,
            _ => e.CarryKind,
        };
    }

    private Control Chip(Group g)
    {
        var chip = new Button { FocusMode = FocusModeEnum.None, Flat = true, MouseDefaultCursorShape = CursorShape.PointingHand, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        chip.TooltipText = $"{g.Caption} : {g.Ids.Count} " + Tip(g) + (g.Ids.Count > 0 ? "\nClic : les sélectionner" : "");
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 3);
        row.SetAnchorsPreset(LayoutPreset.FullRect);
        var dot = new Panel { CustomMinimumSize = new Vector2(8, 8), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        var ds = new StyleBoxFlat { BgColor = g.Color };
        ds.SetCornerRadiusAll(4);
        dot.AddThemeStyleboxOverride("panel", ds);
        row.AddChild(dot);
        var caption = UiTheme.Label(Short(g), 13, UiTheme.TextDim);
        caption.MouseFilter = MouseFilterEnum.Ignore;
        caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(caption);
        var count = UiTheme.Label(g.Ids.Count.ToString(), 13, g.Ids.Count > 0 ? UiTheme.Text : UiTheme.TextDim, true);
        count.MouseFilter = MouseFilterEnum.Ignore;
        row.AddChild(count);
        chip.AddChild(row);
        chip.CustomMinimumSize = new Vector2(76, 20);
        var ids = g.Ids.ToArray();
        chip.Pressed += () => { if (ids.Length > 0) _input.Select(ids); };
        return chip;
    }

    /// <summary>A caption that fits half the left column.</summary>
    private static string Short(Group g) => g.Activity switch
    {
        Activity.Building => "Chantiers",
        Activity.Idle => "Inactifs",
        Activity.Other => "Autres",
        _ => g.Stock switch
        {
            ResourceKind.Food => "Nourr.",
            ResourceKind.Materials => "Matér.",
            ResourceKind.AdvancedMaterials => "Mat. av.",
            ResourceKind.OrbitalMass => "Masse",
            ResourceKind.Helium3 => "Hélium",
            ResourceKind.ExoticMatter => "Exotique",
            _ => g.Caption,
        },
    };

    private string Tip(Group g) => g.Activity switch
    {
        Activity.Gathering => $"{Gatherers()} à la récolte",
        Activity.Building => $"{Gatherers()} construisent ou réparent",
        Activity.Idle => $"{Gatherers()} inactifs, sans ordre",
        _ => $"{Gatherers()} en marche, à l'abri ou au combat",
    };

    /// <summary>One segment per group, its width the group's share of the workers.</summary>
    private void DrawBar()
    {
        float width = _bar.Size.X, height = _bar.Size.Y;
        _bar.DrawRect(new Rect2(0, 0, width, height), new Color(0, 0, 0, 0.5f));
        int total = Groups.Sum(g => g.Ids.Count);
        if (total == 0) return;
        float x = 0;
        foreach (var g in Groups)
        {
            float w = width * g.Ids.Count / total;
            if (w > 0) _bar.DrawRect(new Rect2(x, 0, w, height), g.Color);
            x += w;
        }
    }
}
