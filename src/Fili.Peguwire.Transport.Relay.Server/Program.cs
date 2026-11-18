using System.Net;
using Fili.Peguwire.Transport.Relay.Server;

// Peguwire's relay. Settings, from the environment (or appsettings.json beside it, or --Relay:Key=…):
//   Relay__Key      the relay key, at least 16 characters: computers must present it. Required.
//   Relay__Listen   the address to listen on: 127.0.0.1 by default (a reverse proxy on the same
//                   machine); the container image sets 0.0.0.0.
//   Relay__Port     the port, 8080 by default.
// It listens plain HTTP: put a reverse proxy with a certificate for your domain in front of it.
// With the browser head beside it (browser/, in each release), it serves Peguwire's page too.
var configuration = new ConfigurationBuilder()
    .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: true)
    .AddEnvironmentVariables()
    .AddCommandLine(args)
    .Build();
var key = configuration["Relay:Key"];
if (key is not { Length: >= 16 })
{
    Console.Error.WriteLine("Set Relay__Key to a secret of at least 16 characters: Peguwire computers present it to use this relay.");
    return 2;
}

var listen = IPAddress.Parse(configuration["Relay:Listen"] ?? "127.0.0.1");
var port = int.Parse(configuration["Relay:Port"] ?? "8080", System.Globalization.CultureInfo.InvariantCulture);
using var loggers = LoggerFactory.Create(b => b.AddSimpleConsole(o => o.SingleLine = true));
var site = Fili.Peguwire.Site.SitePages.Beside(AppContext.BaseDirectory);
var logger = loggers.CreateLogger<RelayServer>();
await using var relay = new RelayServer(key, logger, site);
await relay.StartAsync(listen, port);
logger.LogInformation(site is null ? "No browser page beside the relay: it serves none" : "Serving the browser page");

var stopped = new TaskCompletionSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stopped.TrySetResult(); };
// A container's stop (docker stop sends SIGTERM).
using var terminate = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGTERM, s =>
{
    s.Cancel = true;
    stopped.TrySetResult();
});
await stopped.Task;
return 0;
