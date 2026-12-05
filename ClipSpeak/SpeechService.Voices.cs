// Resolves per-language voice preferences for readings and independent settings previews.
using System.Globalization;
using System.Reflection;

namespace ClipSpeak;

internal sealed partial class SpeechService
{
    private string _preferredReadingLanguage = string.Empty;
    private string _readingLanguage = string.Empty;
    private Dictionary<string, string> _preferredVoices = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _readingVoices = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, object> _openedVoices = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<InstalledSpeechVoice>? _installedVoices;
    private string? _defaultLanguage;

    /// <summary>Sets saved voice choices without restarting or interrupting active speech.</summary>
    public void SetVoicePreferences(string language, IReadOnlyDictionary<string, string> voices)
    {
        _preferredReadingLanguage = language ?? string.Empty;
        _preferredVoices = new Dictionary<string, string>(voices, StringComparer.OrdinalIgnoreCase);
    }

    private object? GetReadingVoice(bool isHebrew)
    {
        var language = _readingLanguage.Length > 0 ? _readingLanguage : isHebrew ? "he-IL" : GetDefaultVoiceLanguage();
        _installedVoices ??= InstalledSpeechVoices.GetAvailableVoices();
        if (_readingVoices.TryGetValue(language, out var selectedId)
            && _installedVoices.Any(voice => voice.Id == selectedId && voice.Language.Equals(language, StringComparison.OrdinalIgnoreCase)))
        {
            var selected = OpenReadingVoice(selectedId);
            if (selected is not null) return selected;
        }
        if (_readingLanguage.Length == 0) return isHebrew ? _hebrewVoice ?? _defaultVoice : _defaultVoice;
        if (language.Equals(GetDefaultVoiceLanguage(), StringComparison.OrdinalIgnoreCase)) return _defaultVoice;
        if (language.StartsWith("he", StringComparison.OrdinalIgnoreCase) && _hebrewVoice is not null) return _hebrewVoice;
        foreach (var voice in _installedVoices.Where(voice => voice.Language.Equals(language, StringComparison.OrdinalIgnoreCase)))
        {
            var token = OpenReadingVoice(voice.Id);
            if (token is not null) return token;
        }
        return _defaultVoice;
    }

    private object? OpenReadingVoice(string id)
    {
        if (_openedVoices.TryGetValue(id, out var token)) return token;
        token = InstalledSpeechVoices.OpenVoice(id);
        if (token is not null) _openedVoices.Add(id, token);
        return token;
    }

    private string GetDefaultVoiceLanguage()
    {
        if (_defaultLanguage is not null) return _defaultLanguage;
        try
        {
            var value = (string?)_defaultVoice?.GetType().InvokeMember("GetAttribute", BindingFlags.InvokeMethod, null, _defaultVoice, new object[] { "Language" });
            if (int.TryParse(value?.Split(';')[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var id))
                return _defaultLanguage = CultureInfo.GetCultureInfo(id).Name;
        }
        catch (Exception ex) when (ex is TargetInvocationException or COMException or CultureNotFoundException) { }
        return _defaultLanguage = CultureInfo.CurrentUICulture.Name;
    }

    private void DisposeReadingVoices()
    {
        foreach (var token in _openedVoices.Values) Marshal.FinalReleaseComObject(token);
        _openedVoices.Clear();
    }
}
