namespace ClipSpeak;

internal sealed class ConfigureForm : Form
{
    private readonly HotkeyBox _readHotkeyBox;
    private readonly HotkeyBox _readSelectionHotkeyBox;
    private readonly HotkeyBox _stopHotkeyBox;
    private readonly HotkeyBox _dictationHotkeyBox;
    private readonly CheckBox _showSelectedTextMouseMenuCheckBox;
    private readonly CheckBox _suppressUrlReadingCheckBox;
    private readonly CheckBox _ignoreEmojisCheckBox;
    private readonly CheckBox _ignoreSpecialCharactersCheckBox;
    private readonly CheckBox _showReadAloudTextCheckBox;
    private readonly CheckBox _attachReadAloudTextCheckBox;
    private readonly CheckBox _saveDictationAudioCheckBox;
    private readonly ComboBox _dictationBackendBox;
    private readonly CheckBox _keepPillVisibleCheckBox;
    private readonly ComboBox _dictationModeBox;

    public AppSettings Settings { get; private set; }

    public ConfigureForm(AppSettings currentSettings)
    {
        Settings = new AppSettings
        {
            ReadHotkey = currentSettings.ReadHotkey,
            ReadSelectionHotkey = currentSettings.ReadSelectionHotkey,
            StopHotkey = currentSettings.StopHotkey,
            DictationHotkey = currentSettings.DictationHotkey,
            ShowSelectedTextMouseMenu = currentSettings.ShowSelectedTextMouseMenu,
            SuppressUrlReading = currentSettings.SuppressUrlReading,
            ShowReadAloudTextWindow = currentSettings.ShowReadAloudTextWindow,
            AttachReadAloudTextToPill = currentSettings.AttachReadAloudTextToPill,
            IgnoreEmojisWhenReading = currentSettings.IgnoreEmojisWhenReading,
            IgnoreSpecialCharactersWhenReading = currentSettings.IgnoreSpecialCharactersWhenReading,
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
        ClientSize = new Size(440, 730);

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

        _showSelectedTextMouseMenuCheckBox = new CheckBox
        {
            Text = "Show ClipSpeak menu on Ctrl + Right Click",
            AutoSize = true,
            Checked = Settings.ShowSelectedTextMouseMenu,
            Location = new Point(20, 228)
        };

        _suppressUrlReadingCheckBox = new CheckBox
        {
            Text = "Don't read URLs aloud",
            AutoSize = true,
            Checked = Settings.SuppressUrlReading,
            Location = new Point(20, 260)
        };

        _ignoreEmojisCheckBox = new CheckBox
        {
            Text = "Ignore emojis when reading aloud",
            AutoSize = true,
            Checked = Settings.IgnoreEmojisWhenReading,
            Location = new Point(20, 292)
        };

        _ignoreSpecialCharactersCheckBox = new CheckBox
        {
            Text = "Ignore special characters (e.g. #, *, @)",
            AutoSize = true,
            Checked = Settings.IgnoreSpecialCharactersWhenReading,
            Location = new Point(20, 324)
        };

        _showReadAloudTextCheckBox = new CheckBox
        {
            Text = "Show read-aloud text window",
            AutoSize = true,
            Checked = Settings.ShowReadAloudTextWindow,
            Location = new Point(20, 356)
        };

        _attachReadAloudTextCheckBox = new CheckBox
        {
            Text = "Keep read-aloud text below pill",
            AutoSize = true,
            Checked = Settings.AttachReadAloudTextToPill,
            Location = new Point(20, 388)
        };

        _saveDictationAudioCheckBox = new CheckBox
        {
            Text = "Save dictation audio for troubleshooting",
            AutoSize = true,
            Checked = Settings.SaveDictationAudioForTroubleshooting,
            Location = new Point(20, 420)
        };

        var diagnosticAudioHint = new Label
        {
            Text = "Keeps only the latest WAV (replaced each time).\n%AppData%\\ClipSpeak\\Diagnostics\\latest-dictation.wav",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Location = new Point(20, 448)
        };

        var backendLabel = new Label
        {
            Text = "Dictation engine",
            AutoSize = true,
            Location = new Point(20, 496)
        };

        _dictationBackendBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(170, 492),
            Width = 240
        };
        _dictationBackendBox.Items.AddRange(["Windows speech recognition", "Whisper.cpp (English, CPU)"]);
        _dictationBackendBox.SelectedIndex = Settings.DictationBackend == SpeechRecognitionBackend.WhisperCpp ? 1 : 0;

        _keepPillVisibleCheckBox = new CheckBox
        {
            Text = "Keep floating pill visible when idle",
            AutoSize = true,
            Checked = Settings.KeepDictationPillVisibleWhenIdle,
            Location = new Point(20, 536)
        };

        var dictationModeLabel = new Label
        {
            Text = "Dictation output",
            AutoSize = true,
            Location = new Point(20, 572)
        };
        _dictationModeBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(20, 596),
            Width = 390
        };
        _dictationModeBox.Items.AddRange([
            "Clipboard at end",
            "Live pill preview + clipboard at end",
            "Focused application at end",
            "Live finalized chunks into focused app"
        ]);
        _dictationModeBox.SelectedIndex = Math.Clamp((int)Settings.DictationMode, 0, 3);

        var saveButton = new Button
        {
            Text = "Save",
            DialogResult = DialogResult.OK,
            Location = new Point(254, 686),
            Size = new Size(75, 28)
        };
        saveButton.Click += (_, _) => SaveSettings();

        var cancelButton = new Button
        {
            Text = "Cancel",
            DialogResult = DialogResult.Cancel,
            Location = new Point(335, 686),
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
            _showSelectedTextMouseMenuCheckBox,
            _suppressUrlReadingCheckBox,
            _ignoreEmojisCheckBox,
            _ignoreSpecialCharactersCheckBox,
            _showReadAloudTextCheckBox,
            _attachReadAloudTextCheckBox,
            _saveDictationAudioCheckBox,
            diagnosticAudioHint,
            backendLabel,
            _dictationBackendBox,
            _keepPillVisibleCheckBox,
            dictationModeLabel,
            _dictationModeBox,
            saveButton,
            cancelButton
        ]);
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
            ReadHotkey = _readHotkeyBox.Hotkey,
            ReadSelectionHotkey = _readSelectionHotkeyBox.Hotkey,
            StopHotkey = _stopHotkeyBox.Hotkey,
            DictationHotkey = _dictationHotkeyBox.Hotkey,
            ShowSelectedTextMouseMenu = _showSelectedTextMouseMenuCheckBox.Checked,
            SuppressUrlReading = _suppressUrlReadingCheckBox.Checked,
            ShowReadAloudTextWindow = _showReadAloudTextCheckBox.Checked,
            AttachReadAloudTextToPill = _attachReadAloudTextCheckBox.Checked,
            IgnoreEmojisWhenReading = _ignoreEmojisCheckBox.Checked,
            IgnoreSpecialCharactersWhenReading = _ignoreSpecialCharactersCheckBox.Checked,
            SaveDictationAudioForTroubleshooting = _saveDictationAudioCheckBox.Checked,
            DictationBackend = _dictationBackendBox.SelectedIndex == 1 ? SpeechRecognitionBackend.WhisperCpp : SpeechRecognitionBackend.Windows,
            DictationPillPosition = Settings.DictationPillPosition,
            KeepDictationPillVisibleWhenIdle = _keepPillVisibleCheckBox.Checked,
            DictationMode = (DictationMode)_dictationModeBox.SelectedIndex
        };
    }
}
