using Godot;

namespace Kardashev.Client.Ui;

/// <summary>
/// The Kardashev scale on the left of the title screen, as on the site: from 0,7 (the Earth today) at the bottom to III
/// (the galaxy) at the top. The rail is lit up to the last age this version plays; the ages beyond read "bientôt".
/// On opening, the light climbs the rail once.
/// </summary>
public sealed partial class KardashevLadder : Control
{
    private static readonly (string Mark, string Name)[] Rungs =
        [("0,7", "La Terre"), ("I", "L'orbite"), ("II", "Le système solaire"), ("III", "La galaxie")];

    /// <summary>Rungs lit: one per age the menu offers.</summary>
    public int Playable { get; init; } = MatchSetupPanel.ClientMaxAge;

    private float _climb;
    private const float Top = 18, Bottom = 30;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(200, 470);
        for (int i = 0; i < Rungs.Length; i++)
        {
            bool lit = i < Playable;
            var mark = MenuStyle.Text(Rungs[i].Mark, i == 0 ? 30 : 24, lit ? MenuStyle.Chalk : MenuStyle.Faint, MenuStyle.HeadingFont);
            var name = MenuStyle.Text(lit ? Rungs[i].Name : Rungs[i].Name + " (bientôt)", 14, lit ? MenuStyle.Soft : MenuStyle.Faint, MenuStyle.StrongFont);
            var box = MenuStyle.Column(0);
            box.MouseFilter = MouseFilterEnum.Ignore;
            box.AddChild(mark);
            box.AddChild(name);
            box.Name = $"Rung{i}";
            AddChild(box);
        }
        Resized += Layout;
        Layout();
        var tween = CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenInterval(0.25f);
        tween.TweenMethod(Callable.From<float>(k => { _climb = k; QueueRedraw(); }), 0f, 1f, 1.4f);
    }

    private float RungY(int i) => Mathf.Lerp(Size.Y - Bottom, Top, i / (float)(Rungs.Length - 1));

    private void Layout()
    {
        for (int i = 0; i < Rungs.Length; i++)
        {
            var box = GetNode<Control>($"Rung{i}");
            box.Position = new Vector2(26, RungY(i) - 22);
            box.Size = box.GetCombinedMinimumSize();
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        const float x = 6;
        float bottom = RungY(0), lit = RungY(Playable - 1), top = RungY(Rungs.Length - 1);
        // The ages to come: a dotted rail.
        for (float y = lit; y > top; y -= 9) DrawLine(new Vector2(x, y), new Vector2(x, Mathf.Max(top, y - 4)), new Color(MenuStyle.Faint, 0.6f), 2);
        DrawLine(new Vector2(x, bottom), new Vector2(x, lit), new Color(MenuStyle.Chalk, 0.16f), 2);
        float climbed = Mathf.Lerp(bottom, lit, _climb);
        DrawLine(new Vector2(x, bottom), new Vector2(x, climbed), MenuStyle.Cyan, 2);
        for (int i = 0; i < Rungs.Length; i++)
        {
            float y = RungY(i);
            bool reached = y >= climbed - 0.5f;
            DrawLine(new Vector2(x - 6, y), new Vector2(x + 10, y), reached ? MenuStyle.Cyan : new Color(MenuStyle.Faint, 0.8f), 2);
        }
        // Where every match starts: the Earth of today.
        DrawCircle(new Vector2(x, bottom), 9, new Color(MenuStyle.Cyan, 0.25f));
        DrawCircle(new Vector2(x, bottom), 5, MenuStyle.Cyan);
        DrawCircle(new Vector2(x, climbed), 4, MenuStyle.Chalk);
    }
}
