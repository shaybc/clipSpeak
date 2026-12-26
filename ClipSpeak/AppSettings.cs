using System.Text.Json;

namespace ClipSpeak;

internal sealed class AppSettings
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    public HotkeyDefinition ReadHotkey { get; set; } = new(Keys.C, HotkeyModifiers.Control | HotkeyModifiers.Alt);
    public HotkeyDefinition ReadSelectionHotkey { get; set; } = new(Keys.R, HotkeyModifiers.Control | HotkeyModifiers.Alt);
    public HotkeyDefinition StopHotkey { get; set; } = new(Keys.S, HotkeyModifiers.Control | HotkeyModifiers.Alt);
    public HotkeyDefinition DictationHotkey { get; set; } = new(Keys.D, HotkeyModifiers.Control | HotkeyModifiers.Alt);
    public HotkeyDefinition SwitchDictationLanguageHotkey { get; set; } = new(Keys.L, HotkeyModifiers.Control | HotkeyModifiers.Alt);
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public bool ShowSelectedTextMouseMenu { get; set; } = true;
    public bool SuppressUrlReading { get; set; }
    public string ReadAloudLanguage { get; set; } = string.Empty;
    public Dictionary<string, string> ReadAloudVoices { get; set; } = new();
    public bool ShowReadAloudTextWindow { get; set; }
    public bool FollowReadAloudText { get; set; } = true;
    public bool AttachReadAloudTextToPill { get; set; }
    public int ReadAloudHighlightColorArgb { get; set; } = System.Drawing.Color.FromArgb(80, 80, 80).ToArgb();
    public bool SkipNonWordsWhenReading { get; set; }
    public bool IgnoreEmojisWhenReading { get; set; }
    public bool IgnoreSpecialCharactersWhenReading { get; set; }
    public bool PlayDictationStartSound { get; set; } = true;
    public bool PlayTranscriptReadySound { get; set; } = true;
    public bool SaveDictationAudioForTroubleshooting { get; set; }
    public SpeechRecognitionBackend DictationBackend { get; set; } = SpeechRecognitionBackend.WhisperCpp;
    public SpeechRecognitionBackend HebrewDictationBackend { get; set; } = SpeechRecognitionBackend.IvritAi;
    public DictationLanguage DictationLanguage { get; set; } = DictationLanguage.Auto;
    public System.Drawing.Point? DictationPillPosition { get; set; }
    public bool KeepDictationPillVisibleWhenIdle { get; set; }
    public DictationMode DictationMode { get; set; } = DictationMode.ClipboardAtEnd;

    /// <summary>Gets a language's saved engine, or multilingual Whisper for Auto; the original setting remains the English choice.</summary>
    public SpeechRecognitionBackend GetDictationBackend(DictationLanguage language) =>
        language == DictationLanguage.Auto ? SpeechRecognitionBackend.WhisperCpp :
        language == DictationLanguage.Hebrew ? HebrewDictationBackend : DictationBackend;

    public static string SettingsDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClipSpeak");

    public static string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return new AppSettings();
            }

            var json = File.ReadAllText(SettingsPath);
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(SettingsDirectory);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, SerializerOptions));
    }
}
