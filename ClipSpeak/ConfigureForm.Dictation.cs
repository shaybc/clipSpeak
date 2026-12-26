// Keeps independent engine selections while switching the settings language selector.
namespace ClipSpeak;

internal sealed partial class ConfigureForm
{
    private bool _updatingDictationEngines;

    private void InitializeDictationEngines()
    {
        UpdateDictationEngines();
        _dictationLanguageBox.SelectedIndexChanged += (_, _) => UpdateDictationEngines();
        _dictationBackendBox.SelectedIndexChanged += (_, _) =>
        {
            if (_updatingDictationEngines || _dictationBackendBox.SelectedIndex < 0 || _dictationLanguageBox.SelectedIndex == 2) return;
            var backend = (SpeechRecognitionBackend)_dictationBackendBox.SelectedIndex;
            if (_dictationLanguageBox.SelectedIndex == 1) Settings.HebrewDictationBackend = backend;
            else Settings.DictationBackend = backend;
        };
    }

    private void UpdateDictationEngines()
    {
        _updatingDictationEngines = true;
        try
        {
            var language = (DictationLanguage)_dictationLanguageBox.SelectedIndex;
            _dictationBackendBox.Items.Clear();
            _dictationBackendBox.Items.AddRange(["Windows speech recognition", "Whisper.cpp (English / Hebrew, CPU)"]);
            if (language == DictationLanguage.Hebrew) _dictationBackendBox.Items.Add("ivrit.ai Hebrew (large-v3-turbo q8_0, CPU)");
            var index = (int)Settings.GetDictationBackend(language);
            _dictationBackendBox.SelectedIndex = index >= 0 && index < _dictationBackendBox.Items.Count ? index : -1;
            _dictationBackendBox.Enabled = language != DictationLanguage.Auto;
        }
        finally { _updatingDictationEngines = false; }
    }
}
