using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Companion;

/// <summary>
/// BR2: a provider reached with the person's own key. The key goes only to the secret store (NFR-7), never to
/// settings, and is never shown again. The panel lists its brain and tells the declaration (<paramref name="changed"/>,
/// given the brain made, or null once removed); the provider kept in settings is made again at once with the key read
/// back from the store.
/// </summary>
/// <param name="make">The head's factory (it references the model-brain project); null when refused (FR-29).</param>
/// <param name="busy">A turn runs, which still holds the old provider.</param>
public sealed partial class KeyedProviderViewModel : ObservableObject
{
    /// <summary>The secret store's id for BR2's key (frozen once published: a key saved under it is read back by it).</summary>
    public const string KeyId = "companion-br2";

    readonly Func<string, string, string, IBrain?> _make;
    readonly ISecretStore _secrets;
    readonly SettingsStore _settings;
    readonly Func<bool> _busy;
    readonly Action<string> _message;
    readonly Action<IBrain?> _changed;

    public KeyedProviderViewModel(Func<string, string, string, IBrain?> make, ISecretStore secrets, SettingsStore settings, Func<bool> busy,
        Action<string> message, Action<IBrain?> changed)
    {
        (_make, _secrets, _settings, _busy, _message, _changed) = (make, secrets, settings, busy, message, changed);
        if (settings.Current.CompanionKeyed is { Address: { } address, Model: { } model })
        {
            (_address, _model) = (address, model);
            if (ReadKey() is { } key)
                Brain = make(address, model, key);
            _keySaved = Brain is not null;
        }
    }

    /// <summary>The provider's brain, once made; null while none is set.</summary>
    public IBrain? Brain { get; private set; }

    [ObservableProperty] private string _address = "";
    [ObservableProperty] private string _model = "";

    /// <summary>The key as typed; emptied once used, and never filled from the store.</summary>
    [ObservableProperty] private string _key = "";

    /// <summary>A key is kept for the provider: a blank key field keeps it.</summary>
    [ObservableProperty] private bool _keySaved;

    string? ReadKey()
    {
        try
        {
            return _secrets.Load(KeyId) is { Length: > 0 } key ? key : null;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return null; // a store that cannot be read gave no key: the person enters it again
        }
    }

    /// <summary>
    /// The person sets (or, with a blank address, removes) their provider. The key is written once the brain was made
    /// (a refused address keeps nothing); a blank key keeps the one saved. Removing deletes the key. A new address is a
    /// new destination: its consent is asked again (D28). Refused while a turn runs.
    /// </summary>
    [RelayCommand]
    public void Use()
    {
        if (_busy())
        {
            _message(Tr.Companion_Busy);
            return;
        }
        var (address, model, typed) = ((Address ?? "").Trim(), (Model ?? "").Trim(), (Key ?? "").Trim());
        IBrain? made = null;
        if (address.Length > 0)
        {
            var key = typed.Length > 0 ? typed : ReadKey();
            if (key is null || model.Length == 0)
            {
                _message(Tr.Companion_KeyedIncomplete);
                return;
            }
            if ((made = _make(address, model, key)) is null)
            {
                _message(Tr.Companion_KeyedRefused);
                return;
            }
            try
            {
                if (typed.Length > 0)
                    _secrets.Save(KeyId, typed);
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                (made as IDisposable)?.Dispose();
                _message(Tr.Companion_KeyNotKept);
                return;
            }
        }
        else
        {
            try
            {
                _secrets.Delete(KeyId);
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // nothing kept to delete, or a store that refuses: the settings below still forget the provider
            }
        }
        Key = "";
        (Brain as IDisposable)?.Dispose();
        Brain = made;
        KeySaved = made is not null;
        _settings.Update(s => s with { CompanionKeyed = made is null ? null : new CompanionServer(address, model) });
        _changed(made);
        _message(made is null ? Tr.Companion_KeyedRemoved : Tr.Companion_KeyedSet);
    }
}
