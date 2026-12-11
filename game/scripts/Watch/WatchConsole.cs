using System;
using System.Collections.Generic;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;

namespace Kardashev.Client.Watch;

/// <summary>
/// The spectator's desk, in the bottom panel in place of the command grid: where the match stands and at what speed,
/// the switches (camera, dead times, explanations, next moment, QA note), the timeline of the match and what each AI is
/// doing. Every switch has its key, given in its tooltip.
/// </summary>
public sealed partial class WatchConsole : PanelContainer
{
    private Label _phase = null!, _speed = null!, _why = null!;
    private Button _camera = null!, _dead = null!, _explain = null!, _next = null!, _note = null!, _intentsButton = null!, _quit = null!;
    private GridContainer _intents = null!;
    private readonly List<(ColorRect Dot, Label Name, Label Text)> _rows = new();

    public MomentTimeline Timeline { get; } = new() { Name = "Timeline" };
    public Action? ToggleCamera, ToggleDeadTime, ToggleExplain, Next, Note, Quit;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);
        AddChild(col);

        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 10);
        col.AddChild(top);
        _phase = UiTheme.Label("", 15, UiTheme.Text, true);
        top.AddChild(_phase);
        _speed = UiTheme.Label("", 15, UiTheme.Accent, true);
        top.AddChild(_speed);
        _why = UiTheme.Label("", 13, UiTheme.TextDim);
        _why.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _why.ClipText = true;
        _why.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        top.AddChild(_why);

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 6);
        col.AddChild(buttons);
        _camera = Toggle(buttons, "Caméra auto", "Caméra réalisateur (R) : elle suit l'action d'une carte à l'autre.\nElle s'arrête dès que vous bougez la caméra ou choisissez une carte.", () => ToggleCamera?.Invoke());
        _dead = Toggle(buttons, "Temps morts accélérés", "L : accélérer les temps morts (x16 puis x32), revenir à la vitesse de lecture pour l'action.\nDécoché : toute la partie à la vitesse de lecture.\n+ et - : vitesse de lecture (x0,5 à x32).", () => ToggleDeadTime?.Invoke());
        _explain = Toggle(buttons, "Explications", "E : s'arrêter sur chaque moment clé avec une carte qui l'explique.", () => ToggleExplain?.Invoke());
        _next = Plain(buttons, "Moment suivant", "N : x32 jusqu'au prochain moment clé, puis retour à la vitesse de lecture.", () => Next?.Invoke());
        _note = Plain(buttons, "Noter (B)", "B ou F8 : noter ce moment pour la QA (temps, carte, caméra, capture, intentions des IA)\ndans le fichier de notes, avec le replay de la partie jusqu'ici.", () => Note?.Invoke());
        _intentsButton = Toggle(buttons, "IA", "I : afficher ce que pense chaque IA.", () => _intents.Visible = !_intents.Visible);
        _intentsButton.ButtonPressed = true;
        buttons.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _quit = Plain(buttons, "Quitter", "Revenir au menu.", () => Quit?.Invoke());

        col.AddChild(Timeline);

        var bottom = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        bottom.AddThemeConstantOverride("separation", 16);
        col.AddChild(bottom);
        _intents = new GridContainer { Columns = 2, Name = "Intents", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _intents.AddThemeConstantOverride("h_separation", 22);
        _intents.AddThemeConstantOverride("v_separation", 1);
        bottom.AddChild(_intents);
        bottom.AddChild(new VSeparator());
        _journal = new VBoxContainer { Name = "Journal", CustomMinimumSize = new Vector2(JournalWidth, 0) };
        _journal.AddThemeConstantOverride("separation", 1);
        _journal.AddChild(UiTheme.Label("Derniers moments", 13, UiTheme.TextDim, true));
        bottom.AddChild(_journal);
    }

    public const float JournalWidth = 400;
    public const int JournalLines = 4;
    private VBoxContainer _journal = null!;

    /// <summary>The newest moments, newest first, under the timeline's right end.</summary>
    public void AddToJournal(KeyMoment m)
    {
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 8);
        line.AddChild(new ColorRect { Color = m.Player >= 0 ? Palette.TeamColor(m.Player) : UiTheme.Accent, CustomMinimumSize = new Vector2(4, 13), SizeFlagsVertical = SizeFlags.ShrinkCenter });
        var time = UiTheme.Label(SystemsInfo.Clock(m.Tick), 13, UiTheme.Accent);
        time.CustomMinimumSize = new Vector2(40, 0);
        line.AddChild(time);
        var title = UiTheme.Label(m.Title, 13, UiTheme.Text);
        title.ClipText = true;
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.TooltipText = $"{m.Title}\n{m.Why}";
        title.MouseFilter = MouseFilterEnum.Pass;
        line.AddChild(title);
        _journal.AddChild(line);
        _journal.MoveChild(line, 1);
        while (_journal.GetChildCount() > JournalLines + 1)
        {
            var last = _journal.GetChild(_journal.GetChildCount() - 1);
            _journal.RemoveChild(last);
            last.QueueFree();
        }
    }

    private static Button Toggle(HBoxContainer row, string text, string tip, Action pressed)
    {
        var b = Plain(row, text, tip, pressed);
        b.ToggleMode = true;
        b.AddThemeStyleboxOverride("pressed", UiTheme.ButtonBox(new Color(0.07f, 0.30f, 0.42f), UiTheme.Accent));
        b.AddThemeStyleboxOverride("hover_pressed", UiTheme.ButtonBox(new Color(0.09f, 0.36f, 0.50f), UiTheme.Accent));
        return b;
    }

    private static Button Plain(HBoxContainer row, string text, string tip, Action pressed)
    {
        var b = new Button { Text = text, TooltipText = tip, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 28) };
        b.AddThemeFontSizeOverride("font_size", 13);
        b.Pressed += pressed;
        row.AddChild(b);
        return b;
    }

    public bool IntentsVisible { get => _intents.Visible; set { _intents.Visible = value; _intentsButton.SetPressedNoSignal(value); } }

    public void ShowState(string phase, string speed, string why, bool camera, bool deadTime, bool explain, bool skipping)
    {
        _phase.Text = phase;
        _speed.Text = speed;
        _why.Text = why;
        _camera.SetPressedNoSignal(camera);
        _dead.SetPressedNoSignal(deadTime);
        _explain.SetPressedNoSignal(explain);
        _next.Disabled = skipping;
    }

    public void ShowIntents(IReadOnlyList<Intent> intents, Func<int, string> name)
    {
        // Eight players on two columns, four or fewer on one: the lines stay long enough to read.
        _intents.Columns = intents.Count > 4 ? 2 : 1;
        while (_rows.Count < intents.Count)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 7);
            var dot = new ColorRect { CustomMinimumSize = new Vector2(10, 10), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            row.AddChild(dot);
            var n = UiTheme.Label("", 13, UiTheme.Text, true);
            row.AddChild(n);
            var t = UiTheme.Label("", 13, UiTheme.TextDim);
            t.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            t.ClipText = true;
            row.AddChild(t);
            row.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _intents.AddChild(row);
            _rows.Add((dot, n, t));
        }
        for (int i = 0; i < intents.Count; i++)
        {
            var it = intents[i];
            var (dot, n, t) = _rows[i];
            dot.Color = Palette.TeamColor(it.Player);
            n.Text = name(it.Player);
            string where = it.Stance.Length > 0 ? $"{it.ArmyMap}, {it.Stance}" : it.ArmyMap;
            t.Text = it.Out ? "éliminé"
                : $"âge {it.Age} · armée {it.Army}{(it.Army > 0 ? $" ({where})" : "")} · {it.Goal}";
            t.TooltipText = t.Text;
        }
    }
}
