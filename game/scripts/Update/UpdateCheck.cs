using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Godot;
using Kardashev.Net.Update;

namespace Kardashev.Client.Update;

/// <summary>
/// A release made on this machine for a check: a fake archive of the game, a manifest one build newer that points to
/// it, signed with a key made for the occasion, and an updater that trusts that key and local files, installs into the
/// check's folder and never restarts anything. Used by --updatecheck and by the self-test.
/// </summary>
public sealed class UpdateFixture
{
    public required string Dir { get; init; }
    public required UpdateService Service { get; init; }
    public required UpdateStore Store { get; init; }
    public required UpdatePlatform Platform { get; init; }
    public required UpdateTrust Trust { get; init; }
    public required long CurrentBuild { get; init; }
    public required string Version { get; init; }
    public required string Signature { get; init; }
    /// <summary>The manifest with one byte changed after signing: must be refused.</summary>
    public required string Tampered { get; init; }

    /// <param name="realArchive">An exported archive of the game to install instead of the fake one (--update-archive).</param>
    public static UpdateFixture Create(string dir, long currentBuild, string? realArchive = null)
    {
        dir = Path.GetFullPath(dir);
        Directory.CreateDirectory(dir);
        string versions = Path.Combine(dir, "versions");
        if (Directory.Exists(versions)) Directory.Delete(versions, recursive: true);
        var platform = UpdateService.Platform ?? UpdatePlatform.For("macOS", "arm64")!;

        string archive = realArchive != null ? Path.GetFullPath(realArchive) : Path.Combine(dir, "Kardashev-essai.zip");
        if (realArchive == null) File.Delete(archive);
        if (realArchive == null)
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
        {
            var exe = zip.CreateEntry(platform.Executable);
            exe.ExternalAttributes = (0x8000 | 0b111_101_101) << 16;
            using (var w = new StreamWriter(exe.Open())) w.Write("#!/bin/sh\necho Kardashev\n");
            using (var w = new StreamWriter(zip.CreateEntry("LISEZMOI.txt").Open())) w.Write("Archive d'essai de la mise à jour automatique.\n");
        }

        long build = Math.Max(currentBuild, 0) + 1;
        string version = $"v{DateTime.UtcNow:yyyy.MM.dd}-essai{build}";
        string key = platform.Keys[0];
        string sha = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(archive)));
        string json = "{\"format\":1,\"build\":" + build + ",\"version\":\"" + version + "\",\"date\":\"" + DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ") + "\","
            + "\"commit\":\"essai\",\"protocol\":0,\"content\":\"\",\"simBuild\":\"\",\"downloads\":{\"" + key + "\":{\"name\":\"Kardashev-essai.zip\","
            + "\"url\":" + System.Text.Json.JsonSerializer.Serialize(archive) + ",\"sha256\":\"" + sha + "\",\"size\":" + new FileInfo(archive).Length + "}}}";
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        string manifest = Path.Combine(dir, "latest.json"), signature = manifest + ".sig", tampered = Path.Combine(dir, "latest-altere.json");
        File.WriteAllBytes(manifest, bytes);
        File.WriteAllText(signature, Convert.ToBase64String(ecdsa.SignData(bytes, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)));
        File.WriteAllText(tampered, json.Replace("\"build\":" + build, "\"build\":" + (build + 1)));
        var trust = UpdateTrust.FromPublicKeyPem(ecdsa.ExportSubjectPublicKeyInfoPem(), allowLocalFiles: true)!;
        var store = new UpdateStore(versions);
        return new UpdateFixture
        {
            Dir = dir, Store = store, Platform = platform, Trust = trust, CurrentBuild = currentBuild, Version = version,
            Signature = signature, Tampered = tampered,
            Service = new UpdateService(new UpdateClient(trust, manifest, signature), store, currentBuild, platform) { DryRun = true },
        };
    }

    /// <summary>
    /// The path a player takes: the offer appears, « Mettre à jour » downloads, checks, installs and asks for the restart,
    /// and the version installed is the one the next launch hands over to. A manifest changed after signing is refused.
    /// </summary>
    public async Task Play(Node host, UpdateBanner banner, Action<bool, string> check, Func<string, Task> capture, Func<Task>? afterOffer = null)
    {
        await Until(host, () => Service.State is UpdateService.Phase.Available or UpdateService.Phase.UpToDate, 600);
        check(Service.State == UpdateService.Phase.Available && Service.Offer?.Download != null,
              $"mise à jour : le manifeste local signé annonce la version {Version} ({Service.State}, {Service.Error})");
        await Frames(host, 3);
        check(banner.Visible && banner.Text.StartsWith($"Mise à jour disponible : version {Version} (") && banner.Primary.Visible && banner.Primary.Text == "Mettre à jour",
              $"mise à jour : bandeau « Mise à jour disponible », bouton Mettre à jour ({banner.Text})");
        await capture("offre");
        if (afterOffer != null) await afterOffer();

        banner.Primary.EmitSignal(BaseButton.SignalName.Pressed);
        await Until(host, () => Service.State is UpdateService.Phase.Restarting or UpdateService.Phase.Failed, 1200);
        await Frames(host, 3);
        string exe = Service.InstalledDir is { } d ? Path.Combine(d, Platform.Executable) : "";
        check(Service.State == UpdateService.Phase.Restarting && File.Exists(exe) && banner.Text.Contains($"Version {Version} ") && banner.Text.Contains("redémarre"),
              $"mise à jour : téléchargée, vérifiée, installée, le bandeau annonce le redémarrage ({Service.State}, {Service.Error}, {banner.Text})");
        check(Store.FindNewer(CurrentBuild, Platform)?.Dir == Service.InstalledDir && Service.Launched is { } l && l.Program.Length > 0,
              $"mise à jour : le prochain lancement passe à la version installée ({Service.Launched?.Program})");
        if (!OperatingSystem.IsWindows() && File.Exists(exe))
            check(File.GetUnixFileMode(exe).HasFlag(UnixFileMode.UserExecute), "mise à jour : le programme installé est exécutable");
        await capture("installee");

        var refused = Task.Run(() => new UpdateClient(Trust, Tampered, Signature).CheckAsync(CurrentBuild, Platform));
        await Until(host, () => refused.IsCompleted, 300);
        check(refused.Exception?.InnerException is UpdateException e && e.Message.Contains("signature"), "mise à jour : un manifeste modifié après sa signature est refusé");
    }

    public static async Task Frames(Node host, int n)
    {
        for (int i = 0; i < n; i++) await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static async Task Until(Node host, Func<bool> done, int maxFrames)
    {
        for (int i = 0; i < maxFrames && !done(); i++) await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}

/// <summary>
/// --updatecheck DOSSIER: the update played on the title screen and the Multijoueur page, from a local signed manifest
/// (--update-archive FICHIER.zip: a real exported archive, then installed in DOSSIER/versions).
/// Captures DOSSIER/mise-a-jour-*.png, one line « UPDATECHECK OK n/n » and the exit code.
/// </summary>
public sealed partial class UpdateCheck : Node
{
    private readonly Main _main;
    private readonly UpdateFixture _fixture;
    private int _checks, _failures;

    private UpdateCheck(Main main, UpdateFixture fixture)
    {
        _main = main;
        _fixture = fixture;
        Name = "UpdateCheck";
    }

    /// <summary>The updater of the check, added by Main instead of the player's; the check itself starts beside it.</summary>
    public static UpdateService Service(Main main, string dir)
    {
        var args = new System.Collections.Generic.List<string>(OS.GetCmdlineArgs());
        int at = args.IndexOf("--update-archive");
        var fixture = UpdateFixture.Create(dir, UpdateService.Current.Build, at >= 0 && at + 1 < args.Count ? args[at + 1] : null);
        main.AddChild(new UpdateCheck(main, fixture));
        return fixture.Service;
    }

    public override void _Ready() => _ = Run();

    private void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) _failures++;
        GD.Print($"{(ok ? "OK" : "ÉCHEC")} {what}");
    }

    private async Task Capture(string name)
    {
        await UpdateFixture.Frames(this, 4);
        string path = Path.Combine(_fixture.Dir, $"mise-a-jour-{name}.png");
        if (NoWindow.Capture(GetViewport(), path) is { } img) img.SavePng(path);
    }

    private async Task Run()
    {
        await UpdateFixture.Frames(this, 20);
        if (_main.Menu is not { } menu) { Check(false, "menu affiché"); Finish(); return; }
        string version = UpdateService.Current.Version;
        Check(version.Length > 0 && menu.FooterText.EndsWith(" - " + version) && GetWindow().Title == $"Kardashev - {version}",
              $"version affichée dans le coin du menu et le titre de la fenêtre ({menu.FooterText} ; {GetWindow().Title})");
        await _fixture.Play(this, menu.UpdateBanner, Check, Capture, async () =>
        {
            menu.Show(Ui.MainMenu.Page.Multiplayer);
            await UpdateFixture.Frames(this, 4);
            var banner = (UpdateBanner)menu.MultiplayerPage.FindChild("UpdateBanner", true, false);
            Check(banner.Visible && banner.Text.Contains("parties en ligne") && !banner.Secondary.Visible,
                  $"Multijoueur : la mise à jour s'impose pour jouer en ligne, sans « Plus tard » ({banner.Text})");
            await Capture("multijoueur");
            menu.Show(Ui.MainMenu.Page.Home);
            await UpdateFixture.Frames(this, 2);
        });
        Finish();
    }

    private void Finish()
    {
        GD.Print($"UPDATECHECK {(_failures == 0 ? "OK" : "ÉCHEC")} {_checks - _failures}/{_checks}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }
}
