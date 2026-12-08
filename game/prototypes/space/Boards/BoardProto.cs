using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kardashev.Client.Prototypes.Space.Boards;

/// <summary>
/// The board mock-up (--proto space-board): four maps, one per age, all alive at once, only one shown. A scripted
/// tour plays the same actions a player would (box selection, orders, harvest, descending into a planet and
/// climbing back), then hands over the controls. Maps: 0 ground (age 1), 1 Earth orbit, 2 solar system, 3 Orion arm.
/// </summary>
public sealed partial class BoardProto : Node
{
    private const string FreeHints =
        "Clic gauche glissé : sélection au cadre  ·  clic droit : ordre  ·  double-clic sur un cercle doré : descendre\n" +
        "Molette arrière en butée : remonter  ·  1 à 4 : changer de carte  ·  molette, bords d'écran, ZQSD : caméra  ·  Échap : quitter";

    private readonly Board[] _boards;
    private readonly ShotSeries _shots;
    private readonly List<(double At, Action Act)> _script = new();
    private BoardHud _hud = null!;
    private int _shown;
    private double _clock;
    private int _nextStep;
    private bool _free;
    private (int Target, bool Down)? _cutPending;
    private (Board Board, Vector3 F0, Vector3 F1, float Z0, float Z1, double T0, double T1)? _tween;
    private Vector2? _dragFrom;
    private (Vector2 From, Vector2 To, double T0, double T1)? _scriptedBox;

    public BoardProto(ProtoBase ground, string? seriesDir, int? start)
    {
        _boards = [new GroundBoard(ground), new OrbitBoard(), new SolarBoard(), new ArmBoard()];
        for (int i = 0; i < _boards.Length; i++) _boards[i].Name = $"Map{i + 1}";
        _shown = start ?? 2;
        _free = start != null;
        _shots = new ShotSeries(seriesDir, "plateau",
        [
            (2.5, "3-systeme"), (4.95, "3-selection-au-cadre"), (8.5, "3-ordre-de-mouvement"), (13.4, "3-combat-jupiter"),
            (16.8, "3-recolte-ceinture"), (19.55, "raccord-descente-vers-orbite"), (22.2, "2-orbite-terrestre"),
            (25.2, "2-cargos-vers-la-lune"), (27.8, "raccord-descente-vers-sol"), (30.2, "1-terre-toujours-en-jeu"),
            (31.7, "raccord-remontee-vers-orbite"), (37.65, "raccord-remontee-vers-bras"), (40.6, "4-bras-orion"), (45.6, "4-assaut-sirius"),
        ]);
        if (!_free) Script();
    }

    public override void _Ready()
    {
        _hud = new BoardHud { Name = "Hud" };
        AddChild(_hud);
        _hud.TabPressed += i => TakeOver(() => Switch(i, i < _shown));
        // Every board is built once in the tree, then only the shown one stays: the others keep running off-screen.
        foreach (var b in _boards) AddChild(b);
        foreach (var b in _boards.Where((_, i) => i != _shown)) RemoveChild(b);
        Show(_shown);
        _hud.SetHints(_free ? FreeHints : "Visite commentée en cours  ·  un clic ou une touche reprend la main");
        if (_free) _hud.SetCaption("", "");
    }

    public override void _ExitTree()
    {
        foreach (var b in _boards.Where(b => b.GetParent() == null)) b.Free();
    }

    private Board Current => _boards[_shown];

    private void Show(int index)
    {
        _shown = index;
        if (Current.GetParent() == null) AddChild(Current);
        Current.Cam.Camera.MakeCurrent();
        // During the tour the script drives the camera: keys and screen edges would fight it.
        Current.Cam.KeyboardEnabled = Current.Cam.EdgeScroll = _free;
    }

    // The tour -----------------------------------------------------------------------------------------------------

    private void At(double t, Action act) => _script.Add((t, act));

    private void Caption(double t, string title, string body) => At(t, () => _hud.SetCaption(title, body));

    private void Move(double t0, double t1, int board, Vector3 focus, float zoom) =>
        At(t0, () => _tween = (_boards[board], _boards[board].Cam.Focus, focus, Zoom(_boards[board]), zoom, t0, t1));

    private static float Zoom(Board b) => b.Cam.Camera.Position.Length();

    private void Script()
    {
        var solar = (SolarBoard)_boards[2];
        var fleetAt = SolarBoard.TourFleetAt + new Vector3(2.6f, 0, 2.6f);
        At(0, () =>
        {
            solar.Cam.LookAtPoint(new Vector3(114, 0, 116));
            solar.Cam.SetZoom(165);
        });
        Caption(0, "Âge 3 - le système solaire est un plateau",
            "Même caméra que l'âge 1 (inclinaison 55°, molette, bords d'écran) et même logique : une base par joueur (la Forge stellaire), des récolteurs, des flottes. " +
            "Les planètes ne tournent pas, une carte doit rester immobile pour être jouable, et les distances sont compressées.");
        Move(2.8, 4.0, 2, fleetAt + new Vector3(0, 0, 2), 48);
        Caption(3.6, "Sélection au cadre, comme à l'âge 1",
            "Neuf corvettes prises d'un cadre : anneaux de sélection, panneau du bas et ordres sont ceux du jeu actuel.");
        At(4.2, () =>
        {
            var pts = solar.Crafts.Where(c => c.Team == 0 && c.Role == CraftRole.Warship).Select(c => solar.Cam.Camera.UnprojectPosition(c.Position)).ToList();
            var min = new Vector2(pts.Min(p => p.X), pts.Min(p => p.Y)) - new Vector2(40, 34);
            var max = new Vector2(pts.Max(p => p.X), pts.Max(p => p.Y)) + new Vector2(40, 30);
            _scriptedBox = (min, max, 4.2, 4.9);
        });
        At(5.1, () => _scriptedBox = null);
        At(5.4, () => solar.Order(SolarBoard.JupiterAt + new Vector3(-17, 0, 21)));
        Caption(5.4, "Clic droit : la flotte part vers Jupiter",
            "Une flotte est un groupe d'unités : elle va en ligne droite et en formation, sans couloir ni graphe.");
        Move(5.6, 8.0, 2, new Vector3(165, 0, 150), 105);
        Move(10.0, 12.0, 2, SolarBoard.JupiterAt + new Vector3(-14, 0, 17), 46);
        Caption(11, "Combat devant Jupiter",
            "Même règle qu'au sol : portée, cadence de tir, points de structure. L'onglet « Système solaire » signale le combat même quand on regarde une autre carte.");
        At(14.0, () => solar.SelectInRect(new Rect2()));
        Move(14.0, 15.4, 2, SolarBoard.FirstDeposit.Lerp(SolarBoard.HomeForge, 0.45f), 40);
        Caption(14, "Récolte dans la ceinture d'astéroïdes",
            "Les Essaims de construction font la navette entre les gisements (lueur violette) et la Forge stellaire, comme les ouvriers entre le minerai et le QG. La ressource change, le geste reste.");
        Move(17.0, 18.2, 2, SolarBoard.EarthAt + new Vector3(0, 0, 3), 34);
        Caption(17, "Descendre sur une planète",
            "Double-clic sur le cercle doré de la Terre (ou onglet 2) : on plonge dans la carte de l'âge 2, qui a continué de tourner pendant ce temps.");
        Move(18.5, 19.1, 2, SolarBoard.EarthAt, solar.MinZoom);
        At(19.15, () => Switch(1, down: true));

        var orbit = (OrbitBoard)_boards[1];
        Caption(19.2, "Âge 2 - la Terre et son orbite en plateau",
            "Le globe est posé au milieu de la carte comme un relief. Autour : les orbites où l'on construit stations et satellites solaires, l'anneau de débris à recycler, la Lune et son hélium-3, le point L1 disputé.");
        At(19.6, () =>
        {
            foreach (var c in orbit.Crafts) c.Selected = c.Team == 0 && c.Role == CraftRole.Warship;
            orbit.Order(OrbitBoard.L1 + new Vector3(4, 0, -3));
            foreach (var c in orbit.Crafts) c.Selected = false;
        });
        Move(20.4, 21.6, 1, new Vector3(112, 0, 110), 160);
        Move(22.6, 23.8, 1, OrbitBoard.MoonAt.Lerp(OrbitBoard.EarthCentre, 0.42f) + new Vector3(0, 0, 8), 58);
        Caption(22.6, "Cargos vers la Lune",
            "Les cargos chargent l'hélium-3 sur le régolithe lunaire et le livrent au dock en orbite basse : la boucle de récolte de l'âge 1, à l'échelle de l'orbite. Au fond, les flottes se disputent L1.");
        Move(25.6, 26.6, 1, OrbitBoard.Region with { Y = 0 } + new Vector3(0, 0, 4), 40);
        Caption(25.6, "Redescendre sur l'âge 1",
            "Cercle doré sur les États-Unis : retour sur la vraie carte de l'âge 1, toujours en cours. La Chine y est encore, et pour l'éliminer il faut la battre là aussi.");
        Move(26.7, 27.3, 1, OrbitBoard.Region with { Y = 0 }, orbit.MinZoom);
        At(27.35, () => Switch(0, down: true));
        Caption(27.4, "Âge 1 - la carte d'aujourd'hui, toujours en jeu",
            "La vraie simulation, jouée par deux IA depuis le début (la maquette ne branche pas les commandes du joueur sur cette carte). À droite, les quatre cartes de la partie et qui occupe chacune : la Chine est partout, il faudra la battre partout.");

        Move(30.6, 31.2, 0, ((GroundBoard)_boards[0]).Home, 52);
        At(31.25, () => Switch(1, down: false));
        Caption(31.3, "Remonter : dézoomer au-delà du maximum",
            "Molette arrière en butée (ou onglet) : la carte du dessus s'ouvre centrée sur l'endroit qu'on quitte. Le raccord est l'image figée de la carte quittée, qui rétrécit en s'effaçant.");
        Move(33.4, 34.0, 1, OrbitBoard.EarthCentre, orbit.MaxZoom);
        At(34.05, () => Switch(2, down: false));
        Move(36.4, 37.0, 2, SolarBoard.Sun, solar.MaxZoom);
        At(37.05, () => Switch(3, down: false));

        var arm = (ArmBoard)_boards[3];
        Caption(37.1, "Âge 4 - un bras galactique en plateau",
            "Pas de graphe : un espace continu. Les étoiles sont les sites de construction (un essaim de Dyson est la base de cet âge), les nébuleuses sont les champs à récolter, les flottes traversent le vide.");
        At(39.0, () =>
        {
            foreach (var c in arm.Crafts) c.Selected = c.Team == 0 && c.Role == CraftRole.Warship;
            arm.Order(new Vector3(204, 0, 104));
        });
        Move(38.6, 40.2, 3, new Vector3(150, 0, 128), 195);
        Caption(41.6, "Âge 4 - l'assaut sur Sirius",
            "Douze croiseurs envoyés d'un clic droit, les mêmes ordres qu'à l'âge 1 : seule l'échelle a changé.");
        Move(41.6, 43.0, 3, new Vector3(200, 0, 108), 72);
        At(46.5, () => TakeOver(() => { }));
        var sorted = _script.OrderBy(s => s.At).ToList();
        _script.Clear();
        _script.AddRange(sorted);
    }

    /// <summary>Camera of the board we arrive on: where it starts and where it settles, given where we come from.</summary>
    private (Vector3 Focus, float Start, float Settle) Arrival(int target, int from, bool down)
    {
        var b = _boards[target];
        var focus = (target, from) switch
        {
            (0, _) => ((GroundBoard)b).Home,
            (1, 0) => OrbitBoard.Region with { Y = 0 },
            (1, _) => OrbitBoard.EarthCentre,
            (2, 1) => SolarBoard.EarthAt,
            (2, _) => SolarBoard.Sun,
            _ => ArmBoard.Sol,
        };
        float settle = target switch { 0 => 30f, 1 => 118f, 2 => 120f, _ => 150f };
        return (focus, down ? b.MaxZoom : b.MinZoom, down && target != 0 ? settle * 0.85f : settle);
    }

    private void Switch(int target, bool down)
    {
        if (target == _shown || target < 0 || target >= _boards.Length) return;
        _cutPending = (target, down);
        _hud.Chrome = false;
    }

    private void Cut(int target, bool down)
    {
        var frame = GetViewport().GetTexture().GetImage();
        _hud.Chrome = true;
        int from = _shown;
        foreach (var c in Current.Crafts) c.Selected = false;
        RemoveChild(Current);
        Show(target);
        var (focus, start, settle) = Arrival(target, from, down);
        Current.Cam.LookAtPoint(focus);
        Current.Cam.SetZoom(start);
        _tween = (Current, focus, focus, start, settle, _clock, _clock + 1.5);
        _hud.CrossFade(frame, 1.1f, down ? 2.6f : 0.35f);
    }

    // Frame loop and input -------------------------------------------------------------------------------------

    public override void _Process(double delta)
    {
        double dt = _shots.Step(delta, _clock);
        _clock += dt;
        if (_cutPending is { } cut)
        {
            _cutPending = null;
            Cut(cut.Target, cut.Down);
        }
        while (!_free && _nextStep < _script.Count && _script[_nextStep].At <= _clock) _script[_nextStep++].Act();
        if (_tween is { } tw)
        {
            float k = Mathf.SmoothStep(0f, 1f, (float)Mathf.Clamp((_clock - tw.T0) / Math.Max(1e-3, tw.T1 - tw.T0), 0, 1));
            tw.Board.Cam.LookAtPoint(tw.F0.Lerp(tw.F1, k));
            tw.Board.Cam.SetZoom(Mathf.Lerp(tw.Z0, tw.Z1, k));
            if (k >= 1f) _tween = null;
        }
        if (_scriptedBox is { } box)
        {
            float k = Mathf.SmoothStep(0f, 1f, (float)Mathf.Clamp((_clock - box.T0) / (box.T1 - box.T0), 0, 1));
            var rect = new Rect2(box.From, box.From.Lerp(box.To, k) - box.From);
            _hud.ShowBox(rect);
            Current.SelectInRect(rect);
        }
        else if (_dragFrom == null) _hud.ShowBox(null);
        foreach (var b in _boards) b.Advance((float)dt);
        _hud.Advance((float)dt);
        _hud.Refresh(_shown, Current, _boards);
        if (_shots.Update(GetViewport(), _clock)) GetTree().Quit();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
        {
            GetTree().Quit();
            return;
        }
        if (_shots.Active) return;
        if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode is >= Key.Key1 and <= Key.Key4) TakeOver(() => Switch((int)(key.Keycode - Key.Key1), key.Keycode - Key.Key1 < _shown));
            else TakeOver(() => { });
            return;
        }
        if (e is InputEventMouseButton { Pressed: true } && !_free) TakeOver(() => { });
        if (e is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left && mb.Pressed && mb.DoubleClick && Current.PortalAt(mb.Position) is { } portal)
                TakeOver(() => Switch(portal.Target, portal.Target < _shown));
            else if (mb.ButtonIndex == MouseButton.Left && mb.Pressed) TakeOver(() => _dragFrom = mb.Position);
            else if (mb.ButtonIndex == MouseButton.Left && _dragFrom is { } from)
            {
                var rect = new Rect2(from, mb.Position - from).Abs();
                Current.SelectInRect(rect.Size.Length() < 6 ? rect.Grow(14) : rect);
                _dragFrom = null;
                _hud.ShowBox(null);
            }
            else if (mb.ButtonIndex == MouseButton.Right && mb.Pressed && Current.Cam.GroundPoint(mb.Position) is { } point)
                TakeOver(() => Current.Order(point));
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed && _shown < _boards.Length - 1 && Zoom(Current) >= Current.MaxZoom - 0.5f)
                TakeOver(() => Switch(_shown + 1, down: false));
        }
        else if (e is InputEventMouseMotion mm && _dragFrom is { } start)
        {
            var rect = new Rect2(start, mm.Position - start).Abs();
            _hud.ShowBox(rect);
            Current.SelectInRect(rect);
        }
    }

    /// <summary>Any player action ends the tour and hands the controls over.</summary>
    private void TakeOver(Action act)
    {
        if (!_free)
        {
            _free = true;
            _tween = null;
            _scriptedBox = null;
            _hud.SetCaption("", "");
            _hud.SetHints(FreeHints);
            Current.Cam.KeyboardEnabled = Current.Cam.EdgeScroll = true;
        }
        act();
    }
}
