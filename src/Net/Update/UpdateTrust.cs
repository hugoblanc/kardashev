using System;
using System.Security.Cryptography;

namespace Kardashev.Net.Update;

/// <summary>
/// What the updater believes. The manifest must be signed by the release key (ECDSA P-256, SHA-256, the signature in
/// DER then base64, as "openssl dgst -sha256 -sign" writes it), whose public half is in the game. The manifest and the
/// archives come only from the game's GitHub releases, over HTTPS; each archive must match the sha256 and the size the
/// signed manifest gives.
/// </summary>
public sealed class UpdateTrust
{
    public const string Repository = "hugoblanc/kardashev";
    /// <summary>The newest release's manifest and its signature (GitHub redirects to the release's own files).</summary>
    public const string ManifestUrl = "https://github.com/" + Repository + "/releases/latest/download/latest.json";
    public const string SignatureUrl = ManifestUrl + ".sig";
    /// <summary>Every archive the manifest points to starts with this.</summary>
    public const string DownloadPrefix = "https://github.com/" + Repository + "/releases/download/";
    /// <summary>Where a player gets the game by hand (the updater sends there when it cannot do the job).</summary>
    public const string DownloadPage = "https://kardashev.neverblunder.com";
    /// <summary>Above this, an archive is refused before it is downloaded (the whole game weighs about 160 MB).</summary>
    public const long MaxArchiveBytes = 1L << 30;

    private readonly ECDsa _key;

    /// <summary>
    /// <paramref name="allowLocalFiles"/>: the self-test's manifests point to files on this machine. Never for players:
    /// only the self-test and --updatecheck build a trust that allows them, with a key they made for the occasion.
    /// </summary>
    private UpdateTrust(ECDsa key, bool allowLocalFiles)
    {
        _key = key;
        AllowLocalFiles = allowLocalFiles;
    }

    public bool AllowLocalFiles { get; }

    /// <summary>Null when the PEM is not an EC public key on P-256 (the game then never updates, and says so in its log).</summary>
    public static UpdateTrust? FromPublicKeyPem(string pem, bool allowLocalFiles = false)
    {
        var key = ECDsa.Create();
        try { key.ImportFromPem(pem); }
        catch (Exception e) when (e is ArgumentException or CryptographicException) { key.Dispose(); return null; }
        if (key.KeySize != 256) { key.Dispose(); return null; }
        return new UpdateTrust(key, allowLocalFiles);
    }

    public bool IsSigned(ReadOnlySpan<byte> manifest, string signatureBase64)
    {
        byte[] signature;
        try { signature = Convert.FromBase64String(signatureBase64.Trim()); }
        catch (FormatException) { return false; }
        if (signature.Length is 0 or > 80) return false;
        try { return _key.VerifyData(manifest, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence); }
        catch (CryptographicException) { return false; }
    }

    /// <summary>Null when the archive may be downloaded from there, else why not.</summary>
    public string? RefuseDownload(UpdateDownload d)
    {
        if (d.Size <= 0 || d.Size > MaxArchiveBytes) return "taille d'archive invalide";
        if (d.Sha256.Length != 64 || !IsHex(d.Sha256)) return "empreinte sha256 invalide";
        if (d.Name.Length is 0 or > 80 || d.Name.IndexOfAny(['/', '\\']) >= 0 || d.Name.StartsWith('.')) return "nom d'archive invalide";
        if (AllowLocalFiles && System.IO.Path.IsPathFullyQualified(d.Url)) return null;
        if (!Uri.TryCreate(d.Url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !d.Url.StartsWith(DownloadPrefix, StringComparison.Ordinal)
            || d.Url.Contains("..", StringComparison.Ordinal) || d.Url.Contains('%') || uri.Query.Length > 0)
            return "adresse de téléchargement hors des versions publiées du jeu";
        return null;
    }

    private static bool IsHex(string s)
    {
        foreach (char c in s) if (!char.IsAsciiHexDigit(c)) return false;
        return true;
    }
}
