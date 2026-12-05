// Presents installed Windows voice choices and an independent offline preview in settings.
using System.Globalization;
using System.Reflection;

namespace ClipSpeak;

internal sealed partial class ConfigureForm
{
    private readonly ComboBox _voiceLanguageBox = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _readingVoiceBox = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _voicePreviewText = new();
    private readonly Button _voicePreviewButton = new() { Text = "Preview", Width = 100, Height = 32 };
    private readonly Button _resetLanguageVoice = new() { Text = "Use system default", AutoSize = true, Height = 32 };
    private readonly Dictionary<string, string> _voiceSelections = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<InstalledSpeechVoice> _availableReadingVoices = [];
    private string[] _readingLanguages = [];
    private bool _loadingVoiceChoices;
    private SpeechService? _voicePreview;

    private string SelectedReadingLanguage => _voiceLanguageBox.SelectedIndex > 0
        ? _readingLanguages[_voiceLanguageBox.SelectedIndex - 1] : string.Empty;

    private Control BuildVoiceSettings()
    {
        foreach (var choice in Settings.ReadAloudVoices) _voiceSelections[choice.Key] = choice.Value;
        _availableReadingVoices = InstalledSpeechVoices.GetAvailableVoices();
        _readingLanguages = _availableReadingVoices.Select(voice => voice.Language)
            .Concat(Settings.ReadAloudLanguage.Length > 0 ? [Settings.ReadAloudLanguage] : Array.Empty<string>())
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(LanguageDisplayName).ToArray();
        _voiceLanguageBox.Items.Add("Automatic (English / Hebrew)");
        foreach (var language in _readingLanguages) _voiceLanguageBox.Items.Add(LanguageDisplayName(language));
        _voiceLanguageBox.AccessibleName = "Reading language";
        _readingVoiceBox.AccessibleName = "Voice for selected language";
        _voicePreviewText.AccessibleName = "Voice preview text";
        _voiceLanguageBox.SelectedIndexChanged += (_, _) => LoadLanguageVoices();
        _readingVoiceBox.SelectedIndexChanged += (_, _) => SaveLanguageVoiceChoice();
        _resetLanguageVoice.Click += (_, _) => _readingVoiceBox.SelectedIndex = 0;
        _voicePreviewButton.Click += (_, _) => PreviewReadingVoice();
        var layout = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Width = 720, Margin = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddVoiceRow(layout, "Reading language", _voiceLanguageBox);
        AddVoiceRow(layout, "Voice", _readingVoiceBox);
        AddVoiceRow(layout, "Preview text", _voicePreviewText);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 0) };
        actions.Controls.AddRange([_voicePreviewButton, _resetLanguageVoice]);
        layout.Controls.Add(actions, 1, 3);
        var help = SettingsText("Each language remembers its voice. Automatic keeps English / Hebrew switching.\nSystem default removes the override. Voice changes apply to new readings after Save.", 9, false, true);
        help.Margin = new Padding(0, 10, 0, 0);
        layout.Controls.Add(help, 0, 4);
        layout.SetColumnSpan(help, 2);
        _voiceLanguageBox.SelectedIndex = Array.FindIndex(_readingLanguages, language => language.Equals(Settings.ReadAloudLanguage, StringComparison.OrdinalIgnoreCase)) + 1;
        LoadLanguageVoices();
        return layout;
    }

    private static void AddVoiceRow(TableLayoutPanel layout, string title, Control input)
    {
        var label = SettingsText(title, 10);
        label.Anchor = AnchorStyles.Left;
        label.Margin = new Padding(0, 8, 8, 8);
        input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        input.Margin = new Padding(0, 6, 0, 6);
        var row = layout.RowCount++;
        layout.Controls.Add(label, 0, row);
        layout.Controls.Add(input, 1, row);
    }

    private void LoadLanguageVoices()
    {
        _loadingVoiceChoices = true;
        try
        {
            var language = SelectedReadingLanguage;
            _readingVoiceBox.Items.Clear();
            _readingVoiceBox.Items.Add(new InstalledSpeechVoice(string.Empty, "System default (no override)", language));
            foreach (var voice in _availableReadingVoices.Where(voice => voice.Language.Equals(language, StringComparison.OrdinalIgnoreCase)).OrderBy(voice => voice.Name))
                _readingVoiceBox.Items.Add(voice);
            _readingVoiceBox.SelectedIndex = 0;
            if (_voiceSelections.TryGetValue(language, out var selectedId))
            {
                var index = _readingVoiceBox.Items.Cast<InstalledSpeechVoice>().ToList().FindIndex(voice => voice.Id == selectedId);
                if (index < 0)
                {
                    _readingVoiceBox.Items.Add(new InstalledSpeechVoice(selectedId, "Saved voice unavailable — reset or choose another", language));
                    index = _readingVoiceBox.Items.Count - 1;
                }
                _readingVoiceBox.SelectedIndex = index;
            }
            _readingVoiceBox.Enabled = language.Length > 0;
            _resetLanguageVoice.Enabled = language.Length > 0 && _voiceSelections.ContainsKey(language);
            _voicePreviewText.Text = PreviewSample(language);
        }
        finally { _loadingVoiceChoices = false; }
    }

    private void SaveLanguageVoiceChoice()
    {
        if (_loadingVoiceChoices || SelectedReadingLanguage.Length == 0) return;
        if (_readingVoiceBox.SelectedItem is not InstalledSpeechVoice selected) return;
        if (selected.Id.Length == 0) _voiceSelections.Remove(SelectedReadingLanguage);
        else _voiceSelections[SelectedReadingLanguage] = selected.Id;
        _resetLanguageVoice.Enabled = _voiceSelections.ContainsKey(SelectedReadingLanguage);
    }

    private void PreviewReadingVoice()
    {
        try
        {
            if (_voicePreview?.IsSpeaking == true) { _voicePreview.Stop(); return; }
            if (string.IsNullOrWhiteSpace(_voicePreviewText.Text)) return;
            if (_voicePreview is null)
            {
                _voicePreview = new SpeechService();
                _voicePreview.PlaybackChanged += () => _voicePreviewButton.Text = _voicePreview.IsSpeaking ? "Stop preview" : "Preview";
            }
            if (!_voicePreview.IsAvailable) throw new InvalidOperationException("Windows text-to-speech is unavailable.");
            _voicePreview.SetVoicePreferences(SelectedReadingLanguage, _voiceSelections);
            _voicePreview.SpeakAsync(_voicePreviewText.Text);
        }
        catch (Exception exception) when (exception is COMException or TargetInvocationException or InvalidOperationException)
        {
            _voicePreview?.Stop();
            MessageBox.Show(this, "This Windows voice could not be previewed. Choose another voice or use system default.", "Voice preview", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private static string LanguageDisplayName(string language)
    {
        try { return CultureInfo.GetCultureInfo(language).EnglishName; }
        catch (CultureNotFoundException) { return language; }
    }

    private static string PreviewSample(string language) => language.Split('-')[0] switch
    {
        "he" => "שלום, זוהי דוגמה לקול הקריאה שבחרת.",
        "fr" => "Bonjour, voici un aperçu de la voix de lecture.",
        "de" => "Hallo, dies ist eine Vorschau der ausgewählten Stimme.",
        "es" => "Hola, esta es una muestra de la voz seleccionada.",
        "ru" => "Здравствуйте, это пример выбранного голоса.",
        "ar" => "مرحباً، هذه معاينة للصوت المحدد.",
        "zh" => "你好，这是所选语音的预览。",
        _ => "Hello, this is a preview of your selected reading voice."
    };

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _voicePreview?.Dispose();
            _voicePreview = null;
        }
        base.Dispose(disposing);
    }
}
