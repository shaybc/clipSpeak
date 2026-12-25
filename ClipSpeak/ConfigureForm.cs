namespace ClipSpeak;

internal sealed partial class ConfigureForm : Form
{
    private readonly ComboBox _themeBox;
    private readonly HotkeyBox _readHotkeyBox;
    private readonly HotkeyBox _readSelectionHotkeyBox;
    private readonly HotkeyBox _stopHotkeyBox;
    private readonly HotkeyBox _dictationHotkeyBox;
    private readonly HotkeyBox _switchDictationLanguageHotkeyBox;
    private readonly CheckBox _showSelectedTextMouseMenuCheckBox;
    private readonly CheckBox _suppressUrlReadingCheckBox;
    private readonly CheckBox _skipNonWordsCheckBox;
    private readonly CheckBox _ignoreEmojisCheckBox;
    private readonly CheckBox _ignoreSpecialCharactersCheckBox;
    private readonly CheckBox _showReadAloudTextCheckBox;
    private readonly CheckBox _attachReadAloudTextCheckBox;
    private readonly Panel _highlightColorPreview;
    private readonly CheckBox _saveDictationAudioCheckBox;
    private readonly ComboBox _dictationBackendBox;
    private readonly ComboBox _dictationLanguageBox;
    private readonly CheckBox _keepPillVisibleCheckBox;
    private readonly ComboBox _dictationModeBox;
    private readonly CheckBox _dictationStartSoundCheckBox;
    private readonly CheckBox _transcriptReadySoundCheckBox;

    public AppSettings Settings { get; private set; }

    public ConfigureForm(AppSettings currentSettings)
    {
        Settings = new AppSettings
        {
            Theme = currentSettings.Theme,
            ReadHotkey = currentSettings.ReadHotkey,
            ReadSelectionHotkey = currentSettings.ReadSelectionHotkey,
            StopHotkey = currentSettings.StopHotkey,
            DictationHotkey = currentSettings.DictationHotkey,
            SwitchDictationLanguageHotkey = currentSettings.SwitchDictationLanguageHotkey,
            ShowSelectedTextMouseMenu = currentSettings.ShowSelectedTextMouseMenu,
            SuppressUrlReading = currentSettings.SuppressUrlReading,
            ReadAloudLanguage = currentSettings.ReadAloudLanguage,
            ReadAloudVoices = new Dictionary<string, string>(currentSettings.ReadAloudVoices ?? new()),
            ShowReadAloudTextWindow = currentSettings.ShowReadAloudTextWindow,
            FollowReadAloudText = currentSettings.FollowReadAloudText,
            AttachReadAloudTextToPill = currentSettings.AttachReadAloudTextToPill,
            ReadAloudHighlightColorArgb = currentSettings.ReadAloudHighlightColorArgb,
            SkipNonWordsWhenReading = currentSettings.SkipNonWordsWhenReading,
            IgnoreEmojisWhenReading = currentSettings.IgnoreEmojisWhenReading,
            IgnoreSpecialCharactersWhenReading = currentSettings.IgnoreSpecialCharactersWhenReading,
            PlayDictationStartSound = currentSettings.PlayDictationStartSound,
            PlayTranscriptReadySound = currentSettings.PlayTranscriptReadySound,
            SaveDictationAudioForTroubleshooting = currentSettings.SaveDictationAudioForTroubleshooting,
            DictationBackend = currentSettings.DictationBackend,
            DictationLanguage = currentSettings.DictationLanguage,
            DictationPillPosition = currentSettings.DictationPillPosition,
            KeepDictationPillVisibleWhenIdle = currentSettings.KeepDictationPillVisibleWhenIdle,
            DictationMode = currentSettings.DictationMode
        };

        Text = "ClipSpeak Settings";
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(1180, 760);
        MinimumSize = new Size(1080, 680);

        _readHotkeyBox = new HotkeyBox { Hotkey = Settings.ReadHotkey };
        _readSelectionHotkeyBox = new HotkeyBox { Hotkey = Settings.ReadSelectionHotkey };
        _stopHotkeyBox = new HotkeyBox { Hotkey = Settings.StopHotkey };
        _dictationHotkeyBox = new HotkeyBox { Hotkey = Settings.DictationHotkey };
        _switchDictationLanguageHotkeyBox = new HotkeyBox { Hotkey = Settings.SwitchDictationLanguageHotkey };
        _themeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        _themeBox.Items.AddRange(["Dark", "Light"]);
        _themeBox.SelectedIndex = Settings.Theme == AppTheme.Light ? 1 : 0;
        _themeBox.SelectedIndexChanged += (_, _) => ApplySettingsTheme();
        _showSelectedTextMouseMenuCheckBox = SettingCheckBox("Show ClipSpeak menu on Ctrl + Right Click", Settings.ShowSelectedTextMouseMenu);
        _suppressUrlReadingCheckBox = SettingCheckBox("Don't read URLs aloud", Settings.SuppressUrlReading);
        _ignoreEmojisCheckBox = SettingCheckBox("Ignore emojis", Settings.IgnoreEmojisWhenReading);
        _ignoreSpecialCharactersCheckBox = SettingCheckBox("Ignore special characters (e.g. #, *, @)", Settings.IgnoreSpecialCharactersWhenReading);
        _skipNonWordsCheckBox = SettingCheckBox("Skip hashes and encoded / non-word strings", Settings.SkipNonWordsWhenReading);
        _showReadAloudTextCheckBox = SettingCheckBox("Show read-aloud text window", Settings.ShowReadAloudTextWindow);
        _attachReadAloudTextCheckBox = SettingCheckBox("Keep read-aloud text below the pill", Settings.AttachReadAloudTextToPill);
        _keepPillVisibleCheckBox = SettingCheckBox("Keep floating pill visible when idle", Settings.KeepDictationPillVisibleWhenIdle);
        _saveDictationAudioCheckBox = SettingCheckBox("Save dictation audio for troubleshooting", Settings.SaveDictationAudioForTroubleshooting);
        _dictationStartSoundCheckBox = SettingCheckBox("Play sound when dictation starts", Settings.PlayDictationStartSound);
        _transcriptReadySoundCheckBox = SettingCheckBox("Play sound when transcript is ready to paste", Settings.PlayTranscriptReadySound);
        _highlightColorPreview = new Panel
        {
            BackColor = Color.FromArgb(Settings.ReadAloudHighlightColorArgb),
            Name = "HighlightColorPreview", BorderStyle = BorderStyle.FixedSingle,
            Size = new Size(32, 32), AccessibleName = "Read-aloud highlight color"
        };
        var highlightColorButton = new Button { Text = "Choose color...", AutoSize = true };
        highlightColorButton.Click += (_, _) => SelectHighlightColor();
        _dictationBackendBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        _dictationBackendBox.Items.AddRange(["Windows speech recognition", "Whisper.cpp (English / Hebrew, CPU)"]);
        _dictationBackendBox.SelectedIndex = Settings.DictationBackend == SpeechRecognitionBackend.WhisperCpp ? 1 : 0;
        _dictationLanguageBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Dictation language" };
        _dictationLanguageBox.Items.AddRange(["English", "Hebrew"]);
        _dictationLanguageBox.SelectedIndex = Settings.DictationLanguage == DictationLanguage.Hebrew ? 1 : 0;
        _dictationModeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        _dictationModeBox.Items.AddRange([
            "Clipboard at end", "Live pill preview + clipboard at end",
            "Focused application at end", "Live finalized chunks into focused app"
        ]);
        _dictationModeBox.SelectedIndex = Math.Clamp((int)Settings.DictationMode, 0, 3);
        var saveButton = new Button { Text = "Save changes", DialogResult = DialogResult.OK, Name = "SaveSettingsButton" };
        saveButton.Click += (_, _) => SaveSettings();
        var cancelButton = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
        AcceptButton = saveButton;
        CancelButton = cancelButton;
        BuildSettingsLayout(saveButton, cancelButton, highlightColorButton);
        ApplySettingsTheme();
    }

    private AppTheme SelectedTheme => _themeBox.SelectedIndex == 1 ? AppTheme.Light : AppTheme.Dark;

    private void SelectHighlightColor()
    {
        using var dialog = new ColorDialog { Color = _highlightColorPreview.BackColor, FullOpen = true };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _highlightColorPreview.BackColor = dialog.Color;
            UpdateAppearancePreview();
        }
    }

    private void SaveSettings()
    {
        if (_dictationLanguageBox.SelectedIndex == 1 && _dictationBackendBox.SelectedIndex != 1)
        {
            SelectSettingsPage("Dictation");
            MessageBox.Show(this, "Hebrew dictation requires Whisper.cpp. Choose Whisper.cpp or select English.", "ClipSpeak", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        var hotkeys = new[]
        {
            _readHotkeyBox.Hotkey,
            _readSelectionHotkeyBox.Hotkey,
            _stopHotkeyBox.Hotkey,
            _dictationHotkeyBox.Hotkey,
            _switchDictationLanguageHotkeyBox.Hotkey
        };

        if (hotkeys.Any(hotkey => !hotkey.IsValid))
        {
            SelectSettingsPage("Shortcuts");
            MessageBox.Show(this, "All hotkeys need a modifier and a key.", "ClipSpeak", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        if (hotkeys.Distinct().Count() != hotkeys.Length)
        {
            SelectSettingsPage("Shortcuts");
            MessageBox.Show(this, "Choose different hotkeys for each action.", "ClipSpeak", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        Settings = new AppSettings
        {
            Theme = SelectedTheme,
            ReadHotkey = _readHotkeyBox.Hotkey,
            ReadSelectionHotkey = _readSelectionHotkeyBox.Hotkey,
            StopHotkey = _stopHotkeyBox.Hotkey,
            DictationHotkey = _dictationHotkeyBox.Hotkey,
            SwitchDictationLanguageHotkey = _switchDictationLanguageHotkeyBox.Hotkey,
            ShowSelectedTextMouseMenu = _showSelectedTextMouseMenuCheckBox.Checked,
            SuppressUrlReading = _suppressUrlReadingCheckBox.Checked,
            ReadAloudLanguage = SelectedReadingLanguage,
            ReadAloudVoices = new Dictionary<string, string>(_voiceSelections),
            ShowReadAloudTextWindow = _showReadAloudTextCheckBox.Checked,
            FollowReadAloudText = Settings.FollowReadAloudText,
            AttachReadAloudTextToPill = _attachReadAloudTextCheckBox.Checked,
            ReadAloudHighlightColorArgb = _highlightColorPreview.BackColor.ToArgb(),
            SkipNonWordsWhenReading = _skipNonWordsCheckBox.Checked,
            IgnoreEmojisWhenReading = _ignoreEmojisCheckBox.Checked,
            IgnoreSpecialCharactersWhenReading = _ignoreSpecialCharactersCheckBox.Checked,
            PlayDictationStartSound = _dictationStartSoundCheckBox.Checked,
            PlayTranscriptReadySound = _transcriptReadySoundCheckBox.Checked,
            SaveDictationAudioForTroubleshooting = _saveDictationAudioCheckBox.Checked,
            DictationBackend = _dictationBackendBox.SelectedIndex == 1 ? SpeechRecognitionBackend.WhisperCpp : SpeechRecognitionBackend.Windows,
            DictationLanguage = _dictationLanguageBox.SelectedIndex == 1 ? DictationLanguage.Hebrew : DictationLanguage.English,
            DictationPillPosition = Settings.DictationPillPosition,
            KeepDictationPillVisibleWhenIdle = _keepPillVisibleCheckBox.Checked,
            DictationMode = (DictationMode)_dictationModeBox.SelectedIndex
        };
    }
}
