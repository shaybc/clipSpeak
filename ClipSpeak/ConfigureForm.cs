namespace ClipSpeak;

internal sealed class ConfigureForm : Form
{
    private readonly ComboBox _themeBox;
    private readonly HotkeyBox _readHotkeyBox;
    private readonly HotkeyBox _readSelectionHotkeyBox;
    private readonly HotkeyBox _stopHotkeyBox;
    private readonly HotkeyBox _dictationHotkeyBox;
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
            ShowSelectedTextMouseMenu = currentSettings.ShowSelectedTextMouseMenu,
            SuppressUrlReading = currentSettings.SuppressUrlReading,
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
            DictationPillPosition = currentSettings.DictationPillPosition,
            KeepDictationPillVisibleWhenIdle = currentSettings.KeepDictationPillVisibleWhenIdle,
            DictationMode = currentSettings.DictationMode
        };

        Text = "Configure ClipSpeak";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(440, 802);

        var readLabel = new Label
        {
            Text = "Read clipboard",
            AutoSize = true,
            Location = new Point(20, 24)
        };

        _readHotkeyBox = new HotkeyBox
        {
            Hotkey = Settings.ReadHotkey,
            Location = new Point(170, 20),
            Width = 240
        };

        var readSelectionLabel = new Label
        {
            Text = "Read selected text",
            AutoSize = true,
            Location = new Point(20, 68)
        };

        _readSelectionHotkeyBox = new HotkeyBox
        {
            Hotkey = Settings.ReadSelectionHotkey,
            Location = new Point(170, 64),
            Width = 240
        };

        var stopLabel = new Label
        {
            Text = "Pause or stop",
            AutoSize = true,
            Location = new Point(20, 112)
        };

        _stopHotkeyBox = new HotkeyBox
        {
            Hotkey = Settings.StopHotkey,
            Location = new Point(170, 108),
            Width = 240
        };

        var dictationLabel = new Label
        {
            Text = "Start/stop dictation",
            AutoSize = true,
            Location = new Point(20, 156)
        };

        _dictationHotkeyBox = new HotkeyBox
        {
            Hotkey = Settings.DictationHotkey,
            Location = new Point(170, 152),
            Width = 240
        };

        var hint = new Label
        {
            Text = "Click a field, then press the hotkey combination.",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Location = new Point(20, 196)
        };

        var themeLabel = new Label { Text = "Theme", AutoSize = true, Location = new Point(20, 232) };
        _themeBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(170, 228),
            Width = 240
        };
        _themeBox.Items.AddRange(["Dark", "Light"]);
        _themeBox.SelectedIndex = Settings.Theme == AppTheme.Light ? 1 : 0;
        _themeBox.SelectedIndexChanged += (_, _) => WindowTheme.Apply(this, SelectedTheme);

        _showSelectedTextMouseMenuCheckBox = new CheckBox
        {
            Text = "Show ClipSpeak menu on Ctrl + Right Click",
            AutoSize = true,
            Checked = Settings.ShowSelectedTextMouseMenu,
            Location = new Point(20, 268)
        };

        _suppressUrlReadingCheckBox = new CheckBox
        {
            Text = "Don't read URLs aloud",
            AutoSize = true,
            Checked = Settings.SuppressUrlReading,
            Location = new Point(20, 300)
        };

        _ignoreEmojisCheckBox = new CheckBox
        {
            Text = "Ignore emojis when reading aloud",
            AutoSize = true,
            Checked = Settings.IgnoreEmojisWhenReading,
            Location = new Point(20, 332)
        };

        _ignoreSpecialCharactersCheckBox = new CheckBox
        {
            Text = "Ignore special characters (e.g. #, *, @)",
            AutoSize = true,
            Checked = Settings.IgnoreSpecialCharactersWhenReading,
            Location = new Point(20, 364)
        };

        _skipNonWordsCheckBox = new CheckBox
        {
            Text = "Skip hashes and encoded / non-word strings",
            AutoSize = true,
            Checked = Settings.SkipNonWordsWhenReading,
            Location = new Point(20, 396)
        };

        _showReadAloudTextCheckBox = new CheckBox
        {
            Text = "Show read-aloud text window",
            AutoSize = true,
            Checked = Settings.ShowReadAloudTextWindow,
            Location = new Point(20, 428)
        };

        var highlightColorButton = new Button
        {
            Text = "Highlight color�",
            Location = new Point(254, 424),
            Size = new Size(128, 26)
        };
        _highlightColorPreview = new Panel
        {
            BackColor = Color.FromArgb(Settings.ReadAloudHighlightColorArgb),
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(386, 426),
            Size = new Size(24, 22),
            Name = "HighlightColorPreview",
            AccessibleName = "Read-aloud highlight color"
        };
        highlightColorButton.Click += (_, _) => SelectHighlightColor();

        _attachReadAloudTextCheckBox = new CheckBox
        {
            Text = "Keep read-aloud text below pill",
            AutoSize = true,
            Checked = Settings.AttachReadAloudTextToPill,
            Location = new Point(20, 460)
        };

        _saveDictationAudioCheckBox = new CheckBox
        {
            Text = "Save dictation audio for troubleshooting",
            AutoSize = true,
            Checked = Settings.SaveDictationAudioForTroubleshooting,
            Location = new Point(20, 492)
        };

        var diagnosticAudioHint = new Label
        {
            Text = "Keeps only the latest WAV (replaced each time).\n%AppData%\\ClipSpeak\\Diagnostics\\latest-dictation.wav",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Location = new Point(20, 520)
        };

        var backendLabel = new Label
        {
            Text = "Dictation engine",
            AutoSize = true,
            Location = new Point(20, 568)
        };

        _dictationBackendBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(170, 564),
            Width = 240
        };
        _dictationBackendBox.Items.AddRange(["Windows speech recognition", "Whisper.cpp (English, CPU)"]);
        _dictationBackendBox.SelectedIndex = Settings.DictationBackend == SpeechRecognitionBackend.WhisperCpp ? 1 : 0;

        _keepPillVisibleCheckBox = new CheckBox
        {
            Text = "Keep floating pill visible when idle",
            AutoSize = true,
            Checked = Settings.KeepDictationPillVisibleWhenIdle,
            Location = new Point(20, 608)
        };

        var dictationModeLabel = new Label
        {
            Text = "Dictation output",
            AutoSize = true,
            Location = new Point(20, 644)
        };
        _dictationModeBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(20, 668),
            Width = 390
        };
        _dictationModeBox.Items.AddRange([
            "Clipboard at end",
            "Live pill preview + clipboard at end",
            "Focused application at end",
            "Live finalized chunks into focused app"
        ]);
        _dictationModeBox.SelectedIndex = Math.Clamp((int)Settings.DictationMode, 0, 3);

        _dictationStartSoundCheckBox = new CheckBox
        {
            Text = "Play sound when dictation starts",
            AutoSize = true,
            Checked = Settings.PlayDictationStartSound,
            Location = new Point(20, 696)
        };

        _transcriptReadySoundCheckBox = new CheckBox
        {
            Text = "Play sound when transcript is ready to paste",
            AutoSize = true,
            Checked = Settings.PlayTranscriptReadySound,
            Location = new Point(20, 726)
        };

        var saveButton = new Button
        {
            Text = "Save",
            DialogResult = DialogResult.OK,
            Location = new Point(254, 758),
            Size = new Size(75, 28)
        };
        saveButton.Click += (_, _) => SaveSettings();

        var cancelButton = new Button
        {
            Text = "Cancel",
            DialogResult = DialogResult.Cancel,
            Location = new Point(335, 758),
            Size = new Size(75, 28)
        };

        AcceptButton = saveButton;
        CancelButton = cancelButton;

        Controls.AddRange([
            readLabel,
            _readHotkeyBox,
            readSelectionLabel,
            _readSelectionHotkeyBox,
            stopLabel,
            _stopHotkeyBox,
            dictationLabel,
            _dictationHotkeyBox,
            hint,
            themeLabel,
            _themeBox,
            _showSelectedTextMouseMenuCheckBox,
            _suppressUrlReadingCheckBox,
            _ignoreEmojisCheckBox,
            _ignoreSpecialCharactersCheckBox,
            _skipNonWordsCheckBox,
            _showReadAloudTextCheckBox,
            highlightColorButton,
            _highlightColorPreview,
            _attachReadAloudTextCheckBox,
            _saveDictationAudioCheckBox,
            diagnosticAudioHint,
            backendLabel,
            _dictationBackendBox,
            _keepPillVisibleCheckBox,
            dictationModeLabel,
            _dictationModeBox,
            _dictationStartSoundCheckBox,
            _transcriptReadySoundCheckBox,
            saveButton,
            cancelButton
        ]);
        WindowTheme.Apply(this, SelectedTheme);
    }

    private AppTheme SelectedTheme => _themeBox.SelectedIndex == 1 ? AppTheme.Light : AppTheme.Dark;

    private void SelectHighlightColor()
    {
        using var dialog = new ColorDialog { Color = _highlightColorPreview.BackColor, FullOpen = true };
        if (dialog.ShowDialog(this) == DialogResult.OK) _highlightColorPreview.BackColor = dialog.Color;
    }

    private void SaveSettings()
    {
        var hotkeys = new[]
        {
            _readHotkeyBox.Hotkey,
            _readSelectionHotkeyBox.Hotkey,
            _stopHotkeyBox.Hotkey,
            _dictationHotkeyBox.Hotkey
        };

        if (hotkeys.Any(hotkey => !hotkey.IsValid))
        {
            MessageBox.Show(this, "All hotkeys need a modifier and a key.", "ClipSpeak", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        if (hotkeys.Distinct().Count() != hotkeys.Length)
        {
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
            ShowSelectedTextMouseMenu = _showSelectedTextMouseMenuCheckBox.Checked,
            SuppressUrlReading = _suppressUrlReadingCheckBox.Checked,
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
            DictationPillPosition = Settings.DictationPillPosition,
            KeepDictationPillVisibleWhenIdle = _keepPillVisibleCheckBox.Checked,
            DictationMode = (DictationMode)_dictationModeBox.SelectedIndex
        };
    }
}
