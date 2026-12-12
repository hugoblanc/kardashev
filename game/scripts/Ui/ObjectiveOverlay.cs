using Godot;
using Kardashev.Client.Game;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// Over the neutral objectives of the Earth (M18): a capture bar above one being taken in sight, and under the pointer, a card
/// that says what it is, who holds it as far as the player knows, what it yields and how to take it.
/// </summary>
public sealed partial class ObjectiveOverlay : Control
{
    private Simulation _sim = null!;
    private TheatreViews _views = null!;
    private RtsCamera _camera = null!;
    private PlayerInput _input = null!;
    private int _player;

    /// <summary>Index of the objective whose card is shown, -1 for none (self-test).</summary>
    public int Hovered { get; private set; } = -1;

    public void Init(Simulation sim, TheatreViews views, RtsCamera camera, PlayerInput input, int player)
    {
        _sim = sim;
        _views = views;
        _camera = camera;
        _input = input;
        _player = player;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        Hovered = -1;
        if (_sim == null || _views.Current != Simulation.Ground || _views.View.Objectives is not { } view) return;
        foreach (var o in _sim.Objectives) DrawCapture(view, o);
        if (_input.HoverHint != null || GetViewport().GuiGetHoveredControl() != null || _camera.GroundPoint(_input.MousePos) is not { } ground) return;
        var at = SimBridge.ToFix(ground);
        if (_sim.ObjectiveAt(at) is { } hovered && view.SeenOf(hovered.Index).Explored)
        {
            Hovered = hovered.Index;
            DrawCard(hovered, view.SeenOf(hovered.Index));
        }
    }

    /// <summary>A bar in the colour of the team taking it, or "Disputé" when two teams stand in the zone.</summary>
    private void DrawCapture(ObjectiveView view, Objective o)
    {
        var seen = view.SeenOf(o.Index);
        if (!seen.Visible || !seen.Contested && (seen.CapturingTeam < 0 || seen.Progress <= 0)) return;
        var anchor = SimBridge.ToWorld(o.Centre, GroundHeight.At(_views.View.Map, SimBridge.ToFloat(o.Centre.X), SimBridge.ToFloat(o.Centre.Y)) + (o.Kind == ObjectiveKind.Relay ? 5f : 3.2f));
        var cam = _camera.Camera;
        if (cam.IsPositionBehind(anchor)) return;
        var p = cam.UnprojectPosition(anchor);
        const float w = 86f, h = 7f;
        var rect = new Rect2(p.X - w / 2, p.Y - h, w, h);
        float frac = Mathf.Clamp(seen.Progress / (float)_sim.ObjectiveDef(o).CaptureSeconds, 0f, 1f);
        var color = TeamColor(seen.CapturingTeam);
        DrawRect(rect.Grow(1.5f), new Color(0, 0, 0, 0.8f));
        DrawRect(new Rect2(rect.Position, new Vector2(w * frac, h)), color);
        string text = seen.Contested ? "Disputé" : o.Kind == ObjectiveKind.Depot && seen.Holder < 0 ? "Fouille" : "Prise";
        var font = UiTheme.Bold;
        var size = font.GetStringSize(text, HorizontalAlignment.Left, -1, 13);
        var textAt = new Vector2(p.X - size.X / 2, rect.Position.Y - 5);
        DrawStringOutline(font, textAt, text, HorizontalAlignment.Left, -1, 13, 4, new Color(0.02f, 0.04f, 0.06f, 0.9f));
        DrawString(font, textAt, text, HorizontalAlignment.Left, -1, 13, seen.Contested ? UiTheme.Warning : color.Lightened(0.25f));
    }

    /// <summary>The seat colour of the first player of a team taking an objective (its leader in the HUD's list).</summary>
    private Color TeamColor(int team)
    {
        foreach (var p in _sim.Players) if (p.Team == team) return ObjectiveView.HolderColor(p.Index);
        return ObjectiveView.HolderColor(-1);
    }

    /// <summary>"la" for the Antenne relais, the feminine one; "le" for the others.</summary>
    private static string Pronoun(Objective o) => o.Kind == ObjectiveKind.Relay ? "la" : "le";

    private void DrawCard(Objective o, ObjectiveView.Seen seen)
    {
        var def = _sim.ObjectiveDef(o);
        string holder = seen.Holder < 0 ? "Libre" : $"{(o.Kind == ObjectiveKind.Relay ? "Tenue" : "Tenu")} par : {Texts.PlayerName(_sim, seen.Holder, _player)}";
        if (o.Kind == ObjectiveKind.Depot && seen.Emptied) holder = seen.Holder < 0 ? "Déjà fouillé" : $"Fouillé par : {Texts.PlayerName(_sim, seen.Holder, _player)}";
        if (!seen.Visible && seen.Holder >= 0 && _sim.AreEnemies(_player, seen.Holder)) holder += " (dernière fois vu)";
        string yields = o.Kind switch
        {
            ObjectiveKind.Deposit => $"Rapporte {def.MaterialsPerMinute} matériaux par minute à qui le tient.",
            ObjectiveKind.Relay => $"Montre tout à {def.SightTiles} cases autour, à vous et à vos alliés.",
            _ => seen.Emptied ? "Il ne reste rien à prendre." : $"Contient {StockStyle.Flow(def.Loot)}, pour la première équipe qui le fouille.",
        };
        bool ours = seen.Holder >= 0 && !_sim.AreEnemies(_player, seen.Holder);
        string how = o.Kind == ObjectiveKind.Depot && seen.Emptied ? ""
            : ours ? $"Gardez des unités armées à côté : l'ennemi peut {Pronoun(o)} reprendre."
            : $"Unités armées seules dans le cercle pendant {def.CaptureSeconds} s : {(o.Kind == ObjectiveKind.Relay ? "elle" : "il")} est à vous.";
        string[] lines = how.Length > 0 ? [holder, yields, how] : [holder, yields];

        var font = UiTheme.Font;
        var bold = UiTheme.Bold;
        const int titleSize = 15, size = 13, pad = 10;
        float width = bold.GetStringSize(def.Name, HorizontalAlignment.Left, -1, titleSize).X;
        foreach (var l in lines) width = Mathf.Max(width, font.GetStringSize(l, HorizontalAlignment.Left, -1, size).X);
        float lineH = size + 5;
        var boxSize = new Vector2(width + 2 * pad, pad * 2 + titleSize + 6 + lines.Length * lineH);
        var at = _input.MousePos + new Vector2(20, 16);
        var screen = GetViewportRect().Size;
        at = new Vector2(Mathf.Min(at.X, screen.X - boxSize.X - 8), Mathf.Min(at.Y, screen.Y - boxSize.Y - 8));
        var box = new Rect2(at, boxSize);
        var accent = ObjectiveView.HolderColor(seen.Holder);
        DrawRect(box, new Color(0.04f, 0.06f, 0.08f, 0.92f));
        DrawRect(box, new Color(accent, 0.85f), false, 1.4f);
        float y = at.Y + pad + bold.GetAscent(titleSize);
        DrawString(bold, new Vector2(at.X + pad, y), def.Name, HorizontalAlignment.Left, -1, titleSize, accent.Lightened(0.2f));
        y += 6 + lineH;
        for (int i = 0; i < lines.Length; i++, y += lineH)
            DrawString(font, new Vector2(at.X + pad, y), lines[i], HorizontalAlignment.Left, -1, size, i == 0 ? UiTheme.Text : UiTheme.TextDim);
    }
}
