using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.World;

namespace Kardashev.Client.Ui.Guide;

/// <summary>The pictures of the guide, read at run time from game/assets/guide like the .glb models (no import step).</summary>
public sealed class GuideArt
{
    public const string Folder = "res://assets/guide";
    private readonly Dictionary<string, Texture2D?> _cache = new();

    /// <summary>Pictures asked for and not found: the guide check fails on any.</summary>
    public HashSet<string> Missing { get; } = new();

    public Texture2D? Get(string name)
    {
        if (_cache.TryGetValue(name, out var cached)) return cached;
        string path = $"{Folder}/{name}.png";
        Texture2D? tex = null;
        // The bytes of the file itself, packed as is (importer "keep", tools/export-mac.sh): Image.LoadFromFile on a res://
        // path warns that it "will not work on export", and an imported texture would need the import cache.
        var bytes = FileAccess.FileExists(path) ? FileAccess.GetFileAsBytes(path) : [];
        var img = new Image();
        if (bytes.Length > 0 && img.LoadPngFromBuffer(bytes) == Error.Ok) tex = ImageTexture.CreateFromImage(img);
        if (tex == null) Missing.Add(name);
        return _cache[name] = tex;
    }
}

/// <summary>What a guide page shows above its lines: a capture, cards, a diagram read from the content.</summary>
public static class GuideVisuals
{
    /// <summary>Room for the visual of a page, in virtual pixels of the 1600 x 900 canvas.</summary>
    public static readonly Vector2 Size = new(1180, 480);

    public static Control Picture(GuideArt art, string name, Vector2? size = null)
    {
        var tex = art.Get(name);
        if (tex == null)
        {
            var missing = UiTheme.Label($"Image manquante : {name}", 15, UiTheme.Warning);
            missing.HorizontalAlignment = HorizontalAlignment.Center;
            missing.VerticalAlignment = VerticalAlignment.Center;
            missing.CustomMinimumSize = size ?? Size;
            return missing;
        }
        return new TextureRect
        {
            Texture = tex, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = size ?? Size, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    private static PanelContainer Card(float width)
    {
        var card = new PanelContainer { CustomMinimumSize = new Vector2(width, 0), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        var st = UiTheme.Panel(10);
        st.BgColor = new Color(0.07f, 0.11f, 0.15f, 0.95f);
        st.ContentMarginLeft = st.ContentMarginRight = 10;
        st.ContentMarginTop = st.ContentMarginBottom = 10;
        card.AddThemeStyleboxOverride("panel", st);
        return card;
    }

    private static Label Wrapped(string text, int size, Color color, float width, bool bold = false)
    {
        var l = UiTheme.Label(text, size, color, bold);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    /// <summary>Side by side cards: a picture, a title, a short text.</summary>
    public static Control Cards(GuideArt art, IReadOnlyList<(string Image, string Title, string Text)> cards)
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, CustomMinimumSize = Size };
        row.AddThemeConstantOverride("separation", 14);
        float width = (Size.X - 14 * (cards.Count - 1)) / cards.Count - 20;
        foreach (var (image, title, text) in cards)
        {
            var card = Card(width + 20);
            var col = new VBoxContainer();
            col.AddThemeConstantOverride("separation", 8);
            col.AddChild(Picture(art, image, new Vector2(width, width * 0.62f)));
            col.AddChild(Wrapped(title, 20, UiTheme.Accent, width, true));
            col.AddChild(Wrapped(text, 15, UiTheme.Text, width));
            card.AddChild(col);
            row.AddChild(card);
        }
        return row;
    }

    /// <summary>Four tiles to a row: a picture (or a flow diagram), the word, one sentence.</summary>
    public static Control Lexicon(GuideArt art, IReadOnlyList<LexiconEntry> entries, GameContent content)
    {
        var grid = new GridContainer { Columns = 4, CustomMinimumSize = Size };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);
        float width = (Size.X - 12 * 3) / 4 - 20;
        foreach (var e in entries)
        {
            var card = Card(width + 20);
            card.SizeFlagsVertical = Control.SizeFlags.Fill;
            var col = new VBoxContainer();
            col.AddThemeConstantOverride("separation", 5);
            var visual = new Vector2(width, 112);
            col.AddChild(e.Diagram?.Invoke(visual) ?? (e.FlowBuilding != null ? FlowTile(content.Buildings[e.FlowBuilding], visual) : Picture(art, e.Image!, visual)));
            col.AddChild(Wrapped(e.Term, 17, UiTheme.Accent, width, true));
            col.AddChild(Wrapped(e.Sentence, 14, UiTheme.Text, width));
            card.AddChild(col);
            grid.AddChild(card);
        }
        return grid;
    }

    // Flows ----------------------------------------------------------------------------------------------------

    /// <summary>A stock as a coloured chip: "● 120 Mat. avancés".</summary>
    private static Control Chip(string text, Color color)
    {
        var chip = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        var st = UiTheme.ButtonBox(new Color(color, 0.16f), new Color(color, 0.8f));
        st.SetCornerRadiusAll(12);
        st.ContentMarginLeft = st.ContentMarginRight = 10;
        chip.AddThemeStyleboxOverride("panel", st);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        var dot = new Panel { CustomMinimumSize = new Vector2(10, 10), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        var ds = new StyleBoxFlat { BgColor = color };
        ds.SetCornerRadiusAll(5);
        dot.AddThemeStyleboxOverride("panel", ds);
        row.AddChild(dot);
        row.AddChild(UiTheme.Label(text, 14, UiTheme.Text, true));
        chip.AddChild(row);
        return chip;
    }

    private static IEnumerable<Control> Chips(Cost flow) =>
        Cost.Kinds.Where(k => flow[k] > 0).Select(k => Chip($"{Texts.Count(flow[k])} {StockStyle.Title(k)}", StockStyle.Color(k)));

    /// <summary>What a building takes, per minute at full power (energy included), and what it gives.</summary>
    private static (List<Control> In, List<Control> Out) Flow(BuildingDef b)
    {
        var inputs = Chips(b.ConsumesPerMinute).ToList();
        if (b.DrawsLargestStock && inputs.Count > 1) inputs.Insert(1, UiTheme.Label("ou", 13, UiTheme.TextDim));
        var outputs = Chips(b.ProducesPerMinute).ToList();
        if (b.FluxPerMinute > 0) outputs.Insert(0, Chip($"{b.FluxPerMinute} {StockStyle.Title(ResourceKind.Flux)}", StockStyle.Color(ResourceKind.Flux)));
        if (b.EnergyDelta < 0) inputs.Add(Chip($"{-b.EnergyDelta} MW", UiTheme.Energy));
        if (b.EnergyDelta > 0) outputs.Add(Chip($"{b.EnergyDelta} MW", UiTheme.Energy));
        return (inputs, outputs);
    }

    private static Control Arrow() => UiTheme.Label("→", 22, UiTheme.Accent, true);

    private static Control Station(string name, float width)
    {
        var box = Card(width);
        var l = UiTheme.Label(name, 15, UiTheme.Text, true);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(l);
        return box;
    }

    /// <summary>The flow of one building, stacked to fit a lexicon tile: inputs, the building, outputs.</summary>
    private static Control FlowTile(BuildingDef b, Vector2 size)
    {
        var (inputs, outputs) = Flow(b);
        var col = new VBoxContainer { CustomMinimumSize = size, Alignment = BoxContainer.AlignmentMode.Center };
        col.AddThemeConstantOverride("separation", 4);
        col.AddChild(Line(inputs));
        var mid = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        mid.AddChild(UiTheme.Label("↓", 17, UiTheme.Accent, true));
        mid.AddChild(Station(b.Name, 0));
        col.AddChild(mid);
        col.AddChild(Line(outputs));
        return col;
    }

    /// <summary>The Light curtain in two chips: the Flux it gives its owner, the shade it casts on every other player.</summary>
    public static Control ShadeTile(GameContent content, Vector2 size)
    {
        var mods = content.Techs[GameContent.LightCurtainKey].Modifiers;
        int own = mods.Where(m => m.Stat == Stat.FluxYield).Sum(m => m.Value), others = mods.Where(m => m.Stat == Stat.OthersFluxYield).Sum(m => m.Value);
        var col = new VBoxContainer { CustomMinimumSize = size, Alignment = BoxContainer.AlignmentMode.Center };
        col.AddThemeConstantOverride("separation", 8);
        col.AddChild(Line([UiTheme.Label("Vous", 14, UiTheme.TextDim, true), Chip($"Flux {own:+0;-0} %", UiTheme.Good)]));
        col.AddChild(Line([UiTheme.Label("Tous les autres", 14, UiTheme.TextDim, true), Chip($"Flux {others:+0;-0} %", UiTheme.Warning)]));
        return col;
    }

    private static HBoxContainer Line(IEnumerable<Control> items)
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 6);
        foreach (var c in items) row.AddChild(c);
        return row;
    }

    /// <summary>The age 2 economy: the Earth buildings that turn one stock into another, and what the Cargos gather.</summary>
    public static Control Flows(GuideArt art, GameContent content)
    {
        var columns = new HBoxContainer { CustomMinimumSize = Size, Alignment = BoxContainer.AlignmentMode.Center };
        columns.AddThemeConstantOverride("separation", 40);

        var earth = Column("Sur Terre, par minute à plein régime");
        foreach (var key in new[] { GameContent.NanofactoryKey, GameContent.LaunchPadKey, GameContent.DataCenterKey, GameContent.CaptiveStarKey })
            earth.AddChild(FlowRow(content.Buildings[key], 220));
        columns.AddChild(earth);

        var orbit = Column("En orbite, les Cargos récoltent");
        foreach (var (image, node, kind) in new[] { ("lex-materiaux-avances", "Astéroïde", ResourceKind.OrbitalMass), ("lex-helium3", "Régolithe lunaire", ResourceKind.Helium3) })
        {
            var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Begin };
            row.AddThemeConstantOverride("separation", 10);
            row.AddChild(Picture(art, image, new Vector2(150, 112)));
            var text = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            text.AddChild(UiTheme.Label(node, 16, UiTheme.Text, true));
            text.AddChild(Line([Arrow(), Chip(StockStyle.Title(kind), StockStyle.Color(kind))]));
            row.AddChild(text);
            orbit.AddChild(row);
        }
        columns.AddChild(orbit);
        return columns;
    }

    /// <summary>One building's flow on a line: what it takes, the building, what it gives (per minute at full power).</summary>
    private static Control FlowRow(BuildingDef b, float inputsWidth)
    {
        var (inputs, outputs) = Flow(b);
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 62) };
        row.AddThemeConstantOverride("separation", 10);
        var left = Line(inputs);
        left.CustomMinimumSize = new Vector2(inputsWidth, 0);
        left.Alignment = BoxContainer.AlignmentMode.End;
        row.AddChild(left);
        var arrowIn = Arrow();
        if (inputs.Count == 0) arrowIn.Modulate = Colors.Transparent;
        row.AddChild(arrowIn);
        var station = Station(b.Name, 170);
        station.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(station);
        row.AddChild(Arrow());
        var right = Line(outputs);
        right.Alignment = BoxContainer.AlignmentMode.Begin;
        row.AddChild(right);
        return row;
    }

    /// <summary>
    /// The solar system's economy: what makes Flux and what turns it into Compute (per minute, read from the content),
    /// then what the Construction swarms gather, where, and where they bring it.
    /// </summary>
    public static Control SystemFlows(GameContent content)
    {
        var columns = new HBoxContainer { CustomMinimumSize = Size, Alignment = BoxContainer.AlignmentMode.Center };
        columns.AddThemeConstantOverride("separation", 40);
        var made = Column("Dans le système, par minute");
        foreach (var key in new[] { GameContent.SwarmSegmentKey, GameContent.StellarForgeKey, GameContent.ComputeSubstrateKey })
            if (content.Buildings.Contains(key)) made.AddChild(FlowRow(content.Buildings[key], 120));
        columns.AddChild(made);

        var gathered = Column("Les Essaims de construction récoltent");
        foreach (var node in new[] { SolarMapGenerator.BeltNode, SolarMapGenerator.PlanetNode, SolarMapGenerator.HeliumNode }.Where(content.Nodes.Contains).Select(k => content.Nodes[k]))
        {
            var depots = content.Buildings.All.Where(b => b.Theatre == GameContent.SolarTheatre && b.DropOff.Contains(node.Gives)).Select(b => b.Name).ToList();
            var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 62) };
            row.AddThemeConstantOverride("separation", 10);
            var name = Station(node.Name, 200);
            name.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            row.AddChild(name);
            row.AddChild(Arrow());
            row.AddChild(Chip(StockStyle.Title(node.Gives), StockStyle.Color(node.Gives)));
            row.AddChild(Wrapped("livré à : " + string.Join(", ", depots), 14, UiTheme.TextDim, 170));
            gathered.AddChild(row);
        }
        columns.AddChild(gathered);
        return columns;
    }

    /// <summary>The upgrades of one building, a card each: name, path (neutral, virtuous, predatory) and effect, from the content.</summary>
    public static Control Upgrades(GameContent content, string building)
    {
        var techs = content.Techs.All.Where(t => t.IsUpgrade && t.Building == building).ToList();
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, CustomMinimumSize = Size };
        row.AddThemeConstantOverride("separation", 14);
        float width = (Size.X - 14 * (techs.Count - 1)) / techs.Count - 20;
        foreach (var t in techs)
        {
            var card = Card(width + 20);
            var col = new VBoxContainer();
            col.AddThemeConstantOverride("separation", 8);
            string path = t.Tag switch { EthicsTag.Virtuous => "Voie vertueuse", EthicsTag.Predatory => "Voie prédatrice", _ => "Neutre" };
            col.AddChild(Wrapped(path, 15, t.Tag == EthicsTag.Neutral ? UiTheme.Accent : SystemsInfo.TagColor(t.Tag), width, true));
            col.AddChild(Wrapped(t.Name, 20, UiTheme.Text, width, true));
            col.AddChild(Wrapped(t.Description, 15, UiTheme.Text, width));
            col.AddChild(Wrapped("Coût : " + Texts.CostText(t.Cost), 14, UiTheme.TextDim, width));
            card.AddChild(col);
            row.AddChild(card);
        }
        return row;
    }

    private static VBoxContainer Column(string title)
    {
        var col = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        col.AddThemeConstantOverride("separation", 10);
        col.AddChild(UiTheme.Label(title, 16, UiTheme.TextDim, true));
        return col;
    }

    // Climate and cohesion -----------------------------------------------------------------------------------

    /// <summary>The two gauges as scales cut into zones, with the thresholds and effects of the content.</summary>
    public static Control Scales(GameContent content)
    {
        var col = new VBoxContainer { CustomMinimumSize = Size, Alignment = BoxContainer.AlignmentMode.Center };
        col.AddThemeConstantOverride("separation", 34);
        var tiers = content.ClimateTiers;
        var climate = new List<(float From, float To, string Name, string Text, Color Color)>
        {
            (Simulation.StartClimateNanoDeg / 1e9f, tiers[0].ThresholdNanoDeg / 1e9f, "Départ", "La partie commence ici, tout près du premier palier.", new Color(0.3f, 0.6f, 0.45f)),
        };
        var heat = new[] { new Color(0.85f, 0.75f, 0.3f), new Color(0.9f, 0.5f, 0.2f), new Color(0.85f, 0.25f, 0.2f) };
        for (int i = 0; i < tiers.Count; i++)
        {
            float from = tiers[i].ThresholdNanoDeg / 1e9f, to = i + 1 < tiers.Count ? tiers[i + 1].ThresholdNanoDeg / 1e9f : from + 0.5f;
            string text = tiers[i].Description.Contains(':') ? tiers[i].Description[(tiers[i].Description.IndexOf(':') + 1)..].Trim() : tiers[i].Description;
            climate.Add((from, to, tiers[i].Name, char.ToUpper(text[0]) + text[1..], heat[Math.Min(i, heat.Length - 1)]));
        }
        col.AddChild(Scale("Climat, partagé par tous les pays", climate, v => $"+{v:0.0} °C".Replace('.', ',')));

        var r = content.Rules;
        var cohesion = new List<(float, float, string, string, Color)>
        {
            (0, r.RiotsBelow, "Émeutes", "Plus aucune unité formée.", new Color(0.85f, 0.25f, 0.2f)),
            (r.RiotsBelow, r.StrikesBelow, "Grèves", "Des bâtiments s'arrêtent au hasard.", new Color(0.9f, 0.5f, 0.2f)),
            (r.StrikesBelow, r.CohesionMalusBelow, "Ralenti", $"Production et collecte -{r.CohesionMalusPercent} %.", new Color(0.85f, 0.75f, 0.3f)),
            (r.CohesionMalusBelow, r.CohesionBonusAbove, "Normal", $"Départ à {r.CohesionBase}.", new Color(0.35f, 0.5f, 0.6f)),
            (r.CohesionBonusAbove, 100, "Bonus", $"+{r.CohesionBonusPercent} % et défense +{r.CohesionDefensePercent} % chez vous.", new Color(0.3f, 0.6f, 0.45f)),
        };
        col.AddChild(Scale("Cohésion, propre à votre pays", cohesion, v => $"{v:0}"));
        return col;
    }

    private static Control Scale(string title, IReadOnlyList<(float From, float To, string Name, string Text, Color Color)> zones, Func<float, string> mark)
    {
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);
        col.AddChild(UiTheme.Label(title, 18, UiTheme.Accent, true));
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(Size.X - 40, 0) };
        row.AddThemeConstantOverride("separation", 3);
        float total = zones[^1].To - zones[0].From;
        foreach (var (from, to, name, text, color) in zones)
        {
            var zone = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = (to - from) / total };
            zone.AddThemeConstantOverride("separation", 4);
            var bar = new ColorRect { Color = color, CustomMinimumSize = new Vector2(0, 22) };
            var at = UiTheme.Label(mark(from), 13, Colors.Black, true);
            at.Position = new Vector2(6, 2);
            bar.AddChild(at);
            zone.AddChild(bar);
            zone.AddChild(UiTheme.Label(name, 16, UiTheme.Text, true));
            var l = UiTheme.Label(text, 14, UiTheme.TextDim);
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            l.CustomMinimumSize = new Vector2(60, 0);
            zone.AddChild(l);
            row.AddChild(zone);
        }
        col.AddChild(row);
        return col;
    }

    // The Kardashev ladder ---------------------------------------------------------------------------------------

    public static Control Ladder(GuideArt art)
    {
        var row = new HBoxContainer { CustomMinimumSize = Size, Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 8);
        var steps = new (string? Image, string Age, string Index, string Map)[]
        {
            ("but-terre", "Âge 1 - Contemporain", "Kardashev 0,7 à 0,8", "La Terre"),
            ("but-orbite", "Âge 2 - Planétaire", "Type I", "L'orbite terrestre"),
            ("but-systeme", "Âge 3 - Stellaire", "Type II", "Le système solaire"),
            (null, "Âge 4 - Galactique", "Type III", "La galaxie (bientôt)"),
        };
        float width = 250;
        for (int i = 0; i < steps.Length; i++)
        {
            var (image, age, index, map) = steps[i];
            var card = Card(width + 20);
            if (image == null) card.Modulate = new Color(1, 1, 1, 0.55f);
            var col = new VBoxContainer();
            col.AddThemeConstantOverride("separation", 6);
            var visual = new Vector2(width, 170);
            if (image != null) col.AddChild(Picture(art, image, visual));
            else
            {
                var blank = new ColorRect { Color = new Color(0.04f, 0.06f, 0.09f), CustomMinimumSize = visual };
                var soon = UiTheme.Label("?", 48, UiTheme.TextDim, true);
                soon.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                soon.HorizontalAlignment = HorizontalAlignment.Center;
                soon.VerticalAlignment = VerticalAlignment.Center;
                blank.AddChild(soon);
                col.AddChild(blank);
            }
            col.AddChild(Wrapped(age, 18, UiTheme.Accent, width, true));
            col.AddChild(Wrapped(index, 15, UiTheme.Text, width));
            col.AddChild(Wrapped(map, 15, UiTheme.TextDim, width));
            card.AddChild(col);
            row.AddChild(card);
            if (i < steps.Length - 1) row.AddChild(Arrow());
        }
        return row;
    }

    // Who beats whom -------------------------------------------------------------------------------------------

    /// <summary>The Earth units over the whole page: seven units, so a legend in two columns under them.</summary>
    public static Control GroundMatchups(GuideArt art, GameContent content) =>
        new MatchupGraph(art, content, GameContent.GroundTheatre, "Sur Terre",
            [("infantry", 0.3f, 0.1f), ("sniper", 0.7f, 0.1f), ("antiair", 0.1f, 0.37f), ("drone", 0.45f, 0.37f),
             ("tank", 0.85f, 0.37f), ("recon", 0.3f, 0.64f), ("artillery", 0.65f, 0.64f)], null,
            new Vector2(Size.X, Size.Y), 372, 2);

    /// <summary>Each nation and its own units: where they train, what they replace, and who beats them, from the content.</summary>
    public static Control NationUnits(GameContent content)
    {
        var col = new VBoxContainer { CustomMinimumSize = Size };
        col.AddThemeConstantOverride("separation", 4);
        // Ten nations no longer fit with descriptions: one line each, the details are on the nation sheets of the menu.
        foreach (var nation in content.Nations.All)
        {
            var units = nation.UniqueUnits.Select(nu => content.Units[nu.Unit].Name);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            row.AddChild(Wrapped(nation.Name, 17, UiTheme.Accent, 170, true));
            row.AddChild(Wrapped(string.Join("  ·  ", units), 16, UiTheme.Text, Size.X - 182));
            col.AddChild(row);
        }
        return col;
    }

    /// <summary>The system's triangle (Corvette, Nuée, Frégate), the raider and the siege ship beside it, the Lance-faisceau below.</summary>
    public static Control SystemMatchups(GuideArt art, GameContent content) =>
        new MatchupGraph(art, content, GameContent.SolarTheatre, "Dans le système",
            [(GameContent.CorvetteKey, 0.5f, 0.1f), (GameContent.DroneSwarmKey, 0.3f, 0.52f), (GameContent.StellarFrigateKey, 0.7f, 0.52f),
             (GameContent.TugKey, 0.16f, 0.1f), (GameContent.SolarSailKey, 0.92f, 0.3f)], (GameContent.BeamLanceKey, 0.84f, 0.1f),
            new Vector2(Size.X, Size.Y), 372, 2);

    public static Control OrbitMatchups(GuideArt art, GameContent content)
    {
        var row = new CenterContainer { CustomMinimumSize = Size };
        row.AddChild(new MatchupGraph(art, content, GameContent.OrbitTheatre, "En orbite",
            [("fighter", 0.5f, 0.15f), ("torpedo", 0.14f, 0.47f), ("frigate", 0.86f, 0.47f)], (GameContent.DefensePlatformKey, 0.5f, 0.69f)));
        return row;
    }
}

/// <summary>
/// One triangle of "Qui bat qui": the units of a map at fixed places, an arrow for each damage bonus between two of
/// them (read from <see cref="UnitDef.Bonuses"/>), and below the triangle what else each unit is good or bad against.
/// </summary>
public sealed partial class MatchupGraph : Control
{
    private static readonly Vector2 NodeSize = new(116, 72);
    private readonly Dictionary<string, Control> _nodes = new();
    private readonly List<(string From, string To, Control Tag)> _edges = new();
    private readonly List<(Vector2 From, Vector2 To)> _arrows = new();

    public MatchupGraph(GuideArt art, GameContent content, string theatre, string title,
        IReadOnlyList<(string Key, float X, float Y)> places, (string Key, float X, float Y)? building,
        Vector2? size = null, float legendTop = 396, int legendColumns = 1)
    {
        var graphSize = size ?? new Vector2(570, 480);
        CustomMinimumSize = graphSize;
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(UiTheme.Label(title, 18, UiTheme.TextDim, true));

        var legend = new GridContainer { Columns = legendColumns, Position = new Vector2(0, legendTop), CustomMinimumSize = new Vector2(graphSize.X, 0) };
        legend.AddThemeConstantOverride("v_separation", 1);
        var units = places.Where(p => content.Units.Contains(p.Key)).Select(p => content.Units[p.Key]).ToList();
        foreach (var (key, x, y) in places.Where(p => content.Units.Contains(p.Key)))
        {
            var def = content.Units[key];
            AddNode(art, def.Key, $"unit-{def.Key}", def.Name, new Vector2(x, y) * graphSize);
            var notes = def.Bonuses.Where(b => !units.Any(u => u.Armor == b.Against))
                .Select(b => $"{(b.Percent > 0 ? "+" : "")}{b.Percent} % contre {Matchups.Targets(content, b.Against, theatre)}").ToList();
            if (notes.Count > 0) legend.AddChild(Note(def.Name, string.Join(", ", notes), graphSize.X / legendColumns));
        }
        if (building is { } bk && content.Buildings.Contains(bk.Key))
        {
            var b = content.Buildings[bk.Key];
            AddNode(art, b.Key, $"unit-{b.Key}", b.Name, new Vector2(bk.X, bk.Y) * graphSize);
            legend.AddChild(Note(b.Name, TurretNote(content, b, theatre), graphSize.X / legendColumns));
        }
        AddChild(legend);
        foreach (var def in units)
            foreach (var b in def.Bonuses.Where(b => b.Percent > 0))
                foreach (var target in units.Where(u => u.Armor == b.Against && u != def))
                    AddTag(def.Key, target.Key, $"+{b.Percent} %");
    }

    /// <summary>"tire à 14 cases, plus loin que tout vaisseau, 1 Flux par tir": the range compared with the map's ships.</summary>
    private static string TurretNote(GameContent content, BuildingDef b, string theatre)
    {
        float range = SimBridge.ToFloat(b.Range);
        float longest = Matchups.CombatUnits(content, theatre).Select(u => SimBridge.ToFloat(u.Range)).DefaultIfEmpty(0).Max();
        return $"tire à {range:0} cases" + (range > longest ? ", plus loin que tout vaisseau" : "") + (b.FluxPerShot > 0 ? $", {b.FluxPerShot} Flux par tir" : "");
    }

    /// <summary>A unit: its picture centred on <paramref name="at"/>, its name below.</summary>
    private void AddNode(GuideArt art, string key, string image, string name, Vector2 at)
    {
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 2);
        var picture = new CenterContainer();
        picture.AddChild(GuideVisuals.Picture(art, image, NodeSize));
        col.AddChild(picture);
        var label = UiTheme.Label(name, 15, UiTheme.Text, true);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(label);
        col.CustomMinimumSize = new Vector2(NodeSize.X + 34, 0);
        col.Position = at - new Vector2(NodeSize.X / 2 + 17, NodeSize.Y / 2);
        _nodes[key] = col;
        AddChild(col);
    }

    private static Control Note(string name, string text, float width)
    {
        var l = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.Off, MouseFilter = MouseFilterEnum.Ignore };
        l.AddThemeFontSizeOverride("normal_font_size", 14);
        l.AddThemeFontSizeOverride("bold_font_size", 14);
        l.AddThemeFontOverride("bold_font", UiTheme.Bold);
        l.AddThemeColorOverride("default_color", UiTheme.TextDim);
        l.Text = $"[b][color=#{UiTheme.Text.ToHtml(false)}]{name}[/color][/b] : {text}";
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    private void AddTag(string from, string to, string text)
    {
        var box = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        var st = UiTheme.ButtonBox(new Color(0.04f, 0.07f, 0.1f, 0.95f), new Color(UiTheme.Good, 0.7f));
        st.SetCornerRadiusAll(10);
        box.AddThemeStyleboxOverride("panel", st);
        box.AddChild(UiTheme.Label(text, 17, UiTheme.Good, true));
        _edges.Add((from, to, box));
        AddChild(box);
    }

    /// <summary>Once the nodes have their size: each arrow runs from the box of one node to the box of the other.</summary>
    public override void _Process(double delta)
    {
        if (_nodes.Values.Any(n => n.Size.Y < NodeSize.Y)) return;
        SetProcess(false);
        var centre = _nodes.Values.Aggregate(Vector2.Zero, (sum, n) => sum + Hub(n)) / _nodes.Count;
        foreach (var (from, to, tag) in _edges)
        {
            var ra = _nodes[from].GetRect().Grow(6);
            var rb = _nodes[to].GetRect().Grow(6);
            var a = Hub(_nodes[from]);
            var d = Hub(_nodes[to]) - a;
            var start = a + d * Exit(ra, a, d);
            var end = a + d * (1 - Exit(rb, a + d, -d));
            var normal = new Vector2(-d.Y, d.X).Normalized();
            // Two units that beat each other (drone and anti-air battery): two parallel arrows, each label on its own side.
            bool twin = _edges.Any(e => e.From == to && e.To == from);
            if (twin) { start += normal * 9; end += normal * 9; }
            _arrows.Add((start, end));
            // Otherwise the label sits beside its arrow, on the outer side of the graph, so that the arrow stays visible.
            var mid = (start + end) / 2;
            if (!twin && normal.Dot(mid - centre) < 0) normal = -normal;
            tag.Position = mid + normal * 26 - tag.GetCombinedMinimumSize() / 2;
            tag.Visible = true;
        }
        QueueRedraw();
    }

    private static Vector2 Hub(Control node) => node.Position + new Vector2(node.Size.X / 2, NodeSize.Y / 2);

    /// <summary>The fraction of <paramref name="d"/> after which a ray from <paramref name="p"/> leaves the rectangle.</summary>
    private static float Exit(Rect2 r, Vector2 p, Vector2 d)
    {
        float tx = d.X > 0 ? (r.End.X - p.X) / d.X : d.X < 0 ? (r.Position.X - p.X) / d.X : float.MaxValue;
        float ty = d.Y > 0 ? (r.End.Y - p.Y) / d.Y : d.Y < 0 ? (r.Position.Y - p.Y) / d.Y : float.MaxValue;
        return Mathf.Clamp(Mathf.Min(tx, ty), 0, 0.45f);
    }

    public override void _Draw()
    {
        foreach (var (a, b) in _arrows)
        {
            DrawLine(a, b, new Color(UiTheme.Good, 0.85f), 4, true);
            var dir = (b - a).Normalized();
            var side = new Vector2(-dir.Y, dir.X);
            DrawColoredPolygon([b, b - dir * 18 + side * 10, b - dir * 18 - side * 10], UiTheme.Good);
        }
    }
}
