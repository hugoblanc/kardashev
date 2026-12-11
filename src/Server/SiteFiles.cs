using System;
using System.IO;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace Kardashev.Server;

/// <summary>
/// The game's website (the folder site/ of the repository), served as static files at the root of the server next to
/// /health and /v1. Read-only pages with no form and no account: the headers below let the page load only its own
/// files and call nothing but the GitHub API, which tells it the latest version of the game.
/// </summary>
public static class SiteFiles
{
    public const string ContentSecurityPolicy =
        "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; font-src 'self'; media-src 'self'; " +
        "connect-src https://api.github.com; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

    private const string Week = "public, max-age=604800, stale-while-revalidate=86400";
    private const string Revalidate = "no-cache";

    /// <summary>
    /// The folder to serve: the one configured, else site/ beside the binary (the Docker image), else site/ of the
    /// repository the binary was built in (dotnet run, the tests). Null when there is none: the server then has no page.
    /// </summary>
    public static string? Find(string configured)
    {
        if (configured.Trim().Length > 0) return HasPage(configured) ? Path.GetFullPath(configured) : null;
        string beside = Path.Combine(AppContext.BaseDirectory, "site");
        if (HasPage(beside)) return beside;
        // Only up to the repository this binary was built in, known by its solution file: never a stray site/ higher up.
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            if (!File.Exists(Path.Combine(dir.FullName, "Kardashev.slnx"))) continue;
            string site = Path.Combine(dir.FullName, "site");
            return HasPage(site) ? site : null;
        }
        return null;
    }

    private static bool HasPage(string dir) => File.Exists(Path.Combine(dir, "index.html"));

    public static void Use(WebApplication app, string root)
    {
        var files = new PhysicalFileProvider(root);
        var types = new FileExtensionContentTypeProvider();
        types.Mappings[".avif"] = "image/avif";
        types.Mappings[".webmanifest"] = "application/manifest+json";
        // The tools that make the pictures live in site/tools: they are not part of the page.
        app.Use((ctx, next) =>
        {
            // On every answer, the game's routes and the 404 included: they share the page's origin.
            ctx.Response.Headers.XContentTypeOptions = "nosniff";
            if (!IsHidden(ctx.Request.Path.Value ?? "")) return next(ctx);
            ctx.Response.StatusCode = StatusCodes.Status404NotFound;
            return System.Threading.Tasks.Task.CompletedTask;
        });
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = files,
            ContentTypeProvider = types,
            OnPrepareResponse = ctx => SetHeaders(ctx.Context.Response, ctx.File.Name),
        });
    }

    /// <summary>A path with a segment "tools" or one that starts with a dot, however it is written (case, doubled slashes).</summary>
    internal static bool IsHidden(string path)
    {
        foreach (string segment in path.Split('/', '\\'))
            if (segment.StartsWith('.') || segment.Equals("tools", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>
    /// Pictures, fonts and films keep a week; the page, its style and its script are asked again each time (a 304 when
    /// unchanged), so a new version of the site shows at once.
    /// </summary>
    private static void SetHeaders(HttpResponse response, string file)
    {
        var headers = response.Headers;
        headers.CacheControl = Path.GetExtension(file) is ".html" or ".css" or ".js" ? Revalidate : Week;
        headers.ContentSecurityPolicy = ContentSecurityPolicy;
        // Browsers only heed it over HTTPS, which the proxy in front of the server provides.
        headers.StrictTransportSecurity = "max-age=31536000";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
    }
}
