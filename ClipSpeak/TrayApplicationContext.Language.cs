// Coordinates quick language changes through one validated, persisted selection.
namespace ClipSpeak;

internal sealed partial class TrayApplicationContext
{
    private bool _configurationOpen;

    private void SynchronizeDictationLanguage()
    {
        _dictationPill.SelectedDictationLanguage = _settings.DictationLanguage;
        _dictationPill.HebrewDictationAvailable = true;
        _dictationPill.LanguageSwitchingEnabled = !_configurationOpen && (!_dictating || _dictationPill.State == DictationPillState.Listening);
    }

    private void ToggleDictationLanguage() => ChangeDictationLanguage(
        _settings.DictationLanguage == DictationLanguage.Auto ? DictationLanguage.English :
        _settings.DictationLanguage == DictationLanguage.English ? DictationLanguage.Hebrew : DictationLanguage.Auto);

    private void ChangeDictationLanguage(DictationLanguage language)
    {
        if (_exiting || _configurationOpen) return;
        if (_dictating && _dictationPill.State != DictationPillState.Listening)
        {
            ShowBalloon("Dictation language", "Language selection is available while idle or listening.");
            return;
        }
        if (!Enum.IsDefined(language)) return;
        if (language == _settings.DictationLanguage) return;
        var previous = _settings.DictationLanguage;
        _settings.DictationLanguage = language;
        try { _settings.Save(); }
        catch (Exception)
        {
            _settings.DictationLanguage = previous;
            ShowBalloon("Could not save dictation language", "The previous language is still selected. Check access to the ClipSpeak settings folder.");
            return;
        }
        if (_dictating)
        {
            if (!_dictation.TryChangeLanguage(language, _settings.GetDictationBackend(language)))
            {
                _settings.DictationLanguage = previous;
                try { _settings.Save(); } catch { /* Keep the stop/finalization boundary authoritative if persistence fails. */ }
                ShowBalloon("Dictation language", "Recording has stopped. Choose the language for the next recording when dictation finishes.");
                return;
            }
            _dictationPill.TranscriptLanguage = language;
        }
        SynchronizeDictationLanguage();
        var name = language == DictationLanguage.Auto ? "Auto (English / Hebrew)" : language == DictationLanguage.Hebrew ? "Hebrew" : "English";
        ShowBalloon("Dictation language", $"{name} selected {(_dictating ? "for unfinalized speech" : "for the next recording")}.");
    }

    private void RegisterDictationLanguageHotkey(List<string> errors)
    {
        var shortcut = _settings.SwitchDictationLanguageHotkey;
        if (new[] { _settings.ReadHotkey, _settings.ReadSelectionHotkey, _settings.StopHotkey, _settings.DictationHotkey }.Contains(shortcut))
        {
            errors.Add("Switch dictation language: choose a different shortcut in Configure. Your existing shortcuts were preserved.");
            return;
        }
        if (!_hotkeys.Register(shortcut, ToggleDictationLanguage, true, out var error) && error is not null)
            errors.Add($"Switch dictation language: {error}");
    }
}
