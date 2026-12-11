using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Kardashev.Net.Update;

/// <summary>What the release says compared with this game.</summary>
public enum UpdateVerdict
{
    /// <summary>This game is the newest (or newer: a build made after the release).</summary>
    UpToDate,
    /// <summary>A newer version, with an archive for this platform that the game can install itself.</summary>
    Available,
    /// <summary>A newer version that this game cannot install (new manifest format, no archive for this platform): the download page.</summary>
    PageOnly,
}

public sealed record UpdateOffer(UpdateVerdict Verdict, UpdateManifest Manifest, UpdateDownload? Download);

/// <summary>
/// Reads the signed manifest of the newest release, and downloads an archive checked against it. Every failure is an
/// <see cref="UpdateException"/> with a reason in French for the player.
/// </summary>
public sealed class UpdateClient(UpdateTrust trust, string manifestUrl = UpdateTrust.ManifestUrl, string signatureUrl = UpdateTrust.SignatureUrl)
{
    private static readonly HttpClient Http = CreateHttp();

    private static HttpClient CreateHttp()
    {
        // Redirects stay on HTTPS (HttpClient never follows HTTPS to HTTP); GitHub answers releases/latest/download with one.
        var http = new HttpClient(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(10), MaxAutomaticRedirections = 5 })
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Kardashev-updater/1");
        return http;
    }

    public async Task<UpdateOffer> CheckAsync(long currentBuild, UpdatePlatform platform, CancellationToken cancel = default)
    {
        byte[] manifest = await ReadSmall(manifestUrl, 64 * 1024, cancel).ConfigureAwait(false);
        byte[] signature = await ReadSmall(signatureUrl, 1024, cancel).ConfigureAwait(false);
        if (!trust.IsSigned(manifest, System.Text.Encoding.ASCII.GetString(signature)))
            throw new UpdateException("signature du manifeste invalide : mise à jour refusée");
        var m = UpdateManifest.Parse(manifest, out var error) ?? throw new UpdateException(error!);
        if (m.Build <= currentBuild) return new UpdateOffer(UpdateVerdict.UpToDate, m, null);
        var download = m.DownloadFor(platform.Keys);
        if (m.Format != UpdateManifest.SupportedFormat || download == null) return new UpdateOffer(UpdateVerdict.PageOnly, m, null);
        if (trust.RefuseDownload(download) is { } refused) throw new UpdateException(refused);
        return new UpdateOffer(UpdateVerdict.Available, m, download);
    }

    /// <summary>
    /// Downloads the archive to <paramref name="target"/>, reporting the share done (0 to 1). The file is kept only when
    /// its size and sha256 are those of the signed manifest.
    /// </summary>
    public async Task DownloadAsync(UpdateDownload d, string target, IProgress<double>? progress, CancellationToken cancel = default)
    {
        if (trust.RefuseDownload(d) is { } refused) throw new UpdateException(refused);
        string partial = target + ".part";
        try
        {
            using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                // A server that stops answering fails after a minute instead of hanging the progress bar forever.
                using var stalled = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                stalled.CancelAfter(TimeSpan.FromSeconds(60));
                Stream opened;
                try { opened = await OpenAsync(d.Url, stalled.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { throw new UpdateException("le serveur ne répond pas depuis une minute"); }
                await using (var output = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true))
                await using (var input = opened)
                {
                    var buffer = new byte[1 << 16];
                    long done = 0;
                    int read;
                    while (true)
                    {
                        stalled.CancelAfter(TimeSpan.FromSeconds(60));
                        try { read = await input.ReadAsync(buffer, stalled.Token).ConfigureAwait(false); }
                        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { throw new UpdateException("téléchargement bloqué depuis une minute"); }
                        if (read == 0) break;
                        done += read;
                        if (done > d.Size) throw new UpdateException("archive plus grande qu'annoncé : refusée");
                        sha.AppendData(buffer, 0, read);
                        await output.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
                        progress?.Report((double)done / d.Size);
                    }
                    if (done != d.Size) throw new UpdateException("téléchargement incomplet");
                }
                string actual = Convert.ToHexStringLower(sha.GetHashAndReset());
                if (!actual.Equals(d.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new UpdateException("empreinte sha256 de l'archive différente du manifeste : refusée");
            }
            File.Move(partial, target, overwrite: true);
        }
        catch (Exception e) when (e is HttpRequestException or IOException)
        {
            throw new UpdateException("téléchargement interrompu : " + e.Message);
        }
        finally
        {
            if (File.Exists(partial)) File.Delete(partial);
        }
    }

    private async Task<Stream> OpenAsync(string url, CancellationToken cancel)
    {
        if (trust.AllowLocalFiles && Path.IsPathFullyQualified(url)) return File.OpenRead(url);
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) throw new UpdateException("adresse hors HTTPS refusée");
        var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            response.Dispose();
            throw new UpdateException($"le serveur des versions répond {(int)response.StatusCode}");
        }
        if (response.RequestMessage?.RequestUri is { } final && final.Scheme != Uri.UriSchemeHttps)
        {
            response.Dispose();
            throw new UpdateException("téléchargement hors HTTPS refusé");
        }
        return await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
    }

    private async Task<byte[]> ReadSmall(string url, int max, CancellationToken cancel)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            await using var stream = await OpenAsync(url, timeout.Token).ConfigureAwait(false);
            using var memory = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) > 0)
            {
                if (memory.Length + read > max) throw new UpdateException("manifeste trop grand : refusé");
                memory.Write(buffer, 0, read);
            }
            return memory.ToArray();
        }
        catch (Exception e) when (e is HttpRequestException or IOException or OperationCanceledException && !cancel.IsCancellationRequested)
        {
            throw new UpdateException("serveur des versions injoignable");
        }
    }
}

public sealed class UpdateException(string message) : Exception(message);
