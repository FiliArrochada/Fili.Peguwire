using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Fili.Peguwire.Updates;
using Microsoft.Extensions.Logging;
using static Fili.Peguwire.Localization.Texts;
using Uri = Android.Net.Uri;

namespace Fili.Peguwire.Android;

/// <summary>
/// Updates the phone app from the release feed (<see cref="GitHubReleases"/>): the release's
/// <c>Peguwire-android-&lt;arch&gt;.apk</c>, downloaded in the background into the app's cache, checked
/// against the size and SHA-256 the feed states, then handed to Android's own installer
/// (<see cref="PackageInstaller"/>) only when the person taps <i>Install update</i>. Android asks the person
/// again and accepts it only when it is signed with the installed app's key, then replaces the app, which
/// ends this process: programs on the computer keep running, as on any close (ADR-0010).
/// </summary>
public sealed class ApkUpdateClient : IUpdateClient
{
    readonly Context _context;
    readonly ILogger _logger;
    readonly string? _feed;
    readonly string? _assetName;
    readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(10) };
    (string Version, ReleaseAsset Asset, string? Notes)? _found;
    string? _downloaded;

    public ApkUpdateClient(Context context, ILogger<ApkUpdateClient> logger)
    {
        _context = context;
        _logger = logger;
        _feed = GitHubReleases.FeedUrl;
        try
        {
            CurrentVersion = context.PackageManager?.GetPackageInfo(context.PackageName!, 0)?.VersionName;
        }
        catch (Exception e)
        {
            _logger.LogWarning("Installed version unreadable: {Kind}", e.GetType().Name);
        }

        _assetName = AssetFor(RuntimeInformation.ProcessArchitecture);
        if (GitHubReleases.LatestUri(_feed) is null)
            Unavailable = Tr.Updates_NoFeed;
        else if (CurrentVersion is null)
            Unavailable = Tr.Updates_SetupFailed;
        else if (_assetName is null)
            Unavailable = Tr.Updates_NoPackage;
    }

    /// <summary>The release file for a processor: the release names each <c>Peguwire-android-&lt;arch&gt;.apk</c>.</summary>
    internal static string? AssetFor(Architecture architecture) => architecture switch
    {
        Architecture.Arm64 => "Peguwire-android-arm64.apk",
        Architecture.X64 => "Peguwire-android-x64.apk",
        _ => null,
    };

    public string? Unavailable { get; }

    public string? CurrentVersion { get; }

    public UpdateApply Apply => UpdateApply.Install;

    public IReadOnlyList<string> FolderUsers() => [];

    public void ApplyAfterExit(bool restart)
    {
        // Android installs only with the person's confirmation, never after exit.
    }

    /// <summary>The found release's notes from its GitHub page, without the download table: Markdown only.</summary>
    public string? Notes => _found?.Notes;

    public async Task<string?> CheckAsync(CancellationToken cancellationToken)
    {
        if (Unavailable is not null || _feed is null || _assetName is null)
            return null;
        var latest = await GitHubReleases.LatestAsync(_http, _feed, cancellationToken).ConfigureAwait(false);
        if (latest is null || !ReleaseVersion.IsNewer(latest.Version, CurrentVersion))
        {
            _logger.LogInformation("Update check: up to date");
            return null;
        }

        // A release made without the signing key carries no APK: nothing to install.
        if (latest.Asset(_assetName) is not { } asset)
        {
            _logger.LogWarning("Update check: {Version} has no package for this device", latest.Version);
            throw new InvalidOperationException(Tr.Updates_NoPackage);
        }

        _logger.LogInformation("Update check: {Version}", latest.Version);
        _found = (latest.Version, asset, latest.Notes);
        return latest.Version;
    }

    public async Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken)
    {
        if (_found is not var (version, asset, _))
            return;
        var folder = Path.Combine(_context.CacheDir!.AbsolutePath, "updates");
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, $"Peguwire-{version}.apk");
        // Earlier downloads are of no use once a newer one is found.
        foreach (var old in Directory.EnumerateFiles(folder).Where(f => !string.Equals(f, target, StringComparison.Ordinal)))
            TryDelete(old);
        if (File.Exists(target) && Matches(target, asset))
        {
            _downloaded = target;
            progress(100);
            return;
        }

        var partial = target + ".part";
        using (var response = await _http.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? asset.Size;
            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using var file = File.Create(partial);
            var buffer = new byte[81920];
            long done = 0;
            var shown = -1;
            int read;
            while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                done += read;
                if (total > 0 && (int)(done * 100 / total) is var p && p != shown)
                    progress(shown = Math.Min(p, 100));
            }
        }

        if (!Matches(partial, asset))
        {
            TryDelete(partial);
            _logger.LogWarning("Update download did not match the release");
            throw new InvalidDataException(Tr.Updates_DownloadDamaged);
        }

        File.Move(partial, target, overwrite: true);
        _downloaded = target;
        _logger.LogInformation("Update downloaded: {Version}", version);
    }

    public async Task<string?> ApplyNowAsync(CancellationToken cancellationToken)
    {
        if (_downloaded is not { } apk || !File.Exists(apk))
            return null;
        var packages = _context.PackageManager!;
        // Android 8 and later ask once per app; the same button tries again when the person comes back.
        if (OperatingSystem.IsAndroidVersionAtLeast(26) && !packages.CanRequestPackageInstalls())
        {
            var settings = new Intent(global::Android.Provider.Settings.ActionManageUnknownAppSources, Uri.Parse("package:" + _context.PackageName));
            settings.AddFlags(ActivityFlags.NewTask);
            _context.StartActivity(settings);
            return Tr.Updates_AllowInstall;
        }

        var installer = packages.PackageInstaller;
        var parameters = new PackageInstaller.SessionParams(PackageInstallMode.FullInstall);
        parameters.SetAppPackageName(_context.PackageName);
        var length = new FileInfo(apk).Length;
        parameters.SetSize(length);
        var id = installer.CreateSession(parameters);
        var outcome = UpdateInstallReceiver.Expect(id);
        try
        {
            using var session = installer.OpenSession(id);
            await using (var write = session.OpenWrite("peguwire.apk", 0, length))
            await using (var read = File.OpenRead(apk))
            {
                await read.CopyToAsync(write, cancellationToken).ConfigureAwait(false);
                await write.FlushAsync(cancellationToken).ConfigureAwait(false);
                session.Fsync(write);
            }

            var intent = new Intent(_context, typeof(UpdateInstallReceiver));
            // Android 12 and later: the installer fills in the outcome, so it must be mutable.
            var flags = PendingIntentFlags.UpdateCurrent | (OperatingSystem.IsAndroidVersionAtLeast(31) ? PendingIntentFlags.Mutable : 0);
            var pending = PendingIntent.GetBroadcast(_context, id, intent, flags)!;
            session.Commit(pending.IntentSender);
            _logger.LogInformation("Update handed to the installer");
        }
        catch
        {
            UpdateInstallReceiver.Forget(id);
            installer.AbandonSession(id);
            throw;
        }

        // Success replaces this process; anything else comes back here.
        var (status, message) = await outcome.WaitAsync(cancellationToken).ConfigureAwait(false);
        _logger.LogWarning("Update not installed: status {Status}", status);
        return status == (int)PackageInstallStatus.FailureAborted
            ? Tr.Updates_InstallCancelled
            : Fmt(Tr.Updates_InstallFailed, string.IsNullOrWhiteSpace(message) ? status.ToString(System.Globalization.CultureInfo.InvariantCulture) : message);
    }

    static bool Matches(string path, ReleaseAsset asset)
    {
        var info = new FileInfo(path);
        if (!info.Exists || (asset.Size > 0 && info.Length != asset.Size))
            return false;
        if (asset.Sha256 is not { } expected)
            return true;
        using var stream = info.OpenRead();
        return string.Equals(Convert.ToHexStringLower(SHA256.HashData(stream)), expected, StringComparison.Ordinal);
    }

    static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Left for the next start: the cache is Android's to clear too.
        }
    }
}
