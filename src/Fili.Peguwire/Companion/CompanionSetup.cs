using Fili.Peguwire.Common;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Proposals;
using Fili.Peguwire.Companion.Store;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Companion;

/// <summary>
/// Turns the companion on (16 § 3c): registered only by a head that runs it, the desktop always (D71) and the phone
/// and the page only in a companion build. Without it the app has no companion: no panel, no button, no chords.
/// </summary>
public sealed record CompanionOptions
{
    /// <summary>The store's folder, made user-only by the head (ADR-0026: local, not roaming); unused with <see cref="Medium"/>.</summary>
    public string StoreFolder { get; init; } = "";

    /// <summary>Where the store lives when not in a folder (the page's site storage); null: <see cref="StoreFolder"/>.</summary>
    public IStoreMedium? Medium { get; init; }

    /// <summary>Claude Code as a brain, once the head offers it (its self-test passed); null: BR5 only.</summary>
    public Func<IBrain?> Claude { get; init; } = () => null;

    /// <summary>Claude Code was found here (it can be self-tested, and offered once it passed).</summary>
    public Func<bool> ClaudeFound { get; init; } = () => false;

    /// <summary>A scripted brain for acceptance runs (debug builds, <c>--companion-script</c>); null: none.</summary>
    public IBrain? Scripted { get; init; }

    /// <summary>Runs Claude Code's self-test (one real turn); true when it passed. Null where there is none.</summary>
    public Func<CancellationToken, Task<bool>>? ClaudeSelfTest { get; init; }

    /// <summary>Makes a model-server brain (BR3) from an address and a model, null when refused; null where the head has none.</summary>
    public Func<string, string, IBrain?>? MakeServer { get; init; }

    /// <summary>
    /// Makes a keyed brain (BR2) from an address, a model and the person's key, null when refused (a key goes only
    /// over HTTPS, FR-29); null where the head has none. Offered only with a secret store to keep the key in (NFR-7).
    /// </summary>
    public Func<string, string, string, IBrain?>? MakeKeyed { get; init; }

    /// <summary>Where BR2's key is kept, when the head keeps it apart from its pairing keys; null: the app's own store.</summary>
    public ISecretStore? Secrets { get; init; }

    /// <summary>
    /// Makes BR6's setup from the companion's folder and its data (ADR-0032: the head's, which references the
    /// on-device project and carries the engine); null where the head runs none.
    /// </summary>
    public Func<string, ICompanionData, ILocalBrainSetup?>? MakeLocal { get; init; }
}

/// <summary>Builds the companion's pieces around one store and one path consent, shared by the runner and the panel.</summary>
public static class CompanionSetup
{
    /// <summary>
    /// The desktop's companion folder (ADR-0026, D76): <c>%LocalAppData%\Peguwire Companion</c> on Windows,
    /// <c>~/.local/share/Peguwire/companion</c> elsewhere. Local, never roaming, and never under the logs or the
    /// settings. The head makes it user-only before using it. Frozen once published.
    /// </summary>
    public static string DesktopRoot => DesktopRootIn(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), OperatingSystem.IsWindows());

    /// <summary>
    /// On Windows <c>Peguwire</c> in that folder is the install: the installer, run again over it, and the uninstaller
    /// delete all of it, so the person's notes are kept beside it, never in it.
    /// </summary>
    internal static string DesktopRootIn(string localData, bool windows) =>
        windows ? Path.Combine(localData, "Peguwire Companion") : Path.Combine(localData, "Peguwire", "companion");

    /// <summary>
    /// The phone's companion folder (ADR-0026, 09): <c>companion</c> in the app's no-backup folder, inside its sandbox
    /// and left out of backups and device transfer; never under the settings' folder, which a backup carries.
    /// </summary>
    public static string PhoneRoot(string noBackupFolder) => Path.Combine(noBackupFolder, "companion");

    public static CompanionViewModel Create(CompanionOptions options, MachineRegistry computers, IUiDispatcher ui, SettingsStore settings,
        ProposalBook book, ILogger log, ISecretStore? secrets = null)
    {
        var store = options.Medium is { } medium ? new CompanionStore(medium) : new CompanionStore(options.StoreFolder);
        var data = new AppCompanionData(computers, ui, settings.Folder, store);
        var paths = new PathConsent();
        var card = new CardRelay();
        CompanionViewModel? panel = null;
        var br5 = new Br5Brain(data, () => panel?.LastLooked ?? 0);
        var turns = new CompanionTurns(store, new CompanionTools(data, log, book), paths, card, book, br5) { Data = data };
        panel = new CompanionViewModel(turns, br5, options.Claude, store, paths, settings, ui, data)
        {
            ClaudeFound = options.ClaudeFound,
            ClaudeSelfTest = options.ClaudeSelfTest,
            Scripted = options.Scripted,
            MakeServer = options.MakeServer,
            Secrets = options.Secrets ?? secrets,
            MakeKeyed = options.MakeKeyed,
            Local = options.MakeLocal?.Invoke(store.Folder, data),
        };
        card.Target = panel;
        return panel;
    }

    /// <summary>The runner needs the card before the panel exists; the panel is the card.</summary>
    sealed class CardRelay : IConsentCard
    {
        public IConsentCard? Target { get; set; }

        public Task<CardAnswer> AskAsync(ConsentRequest request, CancellationToken cancel) =>
            Target?.AskAsync(request, cancel) ?? Task.FromResult(CardAnswer.Silent);
    }
}
