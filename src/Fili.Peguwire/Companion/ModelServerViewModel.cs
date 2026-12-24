using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Settings;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Companion;

/// <summary>
/// BR3: a model server the person runs, set by its address and model. The panel lists its brain and tells the
/// declaration (<paramref name="changed"/>, given the brain made, or null once removed); the server kept in settings
/// is made again at once.
/// </summary>
/// <param name="make">The head's factory (it references the model-brain project); null when the address is refused (FR-29).</param>
/// <param name="busy">A turn runs, which still holds the old server.</param>
public sealed partial class ModelServerViewModel : ObservableObject
{
    readonly Func<string, string, IBrain?> _make;
    readonly SettingsStore _settings;
    readonly Func<bool> _busy;
    readonly Action<string> _message;
    readonly Action<IBrain?> _changed;

    public ModelServerViewModel(Func<string, string, IBrain?> make, SettingsStore settings, Func<bool> busy, Action<string> message,
        Action<IBrain?> changed)
    {
        (_make, _settings, _busy, _message, _changed) = (make, settings, busy, message, changed);
        // A file edited by hand may leave a field out (the reader then gives null): such a server is not made.
        if (settings.Current.CompanionServer is { Address: { } address, Model: { } model })
        {
            (_address, _model) = (address, model);
            Brain = make(address, model);
        }
    }

    /// <summary>The server's brain, once made; null while none is set.</summary>
    public IBrain? Brain { get; private set; }

    [ObservableProperty] private string _address = "";
    [ObservableProperty] private string _model = "";

    /// <summary>
    /// The person sets (or, with a blank address, removes) the model server. A new address is a new destination:
    /// its path's consent is asked again (D28). Refused while a turn runs.
    /// </summary>
    [RelayCommand]
    public void Use()
    {
        if (_busy())
        {
            _message(Tr.Companion_Busy);
            return;
        }
        var (address, model) = ((Address ?? "").Trim(), (Model ?? "").Trim());
        IBrain? made = null;
        if (address.Length > 0 && (made = _make(address, model)) is null)
        {
            _message(Tr.Companion_ServerRefused);
            return;
        }
        (Brain as IDisposable)?.Dispose();
        Brain = made;
        _settings.Update(s => s with { CompanionServer = made is null ? null : new CompanionServer(address, model) });
        _changed(made);
        _message(made is null ? Tr.Companion_ServerRemoved : Tr.Companion_ServerSet);
    }
}
