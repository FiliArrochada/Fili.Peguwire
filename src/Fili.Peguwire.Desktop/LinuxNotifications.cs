using System.Runtime.Versioning;
using Fili.Peguwire.Common;
using Microsoft.Extensions.Logging;
using Tmds.DBus.Protocol;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// The desktop's notifications on Linux (docs/design/22 step 4): <c>org.freedesktop.Notifications</c> on
/// the session bus, which every desktop's notification daemon serves (Xfce, GNOME, KDE). A newer
/// notification about the same terminal replaces its last (the id the daemon gave), and one answered is
/// closed (<c>CloseNotification</c>). No session bus or no daemon is logged and tried again only after
/// <see cref="RetryGate.Wait"/> (a daemon restarting comes back); it never stops the app.
/// <para>
/// A click brings the window forward and opens the terminal the notification named (<paramref name="bringForward"/>,
/// given that terminal or null): each notification carries the
/// <c>default</c> action, which most daemons invoke for a click on the notification itself, and the
/// daemon's <c>ActionInvoked</c> signal for one of this run's notifications calls it. Xfce's daemon
/// (xfce4-notifyd, Debian 13) does not: a click on the notification only dismisses it, and the default
/// action is a button carrying its label, which brings the window forward (seen live, 2026-11-30). In this process, so any run
/// (one beside the person's app too) brings its own window.
/// </para>
/// </summary>
[SupportedOSPlatform("linux")]
public sealed class LinuxNotifications(ILogger<LinuxNotifications> log, Action<string?> bringForward) : ISystemNotifications, IDisposable
{
    /// <summary>The action a click on the notification itself invokes (the notification spec's name for it).</summary>
    internal const string DefaultAction = "default";

    const string Service = "org.freedesktop.Notifications";
    const string ObjectPath = "/org/freedesktop/Notifications";

    readonly Lock _gate = new();
    readonly Dictionary<string, uint> _ids = new(StringComparer.Ordinal);
    /// <summary>What a click on each of this run's notifications opens, by the id the daemon gave it.</summary>
    readonly Dictionary<uint, string?> _opens = [];
    readonly SemaphoreSlim _order = new(1, 1);
    readonly RetryGate _retry = new();
    DBusConnection? _bus;

    public bool OnByDefault => false;

    public bool CanKeepRunning => false;

    public void KeepRunning(bool on)
    {
    }

    public void Show(string key, string title, string body, string? open) => _ = ShowAsync(key, title, body, open);

    async Task ShowAsync(string key, string title, string body, string? open)
    {
        // One at a time, so a notification replacing another knows the id the first was given.
        await _order.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!_retry.Open)
                return;
            if (_bus is null)
            {
                var bus = new DBusConnection(DBusAddress.Session ?? throw new InvalidOperationException("no session bus"));
                await bus.ConnectAsync().ConfigureAwait(false);
                _bus = bus;
                var clicked = new MatchRule { Type = MessageType.Signal, Interface = Service, Path = ObjectPath, Member = "ActionInvoked" };
                await bus.AddMatchAsync(clicked, (message, _) =>
                {
                    var reader = message.GetBodyReader();
                    return (Id: reader.ReadUInt32(), Action: reader.ReadString());
                }, (Notification<(uint Id, string Action)> signal) =>
                {
                    if (signal.HasValue && IsOurClick(signal.Value.Id, signal.Value.Action, out var opens))
                        bringForward(opens);
                }, emitOnCapturedContext: false, ObserverFlags.None, null).ConfigureAwait(false);
            }
            uint replaces;
            lock (_gate)
                replaces = _ids.GetValueOrDefault(key);
            var id = await _bus.CallMethodAsync(Notify(_bus, replaces, title, body), (message, _) => message.GetBodyReader().ReadUInt32(), null)
                .ConfigureAwait(false);
            lock (_gate)
            {
                _ids[key] = id;
                _opens[id] = open;
            }
        }
        catch (Exception e) when (e is DBusExceptionBase or IOException or InvalidOperationException)
        {
            _retry.Failed();
            // The connection may be what broke: the next try makes a new one.
            _bus?.Dispose();
            _bus = null;
            log.LogWarning("System notifications unavailable, tried again in {Minutes} min: {Error}", RetryGate.Wait.TotalMinutes, e.Message);
        }
        finally
        {
            _order.Release();
        }
    }

    public void Withdraw(string key) => _ = WithdrawAsync(key);

    /// <summary><c>CloseNotification(id)</c> for this run's notification with <paramref name="key"/>; nothing when there is none.</summary>
    async Task WithdrawAsync(string key)
    {
        await _order.WaitAsync().ConfigureAwait(false);
        try
        {
            uint id;
            lock (_gate)
            {
                if (_bus is null || !_ids.Remove(key, out id))
                    return;
                _opens.Remove(id);
            }
            await _bus.CallMethodAsync(Close(_bus, id)).ConfigureAwait(false);
        }
        catch (Exception e) when (e is DBusExceptionBase or IOException or InvalidOperationException)
        {
            // Already gone (closed by the person, expired) or no daemon: nothing to take back.
            log.LogDebug("Notification not withdrawn: {Error}", e.Message);
        }
        finally
        {
            _order.Release();
        }
    }

    /// <summary>
    /// A click on one of this run's notifications: the daemon signals every app's actions to all who
    /// listen, so only the default action on an id it gave this run counts; <paramref name="opens"/> is
    /// the terminal that notification named.
    /// </summary>
    bool IsOurClick(uint id, string action, out string? opens)
    {
        opens = null;
        if (action != DefaultAction)
            return false;
        lock (_gate)
            return _opens.TryGetValue(id, out opens);
    }

    /// <summary>
    /// <c>Notify(app_name, replaces_id, app_icon, summary, body, actions, hints, expire_timeout)</c>: the
    /// app's name, the default action (a click on it), no hints, and the daemon's own timeout.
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
        // Pairs of key and label: Xfce shows the default action's label as a button (the only way to it there).
        writer.WriteArray(new[] { DefaultAction, "Peguwire" });
        var hints = writer.WriteDictionaryStart();
        writer.WriteDictionaryEnd(hints);
        writer.WriteInt32(-1);
        return writer.CreateMessage();
    }

    /// <summary><c>CloseNotification(id)</c>: the daemon takes the notification down (and says <c>NotificationClosed</c>).</summary>
    static MessageBuffer Close(DBusConnection bus, uint id)
    {
        using var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: Service, path: ObjectPath, @interface: Service, member: "CloseNotification", signature: "u");
        writer.WriteUInt32(id);
        return writer.CreateMessage();
    }

    /// <summary>The body as plain text in the daemon's markup (most read a little HTML there): only &amp;, &lt; and &gt; escaped.</summary>
    internal static string Markup(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    public void Dispose() => _bus?.Dispose();
}
