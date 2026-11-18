using System.IO.Compression;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Fili.Peguwire.Site;
using Fili.Peguwire.Transport;
using Fili.Peguwire.Transport.Web.Host;

namespace Fili.Peguwire.UnitTests;

/// <summary>The gateway serves the browser head's files, and nothing else (ADR-0019, step 2d).</summary>
public sealed class SitePagesTests : IDisposable
{
    static readonly X509Certificate2 Certificate = ComputerCertificate.Create();

    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-site-").FullName;
    readonly string _root;

    static CancellationToken Token => TestContext.Current.CancellationToken;

    public SitePagesTests()
    {
        _root = Directory.CreateDirectory(Path.Combine(_dir, SitePages.Folder)).FullName;
        File.WriteAllText(Path.Combine(_root, "index.html"), "<html>page</html>");
        Directory.CreateDirectory(Path.Combine(_root, "_framework"));
        // Kept only compressed, as build/pack.cs ships most of the bundle.
        using (var file = File.Create(Path.Combine(_root, "_framework", "app.wasm.br")))
        using (var brotli = new BrotliStream(file, CompressionLevel.Fastest))
            brotli.Write("wasm-bytes"u8);
        File.WriteAllText(Path.Combine(_root, "notes.unknownkind"), "not served");
        File.WriteAllText(Path.Combine(_dir, "outside.txt"), "not served");
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    SitePages Site => new(_root);

    [Fact]
    public void Only_files_inside_the_folder_with_a_known_type_are_found()
    {
        Assert.Equal((Path.Combine(_root, "index.html"), "text/html", false), Site.Find(""));
        Assert.Equal((Path.Combine(_root, "_framework", "app.wasm.br"), "application/wasm", true), Site.Find("_framework/app.wasm"));
        Assert.Null(Site.Find("../outside.txt"));
        Assert.Null(Site.Find("_framework/../../outside.txt"));
        Assert.Null(Site.Find("..\\outside.txt"));
        Assert.Null(Site.Find("C:/outside.txt"));
        Assert.Null(Site.Find("notes.unknownkind"));
        Assert.Null(Site.Find("missing.js"));
    }

    [Fact]
    public void The_page_is_found_beside_the_app_only_when_the_build_carries_it()
    {
        Assert.NotNull(SitePages.Beside(_dir));
        Assert.Null(SitePages.Beside(_root));

        // As packed: index.html too is kept only compressed.
        using (var file = File.Create(Path.Combine(_root, "index.html.br")))
        using (var brotli = new BrotliStream(file, CompressionLevel.Fastest))
            brotli.Write("<html>page</html>"u8);
        File.Delete(Path.Combine(_root, "index.html"));
        Assert.NotNull(SitePages.Beside(_dir));
        Assert.Equal((Path.Combine(_root, "index.html.br"), "text/html", true), Site.Find(""));
    }

    [Fact]
    public async Task The_gateway_serves_the_page_and_a_compressed_file_as_each_browser_takes_it()
    {
        await using var gateway = new WebGateway(() => new WebGatewayTests.EchoCore(), _ => null, site: Site);
        await gateway.StartAsync(IPAddress.Loopback, 0, Certificate, Token);
        using var http = Client(DecompressionMethods.None);

        var page = await http.GetAsync(gateway.Address, Token);
        Assert.Equal("<html>page</html>", await page.Content.ReadAsStringAsync(Token));
        Assert.Equal("nosniff", page.Headers.GetValues("X-Content-Type-Options").Single());

        using var brotli = new HttpRequestMessage(HttpMethod.Get, new Uri(gateway.Address!, "_framework/app.wasm"));
        brotli.Headers.AcceptEncoding.ParseAdd("gzip, br");
        var compressed = await http.SendAsync(brotli, Token);
        Assert.Equal(["br"], compressed.Content.Headers.ContentEncoding);
        Assert.Equal("application/wasm", compressed.Content.Headers.ContentType?.MediaType);
        Assert.Equal(File.ReadAllBytes(Path.Combine(_root, "_framework", "app.wasm.br")), await compressed.Content.ReadAsByteArrayAsync(Token));

        var plain = await http.GetAsync(new Uri(gateway.Address!, "_framework/app.wasm"), Token);
        Assert.Empty(plain.Content.Headers.ContentEncoding);
        Assert.Equal("wasm-bytes", Encoding.UTF8.GetString(await plain.Content.ReadAsByteArrayAsync(Token)));

        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(new Uri(gateway.Address!, "notes.unknownkind"), Token)).StatusCode);
        // The socket's path is still the socket's.
        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync(new Uri(gateway.Address!, WebGateway.ConnectPath), Token)).StatusCode);
    }

    [Fact]
    public async Task A_gateway_without_the_page_serves_nothing_but_the_socket()
    {
        await using var gateway = new WebGateway(() => new WebGatewayTests.EchoCore(), _ => null);
        await gateway.StartAsync(IPAddress.Loopback, 0, Certificate, Token);
        using var http = Client(DecompressionMethods.All);

        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(gateway.Address, Token)).StatusCode);
    }

    static HttpClient Client(DecompressionMethods decompression) => new(new HttpClientHandler
    {
        AutomaticDecompression = decompression,
        ServerCertificateCustomValidationCallback = (_, c, _, _) => c?.Thumbprint == Certificate.Thumbprint,
    });
}
