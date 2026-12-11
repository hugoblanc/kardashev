using System.Linq;
using Godot;

namespace Kardashev.Client.Ui;

/// <summary>
/// The map seed of a new match: empty, each match draws a new one; typed, that seed is kept. Under the field, the seed
/// of the last match, to play its map again.
/// </summary>
public sealed partial class SeedField : VBoxContainer
{
    public LineEdit Input { get; }
    private readonly Button _replay;
    private ulong _drawn = NewSeed();

    public SeedField()
    {
        AddThemeConstantOverride("separation", 4);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Input = new LineEdit
        {
            PlaceholderText = "Nouvelle à chaque partie", CustomMinimumSize = new Vector2(0, 40), MaxLength = 18,
            TooltipText = "Vide : chaque partie tire une nouvelle carte. Une graine tapée rejoue toujours la même carte.",
        };
        Input.TextChanged += t =>
        {
            var digits = new string(t.Where(char.IsAsciiDigit).ToArray());
            if (digits != t) { Input.Text = digits; Input.CaretColumn = digits.Length; }
        };
        AddChild(Input);
        _replay = new Button { Flat = true, Visible = false, Alignment = HorizontalAlignment.Left, FocusMode = FocusModeEnum.All };
        _replay.AddThemeFontOverride("font", MenuStyle.StrongFont);
        _replay.AddThemeFontSizeOverride("font_size", 14);
        foreach (var c in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color" })
            _replay.AddThemeColorOverride(c, c == "font_color" ? MenuStyle.Cyan : MenuStyle.Chalk);
        AddChild(_replay);
    }

    /// <summary>The seed the player typed, if any.</summary>
    public ulong? Fixed => ulong.TryParse(Input.Text.Trim(), out var s) ? s : null;

    /// <summary>The seed the match plays: the typed one, else the one drawn for it.</summary>
    public ulong Value => Fixed ?? _drawn;

    /// <summary>A new draw for the next match (a typed seed stays).</summary>
    public void Redraw() => _drawn = NewSeed();

    public void OfferReplay(ulong last)
    {
        _replay.Text = $"Rejouer la dernière carte : graine {last}";
        _replay.TooltipText = "Remet la graine de la dernière partie : même carte, mêmes positions de départ.";
        _replay.Visible = true;
        _replay.Pressed += () => Input.Text = last.ToString();
    }

    /// <summary>A row with its label in front of the field, not of the field and its replay line.</summary>
    public static HBoxContainer Row(SeedField field, float labelWidth)
    {
        var row = MenuStyle.Row("Graine", field, labelWidth);
        var label = row.GetChild<Label>(0);
        label.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        label.CustomMinimumSize = new Vector2(labelWidth, 40);
        return row;
    }

    private static ulong NewSeed() => GD.Randi() % 100000;
}
