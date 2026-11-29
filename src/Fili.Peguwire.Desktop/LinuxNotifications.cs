using System.Runtime.Versioning;
using Fili.Peguwire.Common;
using Microsoft.Extensions.Logging;
using Tmds.DBus.Protocol;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// The desktop's notifications on Linux (docs/design/22 step 4): <c>org.freedesktop.Notifications</c> on
/// the session bus, which every desktop's notification daemon serves (Xfce, GNOME, KDE). A newer
/// notification about the same terminal replaces its last (the id the daemon gave). No session bus or
/// no daemon is logged once and notifications stay off for the run; it never stops the app.
/// </summary>
[SupportedOSPlatform("linux")]
public sealed class LinuxNotifications(ILogger<LinuxNotifications> log) : ISystemNotifications, IDisposable
{
    const string Service = "org.freedesktop.Notifications";
    const string ObjectPath = "/org/freedesktop/Notifications";

    readonly Lock _gate = new();
    readonly Dictionary<string, uint> _ids = new(StringComparer.Ordinal);
    readonly SemaphoreSlim _order = new(1, 1);
    DBusConnection? _bus;
    bool _failed;

    public bool OnByDefault => false;

    public bool CanKeepRunning => false;

    public void KeepRunning(bool on)
    {
    }

    public void Show(string key, string title, string body) => _ = ShowAsync(key, title, body);

    async Task ShowAsync(string key, string title, string body)
    {
        // One at a time, so a notification replacing another knows the id the first was given.
        await _order.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_failed)
                return;
            if (_bus is null)
            {
                var bus = new DBusConnection(DBusAddress.Session ?? throw new InvalidOperationException("no session bus"));
                await bus.ConnectAsync().ConfigureAwait(false);
                _bus = bus;
            }
            uint replaces;
            lock (_gate)
                replaces = _ids.GetValueOrDefault(key);
            var id = await _bus.CallMethodAsync(Notify(_bus, replaces, title, body), (message, _) => message.GetBodyReader().ReadUInt32(), null)
                .ConfigureAwait(false);
            lock (_gate)
                _ids[key] = id;
        }
        catch (Exception e) when (e is DBusExceptionBase or IOException or InvalidOperationException)
        {
            _failed = true;
            log.LogWarning("System notifications unavailable: {Error}", e.Message);
        }
        finally
        {
            _order.Release();
        }
    }

    /// <summary>
    /// <c>Notify(app_name, replaces_id, app_icon, summary, body, actions, hints, expire_timeout)</c>: the
    /// app's name, no actions or hints, and the daemon's own timeout.
    /// </summary>
    static MessageBuffer Notify(DBusConnection bus, uint replaces, string title, string body)
    {
        using var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: Service, path: ObjectPath, @interface: Service, member: "Notify", signature: "susssasa{sv}i");
        writer.WriteString("Peguwire");
        writer.WriteUInt32(replaces);
        writer.WriteString("");
        writer.WriteString(title);
        writer.WriteString(Markup(body));
        writer.WriteArray(Array.Empty<string>());
        var hints = writer.WriteDictionaryStart();
        writer.WriteDictionaryEnd(hints);
        writer.WriteInt32(-1);
        return writer.CreateMessage();
    }

    /// <summary>The body as plain text in the daemon's markup (most read a little HTML there): only &amp;, &lt; and &gt; escaped.</summary>
    internal static string Markup(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    public void Dispose() => _bus?.Dispose();
}
