using Godot;
using Kardashev.Client.Update;

namespace Kardashev.Client;

/// <summary>Automatic update (docs/distribution.md): hand over to a newer installed version, then look for a newer release.</summary>
public sealed partial class Main
{
    private const string UpdateUsage =
        "--print-version          écrit « KARDASHEV_VERSION <version> build <n> » et quitte (contrôle des exports)\n" +
        "--no-update              ni mise à jour automatique ni passage à une version plus récente déjà installée\n" +
        "--updatecheck DOSSIER    mise à jour jouée sur un manifeste local signé pour l'occasion : bandeau, téléchargement,\n" +
        "                         vérification, installation dans DOSSIER, redémarrage simulé ; captures du menu et du Multijoueur\n" +
        "  --update-archive F.zip   ... en installant cette archive exportée du jeu au lieu d'une archive d'essai\n";

    /// <summary>"Kardashev - v2026.12.11-1a3594f": who plays which version, even in a screenshot of the window.</summary>
    public static string WindowTitle => $"Kardashev - {UpdateService.Current.Version}";

    /// <summary>
    /// Off for development builds (no res://build.json), automated runs, agents (tools/godot.sh sets KARDASHEV_NO_REPLAY),
    /// KARDASHEV_NO_UPDATE=1 and --no-update.
    /// </summary>
    private bool UpdatesWanted => !IsAutomated && !_args.ContainsKey("no-update") && !_args.ContainsKey("updatecheck")
        && OS.GetEnvironment("KARDASHEV_NO_UPDATE") != "1" && OS.GetEnvironment("KARDASHEV_NO_REPLAY") != "1";

    /// <summary>True when a newer installed version was started instead: this one quits at once.</summary>
    private bool StartUpdates()
    {
        if (_args.ContainsKey("print-version"))
        {
            GD.Print($"KARDASHEV_VERSION {UpdateService.Current.Version} build {UpdateService.Current.Build}");
            GetTree().Quit();
            return true;
        }
        if (UpdateService.HandOver(UpdatesWanted))
        {
            GetTree().Quit();
            return true;
        }
        AddChild(_args.TryGetValue("updatecheck", out var dir) ? UpdateCheck.Service(this, dir == "true" ? "updatecheck" : dir) : UpdateService.ForPlayer(UpdatesWanted));
        return false;
    }
}
