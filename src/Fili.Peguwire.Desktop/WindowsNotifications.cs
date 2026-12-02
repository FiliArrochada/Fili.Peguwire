using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using Fili.Peguwire.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// Windows' toast notifications (docs/design/22 step 4), through WinRT called as COM, since this head
/// targets plain <c>net10.0</c> and has no WinRT projection. An unpackaged app needs an application
/// user model id the shell knows: Peguwire registers <see cref="AppId"/> under
/// <c>HKCU\Software\Classes\AppUserModelId</c> when it shows its first notification, so someone who
/// never turns them on gets no key. Windows keeps the person's own choices for it (Settings › System ›
/// Notifications) under that id. Called on the UI thread, which is STA. A failure is logged and tried
/// again only after <see cref="RetryGate.Wait"/>; it never stops the app. One answered is taken back from
/// the notification centre by its tag and group (<see cref="Withdraw"/>; proved by a spike, 2026-12-02).
/// <para>
/// A click brings the window forward and opens the terminal it names (<see cref="NotificationClick"/>):
/// the toast opens its <see cref="NotificationLink"/>, registered beside the id to start this program
/// plainly with the link, and a plain start of a running app tells it to come forward, passing the link
/// on, and exits (<c>SingleInstance</c>). A link, not
/// Windows' COM activation: it works from the banner and from the notification centre alike, with
/// the app open or closed, and needs no COM server. Tried live 2026-11-30.
/// </para>
/// </summary>
/// <summary>
/// What a click on a notification starts: this app's program when this run is the one-per-person app (a
/// plain start, which brings it forward); null for a run beside it (<c>--demo</c>, <c>--session</c>,
/// <c>--profile</c>, <c>--local</c>), whose notifications open nothing rather than the other app.
/// </summary>
public sealed record NotificationClick(string? Program);

[SupportedOSPlatform("windows")]
public sealed class WindowsNotifications(ILogger<WindowsNotifications> log, NotificationClick click) : ISystemNotifications
{
    /// <summary>The application user model id: frozen once published, as Windows files the person's notification settings under it.</summary>
    public const string AppId = "FiliArrochada.Peguwire";

    /// <summary>The link a click opens: only this app's own, under the person's classes, rewritten with the program's path on each run's first notification.</summary>
    public const string LinkScheme = NotificationLink.Scheme;

    static readonly Guid ManagerStaticsIid = new("50AC103F-D235-4598-BBEF-98FE4D1A3AD4");
    static readonly Guid XmlDocumentIoIid = new("6CD0E74E-EE65-4489-9EBF-CA43E87BA637");
    static readonly Guid XmlDocumentIid = new("F7F3A506-1E87-42D6-BCFB-B8C809FA5494");
    static readonly Guid ToastFactoryIid = new("04124B20-82C6-4229-B109-FD9ED4662B53");
    static readonly Guid Toast2Iid = new("9DFB9FD1-143A-490E-90BF-B9FBA7132DE7");
    static readonly Guid ManagerStatics2Iid = new("7AB93C52-0E48-4750-BA9D-1A4113981847");

    // Vtable slots after IInspectable's six: IToastNotificationManagerStatics.CreateToastNotifierWithId 7,
    // IXmlDocumentIO.LoadXml 6, IToastNotificationFactory.CreateToastNotification 6,
    // IToastNotifier.Show 6, IToastNotification2.put_Tag 6 and put_Group 8,
    // IToastNotificationManagerStatics2.get_History 6, IToastNotificationHistory.RemoveGroupedTagWithId 8.
    const int CreateNotifierWithIdSlot = 7, LoadXmlSlot = 6, CreateToastSlot = 6, ShowSlot = 6, PutTagSlot = 6, PutGroupSlot = 8,
        GetHistorySlot = 6, RemoveGroupedTagWithIdSlot = 8;

    /// <summary>The group every agent notification is shown in, and taken back from.</summary>
    const string Group = "agents";

    delegate int StringOutFn(IntPtr self, IntPtr text, out IntPtr result);
    delegate int StringFn(IntPtr self, IntPtr text);
    delegate int PointerOutFn(IntPtr self, IntPtr argument, out IntPtr result);
    delegate int PointerFn(IntPtr self, IntPtr argument);
    delegate int OutFn(IntPtr self, out IntPtr result);
    delegate int ThreeStringsFn(IntPtr self, IntPtr a, IntPtr b, IntPtr c);

    readonly RetryGate _retry = new();
    IntPtr _notifier;

    public bool OnByDefault => false;

    public bool CanKeepRunning => false;

    public void KeepRunning(bool on)
    {
    }

    public void Show(string key, string title, string body, string? open)
    {
        if (!_retry.Open)
            return;
        using var made = new Scope();
        try
        {
            if (_notifier == IntPtr.Zero)
                _notifier = CreateNotifier(click.Program);

            Check(RoActivateInstance(Text("Windows.Data.Xml.Dom.XmlDocument", made), out var xml), "XmlDocument");
            made.Com(xml);
            var io = Query(xml, XmlDocumentIoIid, made);
            Check(Slot<StringFn>(io, LoadXmlSlot)(io, Text(Xml(title, body, click.Program is null ? null : NotificationLink.For(open)), made)), "LoadXml");
            var document = Query(xml, XmlDocumentIid, made);

            var factory = Factory("Windows.UI.Notifications.ToastNotification", ToastFactoryIid, made);
            Check(Slot<PointerOutFn>(factory, CreateToastSlot)(factory, document, out var toast), "CreateToastNotification");
            made.Com(toast);
            // One per terminal: a newer notification about it replaces the last (tags hold 64 characters at most).
            if (Marshal.QueryInterface(toast, in Toast2Iid, out var toast2) >= 0)
            {
                made.Com(toast2);
                Slot<StringFn>(toast2, PutTagSlot)(toast2, Text(Tag(key), made));
                Slot<StringFn>(toast2, PutGroupSlot)(toast2, Text(Group, made));
            }
            Check(Slot<PointerFn>(_notifier, ShowSlot)(_notifier, toast), "Show");
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or UnauthorizedAccessException or IOException or SecurityException)
        {
            _retry.Failed();
            log.LogWarning("System notifications unavailable, tried again in {Minutes} min: {Error}", RetryGate.Wait.TotalMinutes, e.Message);
        }
    }

    /// <summary>
    /// Takes the notification for <paramref name="key"/> out of the notification centre:
    /// <c>ToastNotificationManager.History.Remove(tag, group, appId)</c>. Only once this run has shown one
    /// (before that the app's id may not be registered); nothing when it is already gone.
    /// </summary>
    public void Withdraw(string key)
    {
        if (_notifier == IntPtr.Zero)
            return;
        using var made = new Scope();
        try
        {
            var statics2 = Factory("Windows.UI.Notifications.ToastNotificationManager", ManagerStatics2Iid, made);
            Check(Slot<OutFn>(statics2, GetHistorySlot)(statics2, out var history), "get_History");
            made.Com(history);
            Check(Slot<ThreeStringsFn>(history, RemoveGroupedTagWithIdSlot)(history, Text(Tag(key), made), Text(Group, made), Text(AppId, made)), "RemoveGroupedTagWithId");
        }
        catch (Exception e) when (e is COMException or InvalidOperationException)
        {
            log.LogDebug("Notification not withdrawn: {Error}", e.Message);
        }
    }

    /// <summary>
    /// Registers the app's id (its name and icon in the notification) and, with <paramref name="program"/>,
    /// the link a click opens; makes its notifier.
    /// </summary>
    static IntPtr CreateNotifier(string? program)
    {
        using (var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\AppUserModelId\{AppId}"))
        {
            key.SetValue("DisplayName", "Peguwire");
            var icon = Path.Combine(AppContext.BaseDirectory, "fili-icon.ico");
            if (File.Exists(icon))
                key.SetValue("IconUri", icon);
        }
        if (program is not null)
            using (var link = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{LinkScheme}"))
            {
                link.SetValue("", "URL:Peguwire");
                link.SetValue("URL Protocol", "");
                using var command = link.CreateSubKey(@"shell\open\command");
                command.SetValue("", LinkCommand(program)); // a plain start, carrying the link to the running app
            }
        using var made = new Scope();
        var statics = Factory("Windows.UI.Notifications.ToastNotificationManager", ManagerStaticsIid, made);
        Check(Slot<StringOutFn>(statics, CreateNotifierWithIdSlot)(statics, Text(AppId, made), out var notifier), "CreateToastNotifierWithId");
        return notifier;
    }

    /// <summary>The toast's XML: the title and the body, each line of the body its own line; with <paramref name="launch"/>, the link a click opens.</summary>
    internal static string Xml(string title, string body, string? launch = null) =>
        (launch is null ? "<toast>" : $"<toast activationType=\"protocol\" launch=\"{SecurityElement.Escape(launch)}\">")
        + $"<visual><binding template=\"ToastGeneric\"><text>{SecurityElement.Escape(title)}</text><text>{SecurityElement.Escape(body)}</text></binding></visual></toast>";

    /// <summary>
    /// The link's command: the program, quoted, and the link it was opened with after
    /// <see cref="NotificationLink.OpenArgument"/>, which the program takes only when that is all its
    /// command line holds (<see cref="NotificationLink.FromArguments"/>): a link is anyone's to open.
    /// </summary>
    internal static string LinkCommand(string program) => $"\"{program}\" {NotificationLink.OpenArgument} \"%1\"";

    /// <summary>A tag Windows accepts (at most 64 characters) that stands for <paramref name="key"/>.</summary>
    internal static string Tag(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..32];

    static IntPtr Factory(string runtimeClass, Guid iid, Scope made)
    {
        Check(RoGetActivationFactory(Text(runtimeClass, made), in iid, out var factory), runtimeClass);
        made.Com(factory);
        return factory;
    }

    static IntPtr Query(IntPtr unknown, Guid iid, Scope made)
    {
        Check(Marshal.QueryInterface(unknown, in iid, out var result), "QueryInterface");
        made.Com(result);
        return result;
    }

    /// <summary>An HSTRING for <paramref name="text"/>, deleted with the scope.</summary>
    static IntPtr Text(string text, Scope made)
    {
        Check(WindowsCreateString(text, text.Length, out var h), "WindowsCreateString");
        made.String(h);
        return h;
    }

    /// <summary>What one call made: COM pointers released and strings deleted when it is done.</summary>
    sealed class Scope : IDisposable
    {
        readonly List<IntPtr> _com = [];
        readonly List<IntPtr> _strings = [];

        public void Com(IntPtr p) => _com.Add(p);

        public void String(IntPtr h) => _strings.Add(h);

        public void Dispose()
        {
            foreach (var p in _com)
                if (p != IntPtr.Zero)
                    Marshal.Release(p);
            foreach (var h in _strings)
                WindowsDeleteString(h);
        }
    }

    static T Slot<T>(IntPtr self, int slot) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(self), slot * IntPtr.Size));

    static void Check(int hr, string what)
    {
        if (hr < 0)
            throw new COMException($"{what} failed", hr);
    }

    // DllImport, not LibraryImport: that one needs unsafe code in the whole project.
    [DllImport("combase.dll")]
    static extern int RoGetActivationFactory(IntPtr runtimeClass, in Guid iid, out IntPtr factory);

    [DllImport("combase.dll")]
    static extern int RoActivateInstance(IntPtr runtimeClass, out IntPtr instance);

    [DllImport("combase.dll", CharSet = CharSet.Unicode)]
    static extern int WindowsCreateString(string text, int length, out IntPtr hstring);

    [DllImport("combase.dll")]
    static extern int WindowsDeleteString(IntPtr hstring);
}
