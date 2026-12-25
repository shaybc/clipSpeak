// Coordinates quick language changes through one validated, persisted selection.
namespace ClipSpeak;

internal sealed partial class TrayApplicationContext
{
    private bool _configurationOpen;

    private void SynchronizeDictationLanguage()
    {
        _dictationPill.SelectedDictationLanguage = _settings.DictationLanguage;
        _dictationPill.HebrewDictationAvailable = _settings.DictationBackend == SpeechRecognitionBackend.WhisperCpp;
        _dictationPill.LanguageSwitchingEnabled = !_dictating && !_configurationOpen;
    }

    private void ToggleDictationLanguage() => ChangeDictationLanguage(
        _settings.DictationLanguage == DictationLanguage.Hebrew ? DictationLanguage.English : DictationLanguage.Hebrew);

    private void ChangeDictationLanguage(DictationLanguage language)
    {
        if (_exiting || _configurationOpen) return;
        if (_dictating)
        {
            ShowBalloon("Dictation language", "Finish the current dictation session before switching languages.");
            return;
        }
        if (!Enum.IsDefined(language)) return;
        if (language == DictationLanguage.Hebrew && _settings.DictationBackend != SpeechRecognitionBackend.WhisperCpp)
        {
            ShowBalloon("Hebrew dictation", "Choose Whisper.cpp in Configure to use Hebrew dictation.");
            return;
        }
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
        SynchronizeDictationLanguage();
        ShowBalloon("Dictation language", language == DictationLanguage.Hebrew ? "Hebrew selected for the next recording." : "English selected for the next recording.");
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
