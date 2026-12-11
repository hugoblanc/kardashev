using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Kardashev.Net.Update;

namespace Kardashev.Net.Tests;

/// <summary>The updater's chain of trust: signed manifest, archives from the releases only, sha256, safe unpacking.</summary>
public sealed class UpdateTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("kardashev-update-").FullName;
    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private static readonly UpdatePlatform Mac = UpdatePlatform.For("macOS", "arm64")!;
    private static readonly UpdatePlatform Windows = UpdatePlatform.For("Windows", "x86_64")!;

    public void Dispose()
    {
        _key.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    private UpdateTrust Trust(bool local = true) => UpdateTrust.FromPublicKeyPem(_key.ExportSubjectPublicKeyInfoPem(), local)!;

    private string Sign(byte[] data) => Convert.ToBase64String(_key.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence));

    private static string Manifest(long build, string downloads, int format = 1) =>
        $$"""{"format":{{format}},"build":{{build}},"version":"{{build}}","date":"2026-12-11T14:00:00Z","commit":"abc","protocol":7,"content":"f","simBuild":"1.0.0+abc","downloads":""" + "{" + downloads + "}}";

    private static string Entry(string key, string url, string sha = "0000000000000000000000000000000000000000000000000000000000000000", long size = 10) =>
        "\"" + key + "\":" + $$"""{"name":"Kardashev.zip","url":"{{url}}","sha256":"{{sha}}","size":{{size}}}""";

    /// <summary>A manifest and its signature as local files, for an <see cref="UpdateClient"/> that reads them.</summary>
    private UpdateClient Client(string manifest, string? signature = null)
    {
        string m = Path.Combine(_dir, "latest.json"), s = m + ".sig";
        byte[] bytes = Encoding.UTF8.GetBytes(manifest);
        File.WriteAllBytes(m, bytes);
        File.WriteAllText(s, signature ?? Sign(bytes));
        return new UpdateClient(Trust(), m, s);
    }

    private const string Release = UpdateTrust.DownloadPrefix + "v12/Kardashev-macOS.zip";

    [Fact]
    public async Task A_newer_signed_release_is_offered_with_the_archive_of_the_platform()
    {
        var offer = await Client(Manifest(12, Entry("macos", Release) + "," + Entry("windows", Release))).CheckAsync(11, Mac);
        Assert.Equal(UpdateVerdict.Available, offer.Verdict);
        Assert.Equal(Release, offer.Download!.Url);
        Assert.Equal(UpdateVerdict.UpToDate, (await Client(Manifest(12, Entry("macos", Release))).CheckAsync(12, Mac)).Verdict);
        Assert.Equal(UpdateVerdict.UpToDate, (await Client(Manifest(12, Entry("macos", Release))).CheckAsync(13, Mac)).Verdict);
    }

    [Fact]
    public async Task The_thin_archive_of_the_processor_comes_before_the_universal_one()
    {
        string thin = UpdateTrust.DownloadPrefix + "v12/Kardashev-macOS-arm64.zip";
        var offer = await Client(Manifest(12, Entry("macos", Release) + "," + Entry("macos-arm64", thin))).CheckAsync(11, Mac);
        Assert.Equal(thin, offer.Download!.Url);
    }

    [Fact]
    public async Task A_release_the_game_cannot_install_sends_to_the_download_page()
    {
        Assert.Equal(UpdateVerdict.PageOnly, (await Client(Manifest(12, Entry("macos", Release), format: 2)).CheckAsync(11, Mac)).Verdict);
        Assert.Equal(UpdateVerdict.PageOnly, (await Client(Manifest(12, Entry("macos", Release))).CheckAsync(11, Windows)).Verdict);
    }

    [Fact]
    public async Task A_manifest_changed_after_signing_or_signed_by_another_key_is_refused()
    {
        string manifest = Manifest(12, Entry("macos", Release));
        string signature = Sign(Encoding.UTF8.GetBytes(manifest));
        var tampered = Client(manifest.Replace("v12/Kardashev", "v12/Evil"), signature);
        Assert.Contains("signature", (await Assert.ThrowsAsync<UpdateException>(() => tampered.CheckAsync(11, Mac))).Message);

        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        byte[] bytes = Encoding.UTF8.GetBytes(manifest);
        var foreign = Client(manifest, Convert.ToBase64String(other.SignData(bytes, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)));
        await Assert.ThrowsAsync<UpdateException>(() => foreign.CheckAsync(11, Mac));
        await Assert.ThrowsAsync<UpdateException>(() => Client(manifest, "pas du base64 !").CheckAsync(11, Mac));
    }

    [Theory]
    [InlineData("http://github.com/hugoblanc/kardashev/releases/download/v12/K.zip")]
    [InlineData("https://github.com/someone/else/releases/download/v12/K.zip")]
    [InlineData("https://github.com.evil.fr/hugoblanc/kardashev/releases/download/v12/K.zip")]
    [InlineData("https://github.com/hugoblanc/kardashev/releases/download/v12/K.zip?x=1")]
    [InlineData("https://github.com/hugoblanc/kardashev/releases/download/../../../evil/K.zip")]
    [InlineData("/tmp/K.zip")]
    public void Archives_come_only_from_the_releases_of_the_game_over_HTTPS(string url)
    {
        var d = new UpdateDownload("K.zip", url, new string('a', 64), 10);
        Assert.NotNull(Trust(local: false).RefuseDownload(d));
        Assert.Null(Trust(local: false).RefuseDownload(d with { Url = Release }));
    }

    [Fact]
    public void Archives_need_a_real_sha256_and_a_bounded_size()
    {
        var trust = Trust(local: false);
        Assert.NotNull(trust.RefuseDownload(new UpdateDownload("K.zip", Release, "zz" + new string('a', 62), 10)));
        Assert.NotNull(trust.RefuseDownload(new UpdateDownload("K.zip", Release, new string('a', 63), 10)));
        Assert.NotNull(trust.RefuseDownload(new UpdateDownload("K.zip", Release, new string('a', 64), 0)));
        Assert.NotNull(trust.RefuseDownload(new UpdateDownload("K.zip", Release, new string('a', 64), UpdateTrust.MaxArchiveBytes + 1)));
        Assert.NotNull(trust.RefuseDownload(new UpdateDownload("../K.zip", Release, new string('a', 64), 10)));
    }

    [Fact]
    public void A_key_that_is_not_P256_is_not_a_release_key()
    {
        using var p384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        Assert.Null(UpdateTrust.FromPublicKeyPem(p384.ExportSubjectPublicKeyInfoPem()));
        Assert.Null(UpdateTrust.FromPublicKeyPem("pas une clé"));
    }

    private string Archive(params (string Name, string Text, bool Exec)[] files)
    {
        string path = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, text, exec) in files)
        {
            var e = zip.CreateEntry(name);
            e.ExternalAttributes = (exec ? 0b111_101_101 : 0b110_100_100) << 16 | 0x8000 << 16;
            using var w = new StreamWriter(e.Open());
            w.Write(text);
        }
        return path;
    }

    private static string Sha(string file) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)));

    [Fact]
    public async Task The_archive_is_kept_only_when_it_matches_the_manifest()
    {
        string zip = Archive(("Kardashev.app/Contents/MacOS/Kardashev", "jeu", true));
        long size = new FileInfo(zip).Length;
        var client = new UpdateClient(Trust());
        string target = Path.Combine(_dir, "got.zip");
        await client.DownloadAsync(new UpdateDownload("K.zip", zip, Sha(zip), size), target, null);
        Assert.Equal(Sha(zip), Sha(target));

        string bad = Path.Combine(_dir, "bad.zip");
        var e = await Assert.ThrowsAsync<UpdateException>(() => client.DownloadAsync(new UpdateDownload("K.zip", zip, new string('a', 64), size), bad, null));
        Assert.Contains("sha256", e.Message);
        await Assert.ThrowsAsync<UpdateException>(() => client.DownloadAsync(new UpdateDownload("K.zip", zip, Sha(zip), size - 1), bad, null));
        await Assert.ThrowsAsync<UpdateException>(() => client.DownloadAsync(new UpdateDownload("K.zip", zip, Sha(zip), size + 1), bad, null));
        Assert.False(File.Exists(bad));
        Assert.False(File.Exists(bad + ".part"));
    }

    private static UpdateManifest Parsed(long build) => UpdateManifest.Parse(Encoding.UTF8.GetBytes(Manifest(build, Entry("macos", Release))), out _)!;

    [Fact]
    public void An_installed_version_is_found_by_the_older_ones_and_cleans_up_behind_it()
    {
        var store = new UpdateStore(Path.Combine(_dir, "versions"));
        string zip = Archive(("Kardashev.app/Contents/MacOS/Kardashev", "jeu", true), ("Kardashev.app/Contents/Resources/Kardashev.pck", "pck", false));
        var m = Parsed(12);
        string dir = store.Install(zip, m, m.Downloads["macos"], Mac);
        Assert.Equal(Path.Combine(store.Root, "12"), dir);
        Assert.Equal(dir, store.FindNewer(11, Mac)?.Dir);
        Assert.Null(store.FindNewer(12, Mac));
        Assert.Null(store.FindNewer(11, Windows));
        if (!OperatingSystem.IsWindows())
        {
            Assert.True(File.GetUnixFileMode(Path.Combine(dir, Mac.Executable)).HasFlag(UnixFileMode.UserExecute));
            Assert.False(File.GetUnixFileMode(Path.Combine(dir, "Kardashev.app/Contents/Resources/Kardashev.pck")).HasFlag(UnixFileMode.UserExecute));
        }

        var m13 = Parsed(13);
        store.Install(zip, m13, m13.Downloads["macos"], Mac);
        Assert.Equal("13", Path.GetFileName(store.FindNewer(11, Mac)?.Dir));
        store.RemoveOlderThan(13);
        Assert.False(Directory.Exists(dir));
        Assert.Equal(["13"], Directory.GetDirectories(store.Root).Select(Path.GetFileName));
    }

    [Fact]
    public void A_version_that_never_reaches_its_menu_is_skipped_after_three_starts()
    {
        var store = new UpdateStore(Path.Combine(_dir, "versions"));
        var m = Parsed(12);
        string dir = store.Install(Archive(("Kardashev.app/Contents/MacOS/Kardashev", "jeu", true)), m, m.Downloads["macos"], Mac);
        Assert.Equal(dir, store.DirOf(Path.Combine(dir, Mac.Executable)));
        Assert.Null(store.DirOf(Path.Combine(_dir, "ailleurs", "Kardashev")));
        for (int i = 0; i < UpdateStore.MaxFailedStarts - 1; i++) UpdateStore.CountStart(dir);
        Assert.NotNull(store.FindNewer(11, Mac));
        UpdateStore.MarkHealthy(dir);
        for (int i = 0; i < UpdateStore.MaxFailedStarts; i++) UpdateStore.CountStart(dir);
        Assert.Null(store.FindNewer(11, Mac));
    }

    [Fact]
    public void A_folder_without_its_install_file_is_not_a_version()
    {
        var store = new UpdateStore(Path.Combine(_dir, "versions"));
        string half = Path.Combine(store.Root, "20", "Kardashev.app", "Contents", "MacOS");
        Directory.CreateDirectory(half);
        File.WriteAllText(Path.Combine(half, "Kardashev"), "moitié");
        Assert.Null(store.FindNewer(11, Mac));
    }

    [Theory]
    [InlineData("../evil")]
    [InlineData("a/../../evil")]
    [InlineData("/etc/evil")]
    [InlineData("C:/evil")]
    public void Unpacking_refuses_paths_out_of_the_folder(string name)
    {
        string zip = Archive((name, "x", false));
        Assert.Throws<UpdateException>(() => UpdateStore.Unpack(zip, Path.Combine(_dir, "out")));
        Assert.False(File.Exists(Path.Combine(_dir, "evil")));
    }

    [Fact]
    public void Unpacking_refuses_links_and_needs_the_game_program()
    {
        string path = Path.Combine(_dir, "link.zip");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            var e = zip.CreateEntry("Kardashev.exe");
            e.ExternalAttributes = 0xA1FF << 16;
            using var w = new StreamWriter(e.Open());
            w.Write("/etc/passwd");
        }
        Assert.Throws<UpdateException>(() => UpdateStore.Unpack(path, Path.Combine(_dir, "out")));

        var store = new UpdateStore(Path.Combine(_dir, "versions"));
        var m = Parsed(12);
        var e2 = Assert.Throws<UpdateException>(() => store.Install(Archive(("autre.txt", "x", false)), m, m.Downloads["macos"], Mac));
        Assert.Contains("programme", e2.Message);
        Assert.Empty(Directory.GetDirectories(store.Root));
    }

    [Fact]
    public void A_build_made_out_of_the_release_workflow_is_a_dev_build_named_after_its_commit()
    {
        Assert.False(BuildInfo.Current.IsRelease);
        Assert.Matches("^([0-9a-f]{7}-dev(\\+modifs)?|dev)$", BuildInfo.Current.Version);
        Assert.Equal(SimBuild.Current, BuildInfo.Current.Version);
        Assert.Equal("11 décembre 2026", BuildInfo.FrenchDate("2026-12-11T14:00:00Z"));
    }

    [Fact]
    public void A_newer_version_on_macOS_starts_through_open_and_gets_the_arguments()
    {
        var (program, args) = Mac.Launch("/v/12", ["--load", "rapide"]);
        Assert.Equal("/usr/bin/open", program);
        Assert.Equal(["-n", Path.Combine("/v/12", "Kardashev.app"), "--args", "--load", "rapide"], args);
        Assert.Equal(["--x"], UpdatePlatform.PassedOn(["-psn_0_1234", "--x"]));
        Assert.Equal(Path.Combine("/v/12", "Kardashev.exe"), Windows.Launch("/v/12", []).Program);
        Assert.Null(UpdatePlatform.For("Linux", "x86_64"));
    }
}
