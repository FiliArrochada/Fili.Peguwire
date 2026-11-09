using System.Text;
using Avalonia.Controls;
using Avalonia.Threading;

namespace M1.Window;

/// <summary>One candidate control, wired to a herdr attach stream instead of a local PTY.</summary>
interface IControlHost
{
    string Name { get; }
    Control View { get; }
    /// <summary>Called once the view is in the visual tree.</summary>
    Task StartAsync(HerdrSession session);
}

static class Hosts
{
    public static IControlHost Create(string name) => name switch
    {
        "iciclecreek" => new IciclecreekHost(),
        "devolutions" => new DevolutionsHost(),
        "royal" => new RoyalHost(),
        _ => throw new ArgumentException($"unknown control {name}; use iciclecreek, devolutions or royal"),
    };
}

// ---------------------------------------------------------------------------------------------
// Iciclecreek.Avalonia.Terminal (XTerm.NET): AttachConnection(IPtyConnection)
// ---------------------------------------------------------------------------------------------

sealed class IciclecreekHost : IControlHost
{
    readonly Iciclecreek.Terminal.TerminalControl _control = new() { FontFamily = "Cascadia Mono, Consolas", FontSize = 14 };
    public string Name => "Iciclecreek (XTerm.NET)";
    public Control View => _control;

    public Task StartAsync(HerdrSession session)
    {
        session.StartInputPump();
        _control.AttachConnection(new HerdrPtyConnection(session));
        return Task.CompletedTask;
    }

    /// <summary>The control's PTY seam. Kill never kills: a viewer only ever detaches.</summary>
    sealed class HerdrPtyConnection : Porta.Pty.IPtyConnection
    {
        readonly HerdrSession _session;

        public HerdrPtyConnection(HerdrSession session)
        {
            _session = session;
            ReaderStream = session.OutputStream();
            WriterStream = new InputStream(session);
            _ = session.Stream.Completion.ContinueWith(t =>
            {
                ExitCode = t.Result.ExitCode ?? 0;
                // PtyExitedEventArgs has only an internal constructor: a seam friction worth noting.
                var args = (Porta.Pty.PtyExitedEventArgs)Activator.CreateInstance(typeof(Porta.Pty.PtyExitedEventArgs),
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null, [ExitCode], null)!;
                ProcessExited?.Invoke(this, args);
            }, TaskScheduler.Default);
        }

        public Stream ReaderStream { get; }
        public Stream WriterStream { get; }
        public int Pid => -1;
        public int ExitCode { get; private set; }
        public event EventHandler<Porta.Pty.PtyExitedEventArgs>? ProcessExited;
        public bool WaitForExit(int milliseconds) => _session.Stream.Completion.Wait(milliseconds);
        public void Kill() { }
        public void Resize(int cols, int rows) => _session.Resize(cols, rows);
        public void Dispose() { }
    }
}

// ---------------------------------------------------------------------------------------------
// Devolutions.Terminal.Control: ConnectionFactory -> IRestartableTerminalConnection
// ---------------------------------------------------------------------------------------------

sealed class DevolutionsHost : IControlHost
{
    readonly Devolutions.Terminal.TermControl _control = new();
    public string Name => "Devolutions.Terminal.Control";
    public Control View => _control;

    public async Task StartAsync(HerdrSession session)
    {
        var connection = new HerdrConnection(session);
        _control.ConnectionFactory = _ => connection;
        var profile = new Devolutions.Terminal.Settings.ProfileSettings();
        var cell = Devolutions.Terminal.TermControl.MeasureCell(profile);
        var cols = Math.Max(20, (int)(_control.Bounds.Width / cell.Width));
        var rows = Math.Max(5, (int)(_control.Bounds.Height / cell.Height));
        await _control.StartAsync(profile, cols, rows);
    }

    sealed class HerdrConnection(HerdrSession session) : Devolutions.Terminal.Connection.IRestartableTerminalConnection
    {
        public event EventHandler<ReadOnlyMemory<byte>>? OutputReceived;
        public event EventHandler<int>? Exited;
        public event EventHandler<Exception>? Faulted;
        public event EventHandler<Devolutions.Terminal.Connection.TerminalExitInfo>? SessionExited;

        public bool IsRunning { get; private set; }
        public int Columns { get; private set; }
        public int Rows { get; private set; }
        public Devolutions.Terminal.Connection.TerminalConnectionCapabilities Capabilities => Devolutions.Terminal.Connection.TerminalConnectionCapabilities.Resize;
        public Devolutions.Terminal.Connection.TerminalConnectionState State { get; private set; }
        public Devolutions.Terminal.Connection.TerminalProcessMetadata? ProcessMetadata => null;
        public Devolutions.Terminal.Connection.TerminalExitInfo? LastExitInfo { get; private set; }

        public Task StartAsync(Devolutions.Terminal.Connection.TerminalLaunchOptions options, CancellationToken cancellationToken = default) =>
            StartAsync("", null, options.Columns, options.Rows, cancellationToken);

        // The command line is ignored: the program already runs in the core; this only attaches.
        public Task StartAsync(string commandLine, string? workingDirectory, int columns, int rows, CancellationToken cancellationToken = default)
        {
            (Columns, Rows, IsRunning, State) = (columns, rows, true, Devolutions.Terminal.Connection.TerminalConnectionState.Connected);
            session.StartInputPump();
            session.Resize(columns, rows);
            _ = session.PumpAsync(m => OutputReceived?.Invoke(this, m)).ContinueWith(t =>
            {
                IsRunning = false;
                State = Devolutions.Terminal.Connection.TerminalConnectionState.Closed;
                if (t.Exception is { } ex) Faulted?.Invoke(this, ex.GetBaseException());
                var code = session.Stream.Completion.IsCompletedSuccessfully ? session.Stream.Completion.Result.ExitCode ?? 0 : 0;
                LastExitInfo = new(null, code, Devolutions.Terminal.Connection.TerminalExitReason.ProcessExited, false, DateTimeOffset.Now);
                Exited?.Invoke(this, code);
                SessionExited?.Invoke(this, LastExitInfo);
            }, TaskScheduler.Default);
            return Task.CompletedTask;
        }

        public void Write(ReadOnlySpan<byte> data) => session.Send(data);
#if DEVOLUTIONS_INPUT_SOURCES
        // The patched control tells replies and focus apart from typing (see the clone's TermControlInputSourceTests).
        void Devolutions.Terminal.Connection.ITerminalConnection.WriteResponse(ReadOnlySpan<byte> data) => session.SendAutomatic(data);
        bool Devolutions.Terminal.Connection.ITerminalConnection.ReportFocus(bool focused) { session.Focus(focused); return true; }
#endif
        public void Write(string text) => session.Send(Encoding.UTF8.GetBytes(text));
        public ValueTask WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default) { session.Send(data.Span); return ValueTask.CompletedTask; }
        public void Resize(int columns, int rows) { (Columns, Rows) = (columns, rows); session.Resize(columns, rows); }
        public Task RestartAsync(Devolutions.Terminal.Connection.TerminalLaunchOptions? options = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CloseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;   // detach happens when the window closes
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

// ---------------------------------------------------------------------------------------------
// RoyalTerminal.Avalonia with the libghostty-vt backend: ITerminalTransport through a factory
// ---------------------------------------------------------------------------------------------

sealed class RoyalHost : IControlHost
{
    readonly RoyalTerminal.Avalonia.Controls.TerminalControl _control;
    HerdrSession? _session;
    public string Name => "RoyalTerminal (libghostty-vt)";
    public Control View => _control;

    public RoyalHost()
    {
        _control = new RoyalTerminal.Avalonia.Controls.TerminalControl(
            new RoyalTerminal.Terminal.Services.TerminalSessionService(),
            new RoyalTerminal.Avalonia.Services.DefaultTerminalInputAdapter(),
            new RoyalTerminal.Avalonia.Services.DefaultTerminalSelectionService(),
            new RoyalTerminal.Avalonia.Services.DefaultTerminalScrollService(),
            new RoyalTerminal.Terminal.DefaultVtProcessorFactory([new RoyalTerminal.Terminal.GhosttyVtProcessorProvider()]),
            new RoyalTerminal.Terminal.DefaultPtyFactory(),
            new RoyalTerminal.Terminal.Transport.Ssh.SshNet.NullSshCredentialProvider(),
            new RoyalTerminal.Terminal.Transport.Ssh.KnownHostsSshHostKeyValidator(),
            new RoyalTerminal.Terminal.CompositeTerminalTransportFactory([new Provider(() => _session!)]))
        {
            VtProcessorPreference = RoyalTerminal.Terminal.VtProcessorPreference.Native,
        };
    }

    public async Task StartAsync(HerdrSession session)
    {
        _session = session;
        await _control.StartSessionAsync(new Options(new(120, 40, 0, 0)));
    }

    sealed record Options(RoyalTerminal.Terminal.TerminalSessionDimensions Dimensions) : RoyalTerminal.Terminal.ITerminalTransportOptions
    {
        public string TransportId => "herdr";
    }

    sealed class Provider(Func<HerdrSession> session) : RoyalTerminal.Terminal.ITerminalTransportProvider
    {
        public string TransportId => "herdr";
        public bool CanHandle(RoyalTerminal.Terminal.ITerminalTransportOptions options) => options is Options;
        public RoyalTerminal.Terminal.ITerminalTransport Create() => new Transport(session());
    }

    sealed class Transport(HerdrSession session) : RoyalTerminal.Terminal.ITerminalTransport
    {
        public event Action<byte[], int>? DataReceived;
        public event Action<int>? ProcessExited;
        public bool IsRunning { get; private set; }

        public ValueTask StartAsync(RoyalTerminal.Terminal.ITerminalTransportOptions options, CancellationToken cancellationToken = default)
        {
            IsRunning = true;
            session.StartInputPump();
            session.Resize(options.Dimensions.Columns, options.Dimensions.Rows);
            _ = session.PumpAsync(m => { var copy = m.ToArray(); DataReceived?.Invoke(copy, copy.Length); }).ContinueWith(_ =>
            {
                IsRunning = false;
                var code = session.Stream.Completion.IsCompletedSuccessfully ? session.Stream.Completion.Result.ExitCode ?? 0 : 0;
                ProcessExited?.Invoke(code);
            }, TaskScheduler.Default);
            return ValueTask.CompletedTask;
        }

        public void SendInput(ReadOnlySpan<byte> utf8) => session.Send(utf8);
        public void Resize(RoyalTerminal.Terminal.TerminalSessionDimensions d) => session.Resize(d.Columns, d.Rows);
        public ValueTask StopAsync() { IsRunning = false; return ValueTask.CompletedTask; }   // detach only
        public void Dispose() { }
    }
}
