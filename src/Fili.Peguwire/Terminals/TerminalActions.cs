using System.Globalization;
using Fili.Peguwire.Templates;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Terminals;

/// <summary>
/// What the app asks the core to do to a terminal. Labels only change how clients show it; <see cref="EndAsync"/>
/// and <see cref="RemoveAsync"/> end a program or drop its record, and are reached only from a confirmation
/// dialog (ADR-0009). Failures come back as a message for the person, never as an exception.
/// </summary>
public interface ITerminalActions
{
    /// <summary>Sets labels (an empty value removes one).</summary>
    Task<string?> LabelAsync(string address, IReadOnlyDictionary<string, string> labels);

    /// <summary>
    /// Keeps a live terminal after its program is lost (<c>terminal.keep</c>): the core puts a shell in its
    /// place. An exit with a code, or an end, still closes it. Changes no program.
    /// </summary>
    Task<string?> KeepAsync(string address, bool keep);

    /// <summary>Ends the program (<c>terminal.kill</c>). Only after the person confirmed.</summary>
    Task<string?> EndAsync(string address);

    /// <summary>Removes a finished terminal's record (<c>terminal.rm</c>). Only after the person confirmed.</summary>
    Task<string?> RemoveAsync(string address);

    /// <summary>Starts a terminal; its address, or the reason it did not start.</summary>
    Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options);

    /// <summary>The core's templates; empty when it cannot say.</summary>
    Task<IReadOnlyList<TemplateInfo>> TemplatesAsync();

    /// <summary>The folder the core reads its templates from, on its own computer; or why it cannot be found.</summary>
    Task<(string? Folder, string? Error)> TemplateFolderAsync();

    /// <summary>A template's file, read for editing; or why it cannot be.</summary>
    Task<(TemplateDocument? Template, string? Error)> ReadTemplateAsync(string name);

    /// <summary>Writes a template's file (<c>&lt;name&gt;.md</c>, replacing one there); null when written.</summary>
    Task<string?> SaveTemplateAsync(TemplateDocument template);

    /// <summary>
    /// Types <paramref name="line"/> and presses Enter (<c>terminal.send</c>, once nobody has typed for a
    /// moment): a terminal started again runs the command its agent ran, in its shell.
    /// </summary>
    Task<string?> SendAsync(string address, string line);
}

/// <summary>Label helpers shared by the views.</summary>
public static class TerminalLabels
{
    /// <summary>Marks <paramref name="terminal"/> read up to its current turn.</summary>
    public static IReadOnlyDictionary<string, string> Seen(Terminal terminal) =>
        new Dictionary<string, string> { [TerminalDisplayRules.SeenLabel] = terminal.Turn.ToString(CultureInfo.InvariantCulture) };

    /// <summary>Pins or unpins (an empty value removes the label).</summary>
    public static IReadOnlyDictionary<string, string> Pinned(bool pinned) =>
        new Dictionary<string, string> { [TerminalDisplayRules.PinnedLabel] = pinned ? "1" : "" };
}

/// <summary><see cref="ITerminalActions"/> on the supervisor's current connection.</summary>
public sealed class CoreTerminalActions(ConnectionSupervisor supervisor, ILogger<CoreTerminalActions> logger) : ITerminalActions
{
    static string NotConnected => Tr.Core_NotConnected;

    public Task<string?> LabelAsync(string address, IReadOnlyDictionary<string, string> labels) =>
        Call(HerdrMethods.TerminalLabel, address, c => c.Terminals.LabelAsync(address, labels));

    public Task<string?> KeepAsync(string address, bool keep) =>
        Call(HerdrMethods.TerminalKeep, address, c => c.Terminals.KeepAsync(address, keep));

    public Task<string?> EndAsync(string address) =>
        Call(HerdrMethods.TerminalKill, address, c => c.Terminals.KillAsync(address));

    public Task<string?> RemoveAsync(string address) =>
        Call(HerdrMethods.TerminalRm, address, c => c.Terminals.RemoveAsync(address));

    public async Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options)
    {
        if (supervisor.Current is not { } core)
            return (null, NotConnected);
        try
        {
            var run = await core.Terminals.RunAsync(options).ConfigureAwait(false);
            logger.LogInformation("{Method} started {Terminal}", HerdrMethods.TerminalRun, run.Address);
            return (run.Address, null);
        }
        catch (HerdrException e)
        {
            logger.LogInformation("{Method} failed: {Kind}", HerdrMethods.TerminalRun, (e as HerdrRpcException)?.Kind ?? "connection");
            return (null, Describe(e));
        }
    }

    public Task<string?> SendAsync(string address, string line) =>
        Call(HerdrMethods.TerminalSend, address, c => c.Terminals.SendAsync(address, line)); // never the text: Call logs the method and address only

    public async Task<IReadOnlyList<TemplateInfo>> TemplatesAsync()
    {
        try
        {
            return supervisor.Current is { } core ? (await core.Templates.ListAsync().ConfigureAwait(false)).Templates : [];
        }
        catch (HerdrException e)
        {
            logger.LogDebug("{Method} failed: {Message}", HerdrMethods.TemplatesList, e.Message);
            return [];
        }
    }

    // ---- template files (CoreTemplateFiles): the folder is found once per connection ----

    /// <summary>The folder found on a connection; asked again on a new one (the computer may differ).</summary>
    (HerdrConnection Core, string Folder)? _folder;

    public async Task<(string? Folder, string? Error)> TemplateFolderAsync()
    {
        if (supervisor.Current is not { } core)
            return (null, NotConnected);
        if (_folder is { } known && known.Core == core)
            return (known.Folder, null);
        try
        {
            if (await CoreTemplateFiles.FindFolderAsync(core).ConfigureAwait(false) is not { } folder)
            {
                logger.LogInformation("{Method} found no templates folder", CoreTemplateFiles.MachineExec);
                return (null, Tr.Template_NoFolder);
            }
            _folder = (core, folder);
            return (folder, null);
        }
        catch (HerdrException e)
        {
            logger.LogInformation("{Method} failed: {Kind}", CoreTemplateFiles.MachineExec, (e as HerdrRpcException)?.Kind ?? "connection");
            return (null, Describe(e));
        }
    }

    public async Task<(TemplateDocument? Template, string? Error)> ReadTemplateAsync(string name)
    {
        var (folder, error) = await TemplateFolderAsync().ConfigureAwait(false);
        if (folder is null || supervisor.Current is not { } core)
            return (null, error ?? NotConnected);
        try
        {
            var text = await CoreTemplateFiles.ReadAsync(core, folder, name).ConfigureAwait(false);
            return TemplateDocument.Parse(text, name) is { } template ? (template, null) : (null, Tr.Template_NoFrontmatter);
        }
        catch (HerdrException e)
        {
            logger.LogInformation("{Method} failed: {Kind}", CoreTemplateFiles.FileRead, (e as HerdrRpcException)?.Kind ?? "connection");
            return (null, Describe(e));
        }
    }

    public async Task<string?> SaveTemplateAsync(TemplateDocument template)
    {
        var (folder, error) = await TemplateFolderAsync().ConfigureAwait(false);
        if (folder is null || supervisor.Current is not { } core)
            return error ?? NotConnected;
        try
        {
            await CoreTemplateFiles.WriteAsync(core, folder, template).ConfigureAwait(false);
            logger.LogInformation("{Method} wrote a template", CoreTemplateFiles.FileWrite); // never its name, path or text
            return null;
        }
        catch (HerdrException e)
        {
            logger.LogInformation("{Method} failed: {Kind}", CoreTemplateFiles.FileWrite, (e as HerdrRpcException)?.Kind ?? "connection");
            return Describe(e);
        }
    }

    async Task<string?> Call<T>(string method, string address, Func<HerdrConnection, Task<T>> call)
    {
        if (supervisor.Current is not { } core)
            return NotConnected;
        try
        {
            await call(core).ConfigureAwait(false);
            logger.LogInformation("{Method} {Terminal}", method, address); // never the parameters
            return null;
        }
        catch (HerdrException e)
        {
            logger.LogInformation("{Method} {Terminal} failed: {Kind}", method, address, (e as HerdrRpcException)?.Kind ?? "connection");
            return Describe(e);
        }
    }

    static string Describe(HerdrException e) =>
        e is HerdrRpcException { Hint: { Length: > 0 } hint } rpc ? $"{rpc.RpcMessage} ({hint})" : e is HerdrRpcException r ? r.RpcMessage : e.Message;
}
