using System.Collections.Generic;
using Kardashev.Client.Ui;

namespace Kardashev.Client;

/// <summary>Captures of the map type picker: --menu setup|heberger --map TYPE|random shows that choice, --menu cartes opens the grid.</summary>
public sealed partial class Main
{
    private void ShowMapPickerArgs(MainMenu menu)
    {
        string page = _args.GetValueOrDefault("menu", "");
        if (_args.TryGetValue("map", out var map) && page is "setup" or "cartes" or "heberger")
        {
            Sim.MapType? choice = map == "random" ? null
                : System.Enum.TryParse<Sim.MapType>(map, true, out var t) ? t : Sim.MapType.Continent;
            (page == "heberger" ? menu.MultiplayerPage.Map : menu.Setup.Map).Select(choice);
        }
        if (page == "cartes") menu.Setup.Map.Open();
    }
}
