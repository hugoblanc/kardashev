using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;

namespace Kardashev.Client.Prototypes.Space;

/// <summary>
/// Entry of the space mock-up (docs/design/rapport-maquette-espace.md): every age is an RTS board played with the
/// game's camera and actions. Rendering and toy rules only, nothing here touches the rules of the game.
/// </summary>
public static class SpaceProto
{
    public const string Usage =
        "--proto space-board      maquette des âges 2 à 4 : chaque âge est un plateau RTS (Terre, orbite, système solaire, bras d'Orion)\n" +
        "--board N                ... ouvre directement la carte N (1 à 4) en jeu libre, sans visite commentée\n" +
        "--screenshot-series DOSSIER  ... joue la visite à pas fixe, enregistre les images clés puis quitte\n" +
        "--proto-minutes M        ... minutes de partie jouées par les IA avant la première image (9 par défaut)\n" +
        "--proto solar-map        maquette du plateau de l'âge 3 seul ; --layout duel, anneau-3, anneau-4 ou combat\n" +
        "                         (capture : --resolution 1600x900 --fixed-fps 60 --frames N --screenshot FICHIER.png)";

    public static Node? Create(string which, IReadOnlyDictionary<string, string> args)
    {
        if (which == "solar-map") return new Boards.SolarMapProto(args.GetValueOrDefault("layout", "duel"), args.ContainsKey("screenshot")) { Name = "SolarMap" };
        if (which != "space-board") return null;
        string? series = args.TryGetValue("screenshot-series", out var dir) && dir != "true" ? dir : null;
        double minutes = args.TryGetValue("proto-minutes", out var m) ? double.Parse(m, CultureInfo.InvariantCulture) : 9;
        ulong seed = args.TryGetValue("seed", out var s) ? ulong.Parse(s, CultureInfo.InvariantCulture) : 3;
        int? start = args.TryGetValue("board", out var b) ? Math.Clamp(int.Parse(b, CultureInfo.InvariantCulture), 1, 4) - 1 : null;
        return new Boards.BoardProto(new ProtoBase(seed, minutes) { Name = "Base" }, series, start) { Name = "BoardProto" };
    }
}
