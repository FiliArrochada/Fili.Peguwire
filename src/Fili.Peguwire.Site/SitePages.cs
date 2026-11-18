using System.IO.Compression;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

namespace Fili.Peguwire.Site;

/// <summary>
/// The browser head's files, served from one folder by the web gateway and by the relay (shipped beside
/// each as <c>browser</c>: build/pack.cs, build/relay.cs). A file may be kept only Brotli-compressed
/// (<c>name.br</c>), which most of the bundle is to keep the install small: a browser accepting
/// <c>br</c> gets it as is, any other gets it decompressed. Only files inside the folder with a known
/// type are served; anything else is 404. The page holds no secret: a device needs its pairing code
/// before it reaches anything.
/// </summary>
public sealed class SitePages
{
    /// <summary>The folder beside the program (the desktop app, the relay) that holds the browser head.</summary>
    public const string Folder = "browser";

    const string Compressed = ".br";

    readonly string _root;
    readonly FileExtensionContentTypeProvider _types = new();

    /// <param name="root">The folder holding <c>index.html</c>.</param>
    public SitePages(string root)
    {
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        // The runtime's ICU data; .wasm and the rest are already known.
        _types.Mappings[".dat"] = "application/octet-stream";
    }

    /// <summary>The browser head beside this program, or null when this build does not carry it.</summary>
    public static SitePages? Beside(string directory)
    {
        // A packed page keeps index.html only compressed, as most of its files.
        var index = Path.Combine(directory, Folder, "index.html");
        return File.Exists(index) || File.Exists(index + Compressed) ? new SitePages(Path.Combine(directory, Folder)) : null;
    }

    /// <summary>
    /// The file for a request path (<c>""</c> is <c>index.html</c>) and whether only its compressed copy
    /// exists; null for a path outside the folder, of an unknown type, or with no such file.
    /// </summary>
    public (string Path, string ContentType, bool Compressed)? Find(string? requestPath)
    {
        var relative = string.IsNullOrEmpty(requestPath) ? "index.html" : requestPath;
        if (relative.Contains('\\') || relative.Contains(':') || relative.Split('/').Any(s => s is "" or "." or ".."))
            return null;
        var full = Path.GetFullPath(Path.Combine(_root, relative));
        if (!full.StartsWith(_root, StringComparison.Ordinal) || !_types.TryGetContentType(full, out var type))
            return null;
        if (File.Exists(full))
            return (full, type, false);
        return File.Exists(full + Compressed) ? (full + Compressed, type, true) : null;
    }

    /// <summary>Answers a GET for <paramref name="requestPath"/>.</summary>
    public async Task ServeAsync(HttpContext context, string? requestPath)
    {
        var response = context.Response;
        if (Find(requestPath) is not var (path, type, compressed))
        {
            response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        response.ContentType = type;
        response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        response.Headers[HeaderNames.XFrameOptions] = "DENY";
        // An update replaces the files under the same names: always ask again.
        response.Headers[HeaderNames.CacheControl] = "no-cache";
        if (!compressed)
        {
            await response.SendFileAsync(path, context.RequestAborted).ConfigureAwait(false);
            return;
        }

        response.Headers[HeaderNames.Vary] = HeaderNames.AcceptEncoding;
        if (AcceptsBrotli(context.Request))
        {
            response.Headers[HeaderNames.ContentEncoding] = "br";
            await response.SendFileAsync(path, context.RequestAborted).ConfigureAwait(false);
            return;
        }

        await using var file = File.OpenRead(path);
        await using var plain = new BrotliStream(file, CompressionMode.Decompress);
        await plain.CopyToAsync(response.Body, context.RequestAborted).ConfigureAwait(false);
    }

    static bool AcceptsBrotli(HttpRequest request) =>
        request.GetTypedHeaders().AcceptEncoding.Any(e => string.Equals(e.Value.Value, "br", StringComparison.OrdinalIgnoreCase) && e.Quality is not 0);
}
