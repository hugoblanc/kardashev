using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;

namespace Kardashev.Client.Prototypes.Space.Boards;

/// <summary>
/// The age-3 board alone (--proto solar-map --layout duel|anneau-3|anneau-4|combat), for Hugo to judge the layout of
/// design-age3-stellaire.md section 1 on pictures: one still configuration, its legend, the free camera.
/// </summary>
public sealed partial class SolarMapProto : Node
{
    public static readonly string[] Layouts = ["duel", "anneau-3", "anneau-4", "combat"];

    private readonly string _layout;
    private readonly SolarBoard _board;
    private readonly bool _still;
    private BoardHud _hud = null!;

    /// <summary><paramref name="still"/> for a capture: no edge scrolling from a pointer that sits on another screen.</summary>
    public SolarMapProto(string layout, bool still)
    {
        _still = still;
        _layout = System.Array.IndexOf(Layouts, layout) >= 0 ? layout : "duel";
        _board = _layout switch
        {
            "anneau-3" => new SolarBoard(3, SolarScene.Map),
            "anneau-4" => new SolarBoard(4, SolarScene.Map, twoTeams: true),
            "combat" => new SolarBoard(2, SolarScene.Battle),
            _ => new SolarBoard(2, SolarScene.Map),
        };
        _board.Name = "Solar";
        // Seat colours as the game gives them: blue for you, green for allies, red and orange for enemies.
        Palette.AssignSeatColors(_board.TeamsByOwner, 0);
    }

    public override void _Ready()
    {
        _hud = new BoardHud(mapTabs: false, header: "Maquette - âge 3, le plateau du système solaire", captionWidth: 385) { Name = "Hud" };
        AddChild(_hud);
        AddChild(_board);
        _board.Cam.Camera.MakeCurrent();
        _board.Cam.KeyboardEnabled = _board.Cam.EdgeScroll = !_still;
        var (focus, zoom) = _layout switch
        {
            "combat" => (SolarBoard.Sun + new Vector3(13f, 0, -25f), 62f),
            // Three seats put a giant in the south gap, nearest the camera: a little further out to keep it whole.
            "anneau-3" => (SolarBoard.Sun + new Vector3(0, 0, 3f), 266f),
            _ => (SolarBoard.Sun + new Vector3(0, 0, -8f), 236f),
        };
        _board.Cam.LookAtPoint(focus);
        _board.Cam.SetZoom(zoom);
        var (title, body) = Caption();
        _hud.SetCaption(title, body);
        _hud.SetHints("Molette, bords d'écran, ZQSD : caméra  ·  Échap : quitter");
        FillLegend();
    }

    private (string, string) Caption() => _layout switch
    {
        "anneau-3" => ("Anneau à 3 joueurs",
            "Symétrie par rotation : chacun son arc de l'anneau de captage et sa Forge. Chaque écart entre deux voisins porte une planète rocheuse et une géante gazeuse."),
        "anneau-4" => ("Anneau à 4 joueurs, 2 contre 2",
            "Les alliés sont voisins : l'écart entre eux (en haut à droite pour vous) n'est pas disputé. Chaque Grand Faisceau est tourné vers un voisin ennemi."),
        "combat" => ("Combat sur l'anneau de captage",
            "Un raid chinois rase vos Segments par le bord est de votre arc ; vos corvettes quittent la Forge pour l'intercepter. Trois emplacements sont déjà calcinés."),
        _ => ("Duel : vous au nord, la Chine au sud",
            "Symétrie par miroir : Mars et Jupiter à l'est, Vénus et Saturne à l'ouest, à égale distance des deux Forges. Les deux Grands Faisceaux se font face côté est."),
    };

    private void FillLegend()
    {
        var side = _hud.Side;
        side.AddChild(UiTheme.Label(_layout == "anneau-4" ? "Joueurs (équipes)" : "Joueurs", 13, UiTheme.TextDim, bold: true));
        foreach (var seat in _board.Seats)
        {
            string team = _layout == "anneau-4" ? (seat.Team == 0 ? "  ·  votre équipe" : "  ·  adversaire") : "";
            side.AddChild(Row(Palette.TeamColor(seat.Owner), $"{seat.Name}{team}", square: true));
        }
        side.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        side.AddChild(UiTheme.Label("Légende", 13, UiTheme.TextDim, bold: true));
        side.AddChild(Row(new Color(1f, 0.92f, 0.55f), "Anneau de captage : un arc par joueur", square: false));
        side.AddChild(Row(Palette.TeamColor(0), "Emplacement de Segment (24 par joueur)", square: true));
        side.AddChild(Row(new Color(1f, 0.92f, 0.6f), "Segment d'essaim bâti : +Flux", square: true));
        side.AddChild(Row(new Color(1f, 0.86f, 0.4f), "Emplacement du Grand Faisceau", square: true));
        side.AddChild(Row(StockStyle.AdvancedMaterials, "Gisement de Mat. avancés", square: false));
        side.AddChild(Row(StockStyle.Helium3, "Hélium-3 des lunes", square: false));
        side.AddChild(Row(new Color(1f, 0.55f, 0.25f), "Soleil : infranchissable (rayon 12)", square: false));
        side.AddChild(Row(new Color(0.45f, 0.7f, 1f), "Terre : repère, ni obstacle ni gisement", square: false));
    }

    private static Control Row(Color colour, string text, bool square)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);
        var swatch = new Panel { CustomMinimumSize = new Vector2(12, 12), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        int r = square ? 2 : 6;
        swatch.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = colour, CornerRadiusTopLeft = r, CornerRadiusTopRight = r, CornerRadiusBottomLeft = r, CornerRadiusBottomRight = r });
        row.AddChild(swatch);
        row.AddChild(UiTheme.Label(text, 14, UiTheme.Text));
        return row;
    }

    public override void _Process(double delta)
    {
        _board.Advance((float)delta);
        _hud.Status = $"Soleil capté : {_board.SunShare} %";
        _hud.Refresh(0, _board, [_board]);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) GetTree().Quit();
    }
}
