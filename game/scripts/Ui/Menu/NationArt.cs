using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Ui;

/// <summary>
/// The pictures of the nations (game/assets/ui/nations, PROVENANCE.md beside them): an illustration &lt;key&gt;.jpg and an
/// emblem &lt;key&gt;-embleme.png, read from their bytes (importer "keep", like the map pictures). One cache per screen, not
/// a static one: a static texture outlives the engine and leaks at exit.
/// </summary>
public sealed class NationArt
{
    public const string Folder = "res://assets/ui/nations";
    private readonly Dictionary<string, Texture2D?> _cache = new();

    /// <summary>Pictures asked for and not found (client checks).</summary>
    public HashSet<string> Missing { get; } = new();

    public Texture2D? Illustration(string nation) => Get($"{Folder}/{nation}.jpg");

    public Texture2D? Emblem(string nation) => Get($"{Folder}/{nation}-embleme.png");

    private Texture2D? Get(string path)
    {
        if (_cache.TryGetValue(path, out var cached)) return cached;
        var tex = Load(path);
        if (tex == null) Missing.Add(path);
        return _cache[path] = tex;
    }

    /// <summary>One picture, uncached (a single emblem on a button).</summary>
    public static Texture2D? Load(string path)
    {
        var bytes = FileAccess.FileExists(path) ? FileAccess.GetFileAsBytes(path) : [];
        if (bytes.Length == 0) return null;
        var img = new Image();
        var read = path.EndsWith(".jpg") ? img.LoadJpgFromBuffer(bytes) : img.LoadPngFromBuffer(bytes);
        return read == Error.Ok ? ImageTexture.CreateFromImage(img) : null;
    }

    public static Texture2D? LoadEmblem(string nation) => Load($"{Folder}/{nation}-embleme.png");
}
