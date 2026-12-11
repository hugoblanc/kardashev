using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using FileAccess = Godot.FileAccess;
using Kardashev.Net.Update;

namespace Kardashev.Client.Update;

/// <summary>
/// The game keeps itself up to date (docs/distribution.md). At launch it hands over to a newer version already
/// installed (<see cref="HandOver"/>), then reads the signed manifest of the newest release; when it is newer, the menu
/// and the Multijoueur page offer it (<see cref="UpdateBanner"/>). « Mettre à jour » downloads the whole game for this
/// platform, checks it against the manifest, unpacks it beside the others and restarts on it. The application the
/// player downloaded is never modified.
/// </summary>
public sealed partial class UpdateService : Node
{
    public enum Phase { Off, Checking, UpToDate, Available, PageOnly, Downloading, Installing, Restarting, Failed }

    public const string PublicKeyPath = "res://update-public-key.pem";

    public static UpdateService? Instance { get; private set; }

    /// <summary>This game's build (src/Sim/Version.props): a release in the exports of the release workflow, a development build elsewhere.</summary>
    public static BuildInfo Current => BuildInfo.Current;

    public static UpdatePlatform? Platform => UpdatePlatform.For(OS.GetName(), Engine.GetArchitectureName());

    /// <summary>The versions installed by the updater, out of the downloaded application.</summary>
    public static string DefaultStoreRoot
    {
        get
        {
            string local = System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData);
            return local.Length > 0 ? Path.Combine(local, "Kardashev", "versions") : Path.Combine(OS.GetUserDataDir(), "versions");
        }
    }

    /// <summary>Null: this run never updates (development build, automated run, no release key in the game).</summary>
    private readonly UpdateClient? _client;
    private readonly UpdateStore _store;
    private readonly long _build;
    private readonly UpdatePlatform? _platform;

    public Phase State { get; private set; } = Phase.Off;
    public UpdateOffer? Offer { get; private set; }
    public string? Error { get; private set; }
    /// <summary>« Plus tard »: the menu stops showing the offer for this run (the Multijoueur page still does).</summary>
    public bool Dismissed { get; private set; }
    /// <summary>Share of the archive downloaded, 0 to 1.</summary>
    public double Progress => Volatile.Read(ref _progress);
    /// <summary>--updatecheck: the restart is only written here, nothing is launched.</summary>
    public bool DryRun { get; init; }
    public (string Program, string[] Args)? Launched { get; private set; }
    public string? InstalledDir { get; private set; }

    public event Action? Changed;

    private double _progress;
    private Task<UpdateOffer>? _checking;
    private Task<string>? _installing;
    private CancellationTokenSource? _cancel;

    public UpdateService(UpdateClient? client, UpdateStore store, long build, UpdatePlatform? platform)
    {
        _client = platform != null ? client : null;
        _store = store;
        _build = build;
        _platform = platform;
        Name = "Updates";
    }

    /// <summary>The service of a player's launch: off for development builds, automated runs and a game without release key.</summary>
    public static UpdateService ForPlayer(bool enabled)
    {
        var store = new UpdateStore(DefaultStoreRoot);
        UpdateClient? client = null;
        if (enabled && Current.IsRelease)
        {
            if (FileAccess.FileExists(PublicKeyPath) && UpdateTrust.FromPublicKeyPem(FileAccess.GetFileAsString(PublicKeyPath)) is { } trust) client = new UpdateClient(trust);
            else GD.PushWarning("mise à jour automatique coupée : pas de clé publique des versions (update-public-key.pem) dans le jeu");
        }
        return new UpdateService(client, store, Current.Build, Platform);
    }

    /// <summary>
    /// At launch: when a newer version is installed, starts it with this launch's arguments and returns true (the caller
    /// quits). Otherwise removes the versions older than this one.
    /// </summary>
    public static bool HandOver(bool enabled)
    {
        if (!enabled || !Current.IsRelease || Platform is not { } platform) return false;
        var store = new UpdateStore(DefaultStoreRoot);
        try
        {
            string? mine = store.DirOf(OS.GetExecutablePath());
            if (store.FindNewer(Current.Build, platform) is { } newer && newer.Dir != mine)
            {
                UpdateStore.CountStart(newer.Dir);
                var (program, args) = platform.Launch(newer.Dir, UpdatePlatform.PassedOn(OS.GetCmdlineArgs()));
                if (OS.CreateProcess(program, args) > 0)
                {
                    GD.Print($"mise à jour : version {newer.Version.Version} déjà installée, lancée à la place de la version {Current.Version}");
                    return true;
                }
                GD.PushWarning($"mise à jour : impossible de lancer la version {newer.Version.Version} ({program})");
            }
            store.RemoveOlderThan(Current.Build);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning("mise à jour : " + e.Message); }
        return false;
    }

    public override void _EnterTree() => Instance ??= this;

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        _cancel?.Cancel();
    }

    public override void _Ready() => Check();

    /// <summary>Reads the manifest of the newest release, in the background.</summary>
    public void Check()
    {
        if (_client == null || _platform == null || _checking != null || _installing != null) return;
        Error = null;
        SetState(Phase.Checking);
        _checking = Task.Run(() => _client.CheckAsync(_build, _platform));
    }

    /// <summary>« Mettre à jour »: download, check, unpack, restart.</summary>
    public void Install()
    {
        if (_client == null || _platform == null || Offer is not { Verdict: UpdateVerdict.Available, Download: { } download } offer || _installing != null) return;
        Error = null;
        Volatile.Write(ref _progress, 0);
        _cancel = new CancellationTokenSource();
        var cancel = _cancel.Token;
        var progress = new ProgressReport(this);
        var platform = _platform;
        SetState(Phase.Downloading);
        _installing = Task.Run(async () =>
        {
            Directory.CreateDirectory(_store.Root);
            string archive = Path.Combine(_store.Root, $".download-{offer.Manifest.Build}-{download.Name}");
            try
            {
                await _client.DownloadAsync(download, archive, progress, cancel).ConfigureAwait(false);
                _installStep = true;
                return _store.Install(archive, offer.Manifest, download, platform);
            }
            finally
            {
                if (File.Exists(archive)) File.Delete(archive);
            }
        }, cancel);
    }

    private volatile bool _installStep;

    /// <summary>Stops a download under way (« Annuler »): the offer stays.</summary>
    public void Cancel() => _cancel?.Cancel();

    public void Later()
    {
        Dismissed = true;
        Changed?.Invoke();
    }

    /// <summary>The page where the game is downloaded by hand.</summary>
    public static void OpenDownloadPage() => OS.ShellOpen(UpdateTrust.DownloadPage);

    /// <summary>The main menu is on screen: the only moment the game may quit to restart on a new version.</summary>
    private bool AtMenu => GetParent() is not Main main || main.Menu != null;

    private double _menuSeconds;
    private string? _restartPending;

    /// <summary>A version installed by the updater that shows its menu for a few seconds starts fine: clears its failed starts.</summary>
    private void NoteHealthy(double delta)
    {
        if (_menuSeconds < 0 || !AtMenu) return;
        if ((_menuSeconds += delta) < 5) return;
        _menuSeconds = -1;
        if (!Current.IsRelease) return;
        try { if (new UpdateStore(DefaultStoreRoot).DirOf(OS.GetExecutablePath()) is { } mine) UpdateStore.MarkHealthy(mine); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning("mise à jour : " + e.Message); }
    }

    public override void _Process(double delta)
    {
        if (!DryRun) NoteHealthy(delta);
        if (_restartPending is { } pending && AtMenu)
        {
            _restartPending = null;
            Relaunch(pending);
        }
        if (_checking is { IsCompleted: true } check)
        {
            _checking = null;
            if (check.IsCompletedSuccessfully)
            {
                Offer = check.Result;
                SetState(Offer.Verdict switch { UpdateVerdict.Available => Phase.Available, UpdateVerdict.PageOnly => Phase.PageOnly, _ => Phase.UpToDate });
                if (State != Phase.UpToDate) GD.Print($"mise à jour : version {Offer.Manifest.Version} disponible (celle-ci : {Current.Version})");
            }
            else Fail(check.Exception?.InnerException, Phase.UpToDate);
        }
        if (_installing == null) return;
        if (_installing.IsCompleted)
        {
            var done = _installing;
            _installing = null;
            _installStep = false;
            if (done.IsCompletedSuccessfully) Restart(done.Result);
            else if (done.IsCanceled || done.Exception?.InnerException is OperationCanceledException) SetState(Phase.Available);
            else Fail(done.Exception?.InnerException, Phase.Failed);
            return;
        }
        if (_installStep && State != Phase.Installing) SetState(Phase.Installing);
        else Changed?.Invoke();
    }

    /// <summary>A failed check stays silent (no connection is not a problem); a failed update says why.</summary>
    private void Fail(Exception? e, Phase phase)
    {
        Error = e is UpdateException ? e.Message : e?.Message ?? "erreur inconnue";
        GD.PushWarning("mise à jour : " + Error);
        SetState(phase);
    }

    private void Restart(string dir)
    {
        InstalledDir = dir;
        SetState(Phase.Restarting);
        var launch = _platform!.Launch(dir, UpdatePlatform.PassedOn(OS.GetCmdlineArgs()));
        Launched = launch;
        GD.Print($"mise à jour : version {Offer?.Manifest.Version} installée dans {dir}");
        if (DryRun) return;
        // Never in the middle of a match or a lobby: the restart waits for the menu (or the next launch hands over).
        if (AtMenu) Relaunch(dir);
        else _restartPending = dir;
    }

    private void Relaunch(string dir)
    {
        var launch = _platform!.Launch(dir, UpdatePlatform.PassedOn(OS.GetCmdlineArgs()));
        UpdateStore.CountStart(dir);
        if (OS.CreateProcess(launch.Program, launch.Args) > 0) GetTree().Quit();
        else
        {
            Error = "la nouvelle version est installée mais ne démarre pas : relancez le jeu";
            SetState(Phase.Failed);
        }
    }

    private void SetState(Phase phase)
    {
        State = phase;
        Changed?.Invoke();
    }

    /// <summary>Progress written from the download's thread, read by the banner each frame.</summary>
    private sealed class ProgressReport(UpdateService owner) : IProgress<double>
    {
        public void Report(double value) => Volatile.Write(ref owner._progress, value);
    }

    /// <summary>"124 Mo".</summary>
    public static string Megabytes(long bytes) => System.Math.Max(1, bytes / 1048576.0).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " Mo";

    /// <summary>"version v2026.12.11-1a3594f".</summary>
    public static string Describe(UpdateManifest m) => $"version {m.Version}";

    /// <summary>" - v2026.12.11-1a3594f" (or "1a3594f-dev") for the menu's footer: who plays which version.</summary>
    public static string FooterVersion => " - " + Current.Version;

    /// <summary>A banner centred at the top of the screen, 900 pixels wide at most.</summary>
    public static Control BannerRow(UpdateBanner banner)
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        row.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        row.OffsetTop = 18;
        banner.CustomMinimumSize = new Vector2(900, 0);
        row.AddChild(banner);
        return row;
    }
}
