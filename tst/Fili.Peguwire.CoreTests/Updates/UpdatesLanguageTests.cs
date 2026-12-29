using System.ComponentModel;
using System.Runtime.CompilerServices;
using Fili.Peguwire.Localization;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Updates;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The update button's words follow the language, and the localizer, which lives as long as the process, never keeps an
/// updates view model alive: tests build one per main view model and never dispose it, and whatever its events reach (a
/// main view, a window) would stay with it (<c>.guidelines/testing.md</c>, a handler on a process-wide object).
/// </summary>
[Collection(nameof(LanguageSwitch))]
public sealed class UpdatesLanguageTests : IDisposable
{
    readonly TempFolder _dir = new("peguwire-updates-language-");

    public void Dispose() => _dir.Dispose();

    UpdatesViewModel Make() =>
        new(new NoUpdateClient("none"), new SettingsStore(Path.Combine(_dir.Path, "settings.json")), new InlineDispatcher());

    [Fact]
    public void The_apply_words_are_said_again_when_the_language_changes_and_not_after_dispose()
    {
        var vm = Make();
        var said = new List<string?>();
        vm.PropertyChanged += (_, e) => said.Add(e.PropertyName);
        try
        {
            Localizer.Instance.SetLanguage("por");
            Assert.Contains(nameof(UpdatesViewModel.ApplyLabel), said);

            said.Clear();
            vm.Dispose();
            Localizer.Instance.SetLanguage("eng");
            Assert.Empty(said);
        }
        finally
        {
            Localizer.Instance.SetLanguage("eng");
        }
    }

    [Fact]
    public void One_never_disposed_is_not_kept_alive_by_the_localizer()
    {
        var gone = Abandoned();
        for (var i = 0; i < 3 && gone.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(gone.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    WeakReference Abandoned()
    {
        var vm = Make();
        vm.PropertyChanged += Ignore;
        return new WeakReference(vm);
    }

    static void Ignore(object? sender, PropertyChangedEventArgs e) { }
}
