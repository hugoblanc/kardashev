using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Network;
using Kardashev.Client.Ui;
using Kardashev.Sim;

namespace Kardashev.Client.Game;

public sealed partial class SelfTest
{
    /// <summary>
    /// The map type picker of the menu, shown over the match as the menu would show it: the ten choices with their pictures,
    /// the choice handed to the match (a drawn type for "Aléatoire", the host's draw for the guests), nothing off screen.
    /// </summary>
    private async Task MapPickerChecks()
    {
        // Under the grid's layer (20), like the menu.
        var layer = new CanvasLayer { Layer = 10 };
        var root = new Control { Theme = UiTheme.Theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var panel = new MatchSetupPanel { RememberLast = false };
        center.AddChild(panel);
        root.AddChild(center);
        layer.AddChild(root);
        AddChild(layer);
        await Frames(4);
        var screen = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size);
        // The tallest menu: eight seats.
        var add = Descendants<Button>(panel).First(b => b.Text.StartsWith("+ Ajouter"));
        for (int i = 0; i < MatchSetup.MaxPlayers - 2; i++) add.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(4);
        Check(screen.Encloses(panel.GetGlobalRect()) && screen.Encloses(panel.Map.GetGlobalRect()),
              $"menu, 8 joueurs : le panneau et le choix de carte tiennent dans l'écran ({screen.Size.X:0} x {screen.Size.Y:0}, panneau {panel.GetGlobalRect()})");

        var map = panel.Map;
        map.Open();
        await Frames(4);
        var grid = map.Grid!;
        var names = grid.Tiles.Select(t => string.Join("|", Descendants<Label>(t).Select(l => l.Text))).ToList();
        Check(grid.Tiles.Count == 10 && MapPicker.Choices.Select((c, i) => names[i].Contains(MapPicker.NameOf(c)) && names[i].Contains(MapPicker.LineOf(c))).All(x => x),
              $"choix de carte : dix vignettes, chacune avec son nom et sa ligne ({grid.Tiles.Count})");
        Check(MapPicker.Missing.Count == 0 && Descendants<TextureRect>(grid).Count(r => r.Texture != null) == 9 + 9,
              $"choix de carte : les neuf images sont chargées, et la mosaïque d'« Aléatoire » ({string.Join(", ", MapPicker.Missing)})");
        var outside = grid.Tiles.Prepend(grid.Box).Where(c => !screen.Encloses(c.GetGlobalRect())).Select(c => c.GetGlobalRect().ToString()).ToList();
        Check(outside.Count == 0, $"choix de carte : rien ne sort de l'écran ({string.Join(" ; ", outside)})");
        var small = UiTheme.TextsTooSmall(grid);
        Check(small.Count == 0, $"choix de carte : aucun texte sous {UiTheme.MinTextSize} ({string.Join(", ", small.Take(3))})");

        ClickTile(grid.Tiles[System.Array.IndexOf(MapPicker.Choices, MapType.Desert)]);
        await Frames(2);
        var o = panel.Options;
        Check(map.Grid == null && map.Choice == MapType.Desert && o.MapType == MapType.Desert && !o.MapTypeDrawn && o.ToSetup().MapType == MapType.Desert,
              "choix de carte : un clic sur Désert ferme la grille et la partie se lance sur le désert");

        map.Open();
        await Frames(2);
        ClickTile(map.Grid!.Tiles[^1]);
        await Frames(2);
        o = panel.Options;
        Check(map.Choice == null && o.MapTypeDrawn && o.MapType == MapTypeNames.Draw(o.Seed) && o.ToSetup().MapType == o.MapType,
              $"choix « Aléatoire » : la partie reçoit le type tiré de la graine {o.Seed} ({o.MapType})");
        var drawn = Enumerable.Range(1, 400).Select(s => MapTypeNames.Draw((ulong)s)).ToHashSet();
        Check(drawn.Count == MapTypeNames.All.Length, $"« Aléatoire » : 400 graines tirent les {drawn.Count} types");

        map.Open();
        await Frames(2);
        map.Grid!._Input(new InputEventAction { Action = "ui_cancel", Pressed = true });
        await Frames(2);
        Check(map.Grid == null && map.Choice == null, "choix de carte : « ui_cancel » (Échap) ferme la grille sans changer le choix");

        // The host page, shown without hosting (no port opened): the same picker, in its left column.
        center.RemoveChild(panel);
        panel.QueueFree();
        var multi = new MultiplayerPanel { Remember = false };
        center.AddChild(multi);
        await Frames(2);
        multi.Show(MultiplayerPanel.Page.Host);
        multi.Map.Select(MapType.Highlands);
        await Frames(4);
        var hostRect = multi.GetGlobalRect();
        bool fixedType = multi.Settings is { MapType: MapType.Highlands, RandomMap: false };
        multi.Map.Open();
        await Frames(2);
        bool gridOnHost = multi.Map.Grid is { } g && screen.Encloses(g.Box.GetGlobalRect());
        ClickTile(multi.Map.Grid!.Tiles[^1]);
        await Frames(2);
        Check(screen.Encloses(hostRect) && screen.Encloses(multi.Map.GetGlobalRect()) && fixedType && gridOnHost && multi.Settings.RandomMap,
              $"page Héberger : le choix de carte tient dans l'écran et passe aux réglages de l'hôte (panneau {hostRect})");
        multi.Map.Open();
        await Frames(2);
        multi.Show(MultiplayerPanel.Page.Choice);
        await Frames(2);
        Check(multi.Map.Grid == null, "page Héberger quittée : la grille des cartes se ferme avec elle");

        // A guest chooses its nation on "Rejoindre" (the same choice on "En ligne"); the host's match plays it.
        multi.Show(MultiplayerPanel.Page.Join);
        await Frames(4);
        var nationChoices = Descendants<OptionButton>(multi).Where(o => o.Name == "GuestNation").ToList();
        var onJoin = nationChoices.FirstOrDefault(o => o.IsVisibleInTree());
        int france = NationCatalog.All.ToList().FindIndex(n => n.Key == "france") + 1;
        onJoin?.Select(france);
        onJoin?.EmitSignal(OptionButton.SignalName.ItemSelected, france);
        await Frames(2);
        bool joinFits = onJoin != null && screen.Encloses(multi.GetGlobalRect()) && screen.Encloses(onJoin.GetGlobalRect());
        Check(nationChoices.Count == 2 && joinFits && multi.GuestNation == "france" && nationChoices.All(o => o.Selected == france && o.GetItemText(0) == MultiplayerPanel.HostChooses),
              $"page Rejoindre : l'invité choisit son pays (« {MultiplayerPanel.HostChooses} » par défaut), le même sur la page En ligne ({nationChoices.Count} menus, {multi.GuestNation})");
        var lobby = new NetHostSettings { HostNation = "usa", Bots = 1 };
        var seated = lobby.Build(["france", null]).Match.Setup.Players.Select(p => p.Nation).ToList();
        string lobbyText = lobby.Describe("Hugo", [("Ada", "france"), ("Bob", null)]);
        // Who leaves the choice to the host never gets a nation another guest chose.
        var free = lobby.Build([null, NationCatalog.AtSeat("usa", 1)]).Match.Setup.Players.Select(p => p.Nation).ToList();
        Check(seated.Count == 4 && seated[0] == "usa" && seated[1] == "france" && seated[2] == NationCatalog.AtSeat("usa", 2) && !seated.Take(3).Contains(seated[3])
              && lobbyText.Contains("Hugo (États-Unis)") && lobbyText.Contains("Ada (France)") && free.Distinct().Count() == free.Count,
              $"réseau : chaque invité joue le pays choisi, celui qui n'a pas choisi reçoit le suivant, l'IA un pays libre ({string.Join(", ", seated)})");

        var host = new NetHostSettings { RandomMap = true, Seed = 42 };
        string info = host.Describe("Hôte", [("Ami", null)]);
        var fixedInfo = (host with { RandomMap = false, MapType = MapType.Jungle }).Describe("Hôte", [("Ami", null)]);
        Check(host.Build(1).Match.Setup.MapType == MapTypeNames.Draw(42) && NetHostSettings.SaysDrawn(info) && !NetHostSettings.SaysDrawn(fixedInfo)
              && (host with { RandomMap = false, MapType = MapType.Jungle }).Build(1).Match.Setup.MapType == MapType.Jungle,
              $"réseau, « Aléatoire » : l'hôte tire le type dans la partie qu'il envoie, l'invité lit « {NetHostSettings.DrawnMap} » dans le salon");
        Check(MatchScene.DrawnMapMessage(MapType.Desert).Contains("Désert") && MatchScene.DrawnMapMessage(MapType.Desert).Contains("tempêtes de sable"),
              "début de partie tirée au sort : le message dit le type et ce qui le rend particulier");
        layer.QueueFree();
        await Frames(2);
    }

    private static void ClickTile(Control c) =>
        c.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = c.Size / 2 });

    private static List<T> Descendants<T>(Node root) where T : Node
    {
        var found = new List<T>();
        foreach (var child in root.GetChildren())
        {
            if (child is T t) found.Add(t);
            found.AddRange(Descendants<T>(child));
        }
        return found;
    }
}
