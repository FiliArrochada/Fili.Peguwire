using Android.App;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;
using Fili.Peguwire.Pairing;
using Fili.Peguwire.Transport;
using Fili.Peguwire.Transport.Ssh;
using Fili.Peguwire.Transport.Relay;
using Fili.Peguwire.Transport.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Android;

/// <summary>
/// The Android composition root: builds the services and hands them to the shared <see cref="App"/>
/// before Avalonia creates it. A phone reaches a core through the computer it is paired with
/// (<see cref="ComputerPairing"/>), by the transport its code names (SSH); its key is kept by the Android Keystore.
/// </summary>
#if PEGUWIRE_LOCAL_ENGINE
// BR6's engine is started from the native library folder, which holds files only when the installer unpacks them.
[Application(ExtractNativeLibs = true)]
#else
[Application]
#endif
public sealed class MainApplication(IntPtr handle, JniHandleOwnership ownership) : AvaloniaAndroidApplication<App>(handle, ownership)
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        var secrets = Path.Combine(FilesDir!.AbsolutePath, "secrets");
        // Settings › Motion's "As the system says": Android's animator scale, 0 when animations are removed.
        Common.PlatformDefaults.HeadAllowsMotion = () => Common.PlatformDefaults.AnimatorMotion(
            global::Android.Provider.Settings.Global.GetFloat(ContentResolver, global::Android.Provider.Settings.Global.AnimatorDurationScale, 1f));
        // On screen or not, from Android itself: the alerts while out of sight go by it.
        var visibility = new AndroidAppVisibility();
        RegisterActivityLifecycleCallbacks(visibility);
        // The always-on log, as the desktop's (AppLog, RunLog): small unless the person asks for a detailed one,
        // in the no-backup folder (inside the sandbox, out of backups); Copy diagnostics in Settings reads its end.
        var runLog = Common.AppLog.Start(DateTime.Now, Environment.ProcessId, Path.Combine(NoBackupFilesDir!.AbsolutePath, "logs"));
        var run = runLog is null ? null : new Common.RunLog(runLog, detailed: false);
        var services = PeguwireServices.BuildSingleView(unavailable: null, platform: s =>
        {
            if (run is not null)
            {
                s.AddLogging(b => b.SetMinimumLevel(LogLevel.Debug).AddProvider(new Common.FileLoggerProvider(run.File, maxBytes: Common.AppLog.MaxFileBytes, run: run)));
                s.AddSingleton(run);
            }
            s.AddSingleton<ISecretStore>(new KeystoreSecretStore(secrets));
            s.AddSingleton<IPairingTransport, SshTransport>();
            s.AddSingleton<IPairingTransport, WebTransport>();
            s.AddSingleton<IPairingTransport, RelayTransport>();
            s.AddSingleton<ComputerPairing>();
            s.AddSingleton<IComputerPairing>(p => p.GetRequiredService<ComputerPairing>());
            s.AddSingleton<Common.ISoftKeyboard, AndroidSoftKeyboard>();
            // Agents that need you, usage limits that reset: on unless turned off (docs/design/22 step 4, D15).
            s.AddSingleton<Common.ISystemNotifications>(p => new AndroidNotifications(this, p.GetRequiredService<ILogger<AndroidNotifications>>()));
            s.AddSingleton<Common.IAppVisibility>(visibility);
            // Updates from the release feed, installed by Android's installer at the person's request.
            s.AddSingleton<Updates.IUpdateClient>(p => new ApkUpdateClient(this, p.GetRequiredService<ILogger<ApkUpdateClient>>()));
#if PEGUWIRE_COMPANION
            // The companion, in a development build made with -p:PeguwireCompanion=true (design 29 phase 6): BR5, and BR2
            // once the person gives a provider and their key. Its store in the app's no-backup folder, inside the sandbox
            // and out of backups and device transfer; BR2's key beside it, sealed by a Keystore key of its own that
            // opens only while the phone is unlocked (Android 9 and later).
            var companion = Companion.CompanionSetup.PhoneRoot(NoBackupFilesDir!.AbsolutePath);
            s.AddSingleton(new Companion.CompanionOptions
            {
                StoreFolder = companion,
                Secrets = new KeystoreSecretStore(Path.Combine(companion, "keys"), "peguwire-companion", unlockedOnly: true),
                MakeKeyed = (address, model, key) => Companion.Brain.OpenAi.ModelBrain.Make(Companion.Brains.BrainKinds.Keyed, address, model, key),
                // BR6: a model on this phone (ADR-0032), its engine a child process on a socket in the companion's folder;
                // offered only on a phone with 8 GB or more (D60), in a build that carries the engine.
                MakeLocal = (folder, data) => LocalBrain(folder, data),
            });
            // Its voice: the phone's own text-to-speech and on-device recogniser, local only (07).
            s.AddSingleton<Common.ISpeechOut>(p => new AndroidSpeechOut(this, p.GetRequiredService<ILogger<AndroidSpeechOut>>()));
            s.AddSingleton<Common.ISpeechIn>(p =>
            {
                var input = new AndroidSpeechIn(this, p.GetRequiredService<ILogger<AndroidSpeechIn>>());
                input.Prepare(["en", "pt-PT", "es", "fr"]);
                return input;
            });
#endif
        });
        // Detailed as Settings last said (Save changes it at once, MainViewModel).
        if (run is not null)
            run.Detailed = services.GetRequiredService<Settings.SettingsStore>().Current.DetailedLog == true;
        // Before the first view: the carrier is set, and a paired phone starts connecting.
        services.GetRequiredService<ComputerPairing>().StartIfPaired();
        return base.CustomizeAppBuilder(builder).ConfigurePeguwire(services);
    }

#if PEGUWIRE_COMPANION
    /// <summary>BR6's setup: the engine the APK carries, if any, and the phone's memory as Android reports it.</summary>
    Companion.Brain.Local.LocalBrainSetup? LocalBrain(string folder, Companion.Tools.ICompanionData data)
    {
        var local = Path.Combine(folder, "local");
        Directory.CreateDirectory(local);
        var memory = new ActivityManager.MemoryInfo();
        ((ActivityManager)GetSystemService(ActivityService)!).GetMemoryInfo(memory);
        Companion.Brain.Local.ProcessEngine? engine = null;
#if PEGUWIRE_LOCAL_ENGINE
        var executable = Path.Combine(ApplicationInfo!.NativeLibraryDir!, "libllama-server.so");
        if (File.Exists(executable))
            engine = new Companion.Brain.Local.ProcessEngine(new Companion.Brain.Local.EngineOptions { Executable = executable, Folder = local });
#endif
        return new Companion.Brain.Local.LocalBrainSetup(folder, engine, memory.TotalMem, data);
    }
#endif
}
