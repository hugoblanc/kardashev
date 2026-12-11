using System;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;

namespace Kardashev.Client.Watch;

/// <summary>
/// The explanation of a key moment, while the match waits: what happened and why it matters, in a short card high on
/// the screen so that the place the camera went to stays in view below it. A click, Space or Enter resumes.
/// </summary>
public sealed partial class MomentCard : PanelContainer
{
    public const float Width = 640;
    private Label _kind = null!, _when = null!, _title = null!, _why = null!, _foot = null!;
    private ColorRect _swatch = null!;

    public event Action? Closed;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        // Low on the screen: the place the camera went to stays in view above it, and the banners under the top bar too.
        SetAnchorsPreset(LayoutPreset.CenterBottom);
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Begin;
        OffsetLeft = -Width / 2;
        OffsetRight = Width / 2;
        OffsetBottom = -Hud.BottomHeight - 22;
        var st = UiTheme.Panel(12);
        st.ContentMarginLeft = st.ContentMarginRight = 24;
        st.ContentMarginTop = 16;
        st.ContentMarginBottom = 14;
        st.BorderColor = new Color(UiTheme.Accent, 0.7f);
        st.SetBorderWidthAll(2);
        st.BgColor = new Color(0.045f, 0.07f, 0.10f, 0.96f);
        AddThemeStyleboxOverride("panel", st);
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 8);
        AddChild(col);
        var head = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        head.AddThemeConstantOverride("separation", 10);
        col.AddChild(head);
        _swatch = new ColorRect { CustomMinimumSize = new Vector2(12, 12), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        head.AddChild(_swatch);
        _kind = UiTheme.Label("", 14, UiTheme.Accent, true);
        _kind.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(_kind);
        _when = UiTheme.Label("", 14, UiTheme.TextDim);
        head.AddChild(_when);
        _title = UiTheme.Label("", 22, UiTheme.Text, true);
        _title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(_title);
        _why = UiTheme.Label("", 16, UiTheme.Text);
        _why.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(_why);
        col.AddChild(new ColorRect { Color = new Color(1, 1, 1, 0.10f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore });
        _foot = UiTheme.Label("", 13, UiTheme.TextDim);
        col.AddChild(_foot);
        Visible = false;
    }

    public KeyMoment? Shown { get; private set; }

    public void Show(KeyMoment m, string map, bool rereading)
    {
        Shown = m;
        _kind.Text = KindName(m).ToUpperInvariant();
        _when.Text = $"{SystemsInfo.Clock(m.Tick)} · {map}";
        _title.Text = m.Title;
        _why.Text = m.Why;
        _foot.Text = rereading ? "Clic, Espace ou Entrée : fermer" : "Clic, Espace ou Entrée : reprendre   ·   E : ne plus s'arrêter sur les moments clés";
        _swatch.Color = m.Player >= 0 ? Palette.TeamColor(m.Player) : UiTheme.Accent;
        // Shrinks back to its text: a short card after a long one.
        OffsetTop = OffsetBottom;
        Visible = true;
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        Shown = null;
        Closed?.Invoke();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            AcceptEvent();
            Close();
        }
    }

    public static string KindName(KeyMoment m) => m.Kind switch
    {
        MomentKind.Chapter => "Point de départ",
        MomentKind.Age => m.Age > 0 ? $"Âge {m.Age}" : "Retour",
        MomentKind.Combat => "Combat",
        MomentKind.Genius => "Génie",
        MomentKind.Wonder => "Grand projet",
        MomentKind.Setback => "Revers",
        MomentKind.Climate => "Climat",
        MomentKind.Riots => "Cohésion",
        MomentKind.Eliminated => "Élimination",
        _ => "Fin de partie",
    };
}
