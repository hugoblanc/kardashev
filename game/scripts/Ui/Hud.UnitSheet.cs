using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The unit sheet in the selection panel (UnitSheet.cs): every figure of one unit on one line, what it beats and what
/// beats it on the next; for a mixed group, one chip per type whose tooltip is that type's sheet and whose hover shows
/// that type's range on the ground.
/// </summary>
public sealed partial class Hud
{
    /// <summary>The sheet line of the unit shown alone, for the self-test.</summary>
    public string UnitSheetText { get; private set; } = "";
    /// <summary>The type chips of a mixed group, for the self-test.</summary>
    public List<Button> TypeChips { get; } = new();

    /// <summary>Height the selection panel's content asks for, and the height it has (the bottom bar less the panel's margins).</summary>
    public (float Content, float Panel) InfoFit()
    {
        var panel = (Control)_info.GetParent();
        return (_info.GetCombinedMinimumSize().Y, BottomHeight - panel.GetThemeStylebox("panel").GetMinimumSize().Y);
    }

    private void AddUnitSheet(VBoxContainer col, Entity e)
    {
        var def = _sim.UnitDef(e);
        var entries = UnitSheet.Entries(_sim, _player, e.Owner, def, _sim.MaxHp(e));
        UnitSheetText = UnitSheet.Plain(entries, entries.Count);
        // Non-breaking spaces: the price wraps as a whole rather than leave a lone word on a line.
        string cost = UnitSheet.Bbcode([new("Coût", Texts.CostText(e.Owner == _player ? _sim.UnitCost(_player, def) : def.Cost).Replace(" ", "\u00A0"))]).Replace("[/color] ", "[/color]\u00A0");
        col.AddChild(SheetLabel(UnitSheet.Bbcode(entries) + "   " + cost, UiTheme.Text));
        // An opponent's unit too: knowing what beats it is the point.
        string matchups = UnitSheet.MatchupLine(_sim.Content, def);
        if (matchups.Length > 0) col.AddChild(SheetLabel(matchups, UiTheme.TextDim));
    }

    private static RichTextLabel SheetLabel(string bbcode, Color color)
    {
        var label = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore, Text = bbcode, SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        label.AddThemeFontSizeOverride("normal_font_size", 13);
        label.AddThemeColorOverride("default_color", color);
        return label;
    }

    /// <summary>Rows of chips and portraits a mixed group has in the panel at 1600 x 900: chips first, portraits after.</summary>
    private const int MixedGroupRows = 3;

    /// <summary>Portraits a row of the panel holds (46 wide, 5 apart).</summary>
    private int CellsPerRow => System.Math.Max(1, (int)((InfoWidth + 5) / 51));

    private float InfoWidth
    {
        get
        {
            var panel = (Control)_info.GetParent();
            return panel.Size.X - panel.GetThemeStylebox("panel").GetMinimumSize().X;
        }
    }

    /// <summary>
    /// One chip per unit type of a mixed selection, most numerous first: name, count and range; its tooltip is the
    /// type's sheet, and hovering it draws that type's range (<see cref="Render.RangeRings.TypeMeta"/>). The chips
    /// wrap on two rows at most, never widening the panel. Returns how many portraits are left room for (0 without chips).
    /// </summary>
    private int AddTypeSummary(List<Entity> list)
    {
        TypeChips.Clear();
        var types = list.Where(e => e.Kind == EntityKind.Unit).GroupBy(e => _sim.UnitDef(e))
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key.Index).ToList();
        if (types.Count < 2) return 0;
        var row = new HFlowContainer();
        row.AddThemeConstantOverride("h_separation", 5);
        row.AddThemeConstantOverride("v_separation", 4);
        _info.AddChild(row);
        float width = InfoWidth, x = 0;
        int rows = 1;
        foreach (var g in types)
        {
            var def = g.Key;
            var first = g.First();
            var chip = new Button
            {
                Text = UnitSheet.TypeChip(def, g.Count()), FocusMode = FocusModeEnum.None, Icon = _icons.Get(def.Key, System.Math.Max(0, first.Owner)),
                ExpandIcon = true, CustomMinimumSize = new Vector2(0, 26),
                TooltipText = $"{def.Name}\n{UnitSheet.Plain(UnitSheet.Entries(_sim, _player, first.Owner, def))}" +
                              string.Concat(Matchups.Lines(_sim.Content, def).Select(l => "\n" + l)) +
                              "\nClic : ne garder que ce type",
            };
            chip.AddThemeFontSizeOverride("font_size", 13);
            chip.AddThemeConstantOverride("icon_max_width", 20);
            string key = def.Key;
            var ids = g.Select(e => e.Id).ToList();
            chip.SetMeta(Render.RangeRings.TypeMeta, key);
            chip.Pressed += () => _input.Select(ids);
            row.AddChild(chip);
            float w = chip.GetCombinedMinimumSize().X;
            if (x > 0 && x + w > width) { rows++; x = 0; }
            if (rows > 2)
            {
                // A third row would push the portraits off the panel: the rest are counted instead.
                row.RemoveChild(chip);
                chip.QueueFree();
                row.AddChild(UiTheme.Label($"+{types.Count - TypeChips.Count} types", 13, UiTheme.TextDim));
                rows = 2;
                break;
            }
            x += w + 5;
            TypeChips.Add(chip);
        }
        return (MixedGroupRows - rows) * CellsPerRow;
    }
}
