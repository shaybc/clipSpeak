namespace ClipSpeak;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _notifyIcon;
    private readonly GlobalHotkeyManager _hotkeys = new();
    private readonly SpeechService _speech = new();
    private readonly ClipboardReader _clipboard = new();
    private readonly SelectedTextReader _selectedText = new();
    private readonly GlobalMouseMenu _mouseMenu;
    private readonly ContextMenuStrip _selectedTextContextMenu;
    private readonly Icon _appIcon;
    private AppSettings _settings;
    private IntPtr _selectedTextMouseTargetWindow;
    private bool _readingSelectedText;
    private readonly SpeechRecognitionService _dictation = new();
    private readonly ClipboardWriter _clipboardWriter = new();
    private readonly CancellationTokenSource _dictationShutdown = new();
    private ToolStripItem? _dictationMenuItem;
    private bool _dictating;
    private bool _publishingDictation;
    private bool _exiting;
    private readonly DictationPillForm _dictationPill = new();

    public TrayApplicationContext()
    {
        _settings = AppSettings.Load();
        _dictationPill.SavedPosition = _settings.DictationPillPosition;
        _dictationPill.UserPositionChanged += (_, _) => SaveDictationPillPosition();
        _appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        _selectedTextContextMenu = BuildSelectedTextContextMenu();
        _mouseMenu = new GlobalMouseMenu(ShowSelectedTextMouseMenu);
        _notifyIcon = BuildNotifyIcon();
        _notifyIcon.Visible = true;
        _dictation.Initialize();
        _dictation.StateChanged += UpdateDictationStatus;
        _dictationPill.StopRequested += (_, _) => ToggleDictation();
        _dictationPill.StartRequested += (_, _) => { if (!_dictating) ToggleDictation(); };
        _dictationPill.KeepVisibleWhenIdle = _settings.KeepDictationPillVisibleWhenIdle;
        _mouseMenu.Enabled = _settings.ShowSelectedTextMouseMenu;

        if (_settings.ShowSelectedTextMouseMenu && !_mouseMenu.IsInstalled)
        {
            ShowBalloon("Mouse menu unavailable", "ClipSpeak could not install the Ctrl + Right Click mouse menu hook.");
        }

        if (!_speech.IsAvailable)
        {
            ShowBalloon("Speech is unavailable", "Windows SAPI speech synthesis could not be started.");
        }

        RegisterHotkeys();
    }

    private NotifyIcon BuildNotifyIcon()
    {
        var menu = MenuStyling.CreateMenu();
        menu.Items.Add(MenuStyling.CreateItem("Configure", MenuIconKind.Settings, (_, _) => ShowConfigureDialog()));
        menu.Items.Add(MenuStyling.CreateItem("Read selected text", MenuIconKind.Speak, (_, _) => ReadSelectedTextAloud()));
        _dictationMenuItem = MenuStyling.CreateItem("Start dictation", MenuIconKind.Speak, (_, _) => ToggleDictation());
        menu.Items.Add(_dictationMenuItem);
        menu.Items.Add(MenuStyling.CreateItem("Help", MenuIconKind.Help, (_, _) => ShowHelpDialog()));
        menu.Items.Add(MenuStyling.CreateItem("About", MenuIconKind.Info, (_, _) => ShowAboutDialog()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(MenuStyling.CreateItem("Exit", MenuIconKind.Exit, (_, _) => ExitThread()));

        var icon = new NotifyIcon
        {
            Text = "ClipSpeak",
            Icon = _appIcon,
            ContextMenuStrip = menu
        };

        icon.DoubleClick += (_, _) => ShowConfigureDialog();
        return icon;
    }

    private void ShowConfigureDialog()
    {
        using var dialog = new ConfigureForm(_settings);
        if (dialog.ShowDialog() != DialogResult.OK)
        {
            return;
        }

        _settings = dialog.Settings;
        _settings.Save();
        _dictation.SaveDiagnosticAudio = _settings.SaveDictationAudioForTroubleshooting;
        _dictationPill.KeepVisibleWhenIdle = _settings.KeepDictationPillVisibleWhenIdle;
        _mouseMenu.Enabled = _settings.ShowSelectedTextMouseMenu;
        RegisterHotkeys();
    }

    private void ShowHelpDialog()
    {
        using var dialog = new HelpForm(_appIcon, _settings);
        dialog.ShowDialog();
    }

    private void ShowAboutDialog()
    {
        using var dialog = new AboutForm(_appIcon);
        dialog.ShowDialog();
    }

    private ContextMenuStrip BuildSelectedTextContextMenu()
    {
        var menu = MenuStyling.CreateMenu();
        menu.Items.Add(MenuStyling.CreateItem("ClipSpeak selected text", MenuIconKind.Speak, (_, _) => ReadSelectedTextAloud(_selectedTextMouseTargetWindow)));
        return menu;
    }

    private void ShowSelectedTextMouseMenu(Point location, IntPtr targetWindow)
    {
        _selectedTextMouseTargetWindow = targetWindow;
        _selectedTextContextMenu.Show(location);
    }

    private void RegisterHotkeys()
    {
        _hotkeys.Clear();
        var errors = new List<string>();

        if (!_hotkeys.Register(_settings.ReadHotkey, ReadClipboardAloud, out var readError) && readError is not null)
        {
            errors.Add($"Read clipboard: {readError}");
        }

        if (!_hotkeys.Register(_settings.ReadSelectionHotkey, ReadSelectedTextAloud, out var readSelectionError) && readSelectionError is not null)
        {
            errors.Add($"Read selected text: {readSelectionError}");
        }

        if (!_hotkeys.Register(_settings.StopHotkey, StopReading, out var stopError) && stopError is not null)
        {
            errors.Add($"Pause/stop reading: {stopError}");
        }

        if (!_hotkeys.Register(_settings.DictationHotkey, ToggleDictation, true, out var dictationError) && dictationError is not null)
        {
            errors.Add($"Start/stop dictation: {dictationError}");
        }

        if (errors.Count > 0)
        {
            ShowBalloon("Hotkey registration issue", string.Join(Environment.NewLine, errors));
        }
    }

    private async void ToggleDictation()
    {
        if (_exiting) return;
        if (_dictating)
        {
            _dictation.Stop();
            if (_dictationPill.State == DictationPillState.Listening)
                _dictationPill.ShowStatus(DictationPillState.Transcribing);
            return;
        }

        _dictating = true;
        try
        {
            _dictation.SaveDiagnosticAudio = _settings.SaveDictationAudioForTroubleshooting;
            _dictation.Backend = _settings.DictationBackend;
            var text = await _dictation.ListenAsync();
            if (_exiting) return;
            if (string.IsNullOrWhiteSpace(text))
            {
                _dictationPill.ShowStatus(DictationPillState.Empty);
                ShowBalloon("No speech recognized", AppendDiagnosticAudioNotice("The clipboard was left unchanged."));
                return;
            }

            UpdateDictationStatus("Copying dictation");
            // SelectedTextReader restores its temporary clipboard in a finally block.
            // Its nested message pump may deliver recognition completion before then.
            while (_readingSelectedText)
            {
                await Task.Delay(25, _dictationShutdown.Token);
            }
            _publishingDictation = true;
            var copied = await _clipboardWriter.TryWriteTextAsync(text, _dictationShutdown.Token);
            if (_exiting) return;
            _dictationPill.ShowStatus(copied ? DictationPillState.Ready : DictationPillState.Error);
            ShowBalloon(copied ? "Dictation copied" : "Could not copy dictation",
                AppendDiagnosticAudioNotice(copied ? "Paste the text anywhere with Ctrl + V." : "The clipboard is busy. Please try dictation again."));
        }
        catch (OperationCanceledException) when (_exiting) { }
        catch (Exception ex)
        {
            if (!_exiting)
            {
                _dictationPill.ShowStatus(DictationPillState.Error);
                ShowBalloon("Dictation unavailable", AppendDiagnosticAudioNotice(ex is TimeoutException
                    ? "Recognition took too long. The clipboard was left unchanged. Try a shorter recording."
                    : ex.Message));
            }
        }
        finally
        {
            _publishingDictation = false;
            _dictating = false;
            if (!_exiting) UpdateDictationStatus("ClipSpeak");
        }
    }

    private void SaveDictationPillPosition()
    {
        _settings.DictationPillPosition = _dictationPill.SavedPosition;
        try
        {
            _settings.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            ShowBalloon("Could not remember pill position", "The position is kept for this session, but could not be saved for next time.");
        }
    }

    private string AppendDiagnosticAudioNotice(string message)
    {
        return _dictation.DiagnosticAudioNotice is { } notice ? $"{message}{Environment.NewLine}{notice}" : message;
    }

    private void UpdateDictationStatus(string status)
    {
        if (_exiting) return;
        _notifyIcon.Text = status;
        if (status == "Starting dictation") _dictationPill.ShowStatus(DictationPillState.Starting);
        else if (status.StartsWith("Listening", StringComparison.Ordinal)) _dictationPill.ShowStatus(DictationPillState.Listening);
        else if (status == "Finishing dictation") _dictationPill.ShowStatus(DictationPillState.Transcribing);
        else if (status == "Copying dictation") _dictationPill.ShowStatus(DictationPillState.Copying);
        if (_dictationMenuItem is not null)
        {
            var listening = status.StartsWith("Listening", StringComparison.Ordinal);
            _dictationMenuItem.Text = listening ? "Stop dictation" : _dictating ? status : "Start dictation";
            _dictationMenuItem.Enabled = !_dictating || listening;
        }
    }

    private void ReadClipboardAloud()
    {
        var text = _clipboard.TryGetText();
        if (text is null)
        {
            ShowBalloon("Nothing to read", "The clipboard does not contain readable text.");
            return;
        }

        _speech.SpeakAsync(PrepareTextForSpeech(text));
    }

    private void ReadSelectedTextAloud()
    {
        ReadSelectedTextAloud(ForegroundWindow.Current);
    }

    private void ReadSelectedTextAloud(IntPtr targetWindow)
    {
        if (_readingSelectedText || _publishingDictation)
        {
            return;
        }

        _readingSelectedText = true;
        try
        {
            string? text;
            try
            {
                text = _selectedText.TryGetSelectedText(targetWindow);
            }
            catch
            {
                ShowBalloon("Could not read selection", "ClipSpeak hit an unexpected error while reading selected text.");
                return;
            }

            if (text is null)
            {
                ShowBalloon("No selected text found", "Select text in the focused app, then use the selected-text hotkey.");
                return;
            }

            _speech.SpeakAsync(PrepareTextForSpeech(text));
        }
        finally
        {
            _readingSelectedText = false;
        }
    }

    private string PrepareTextForSpeech(string text)
    {
        return _settings.SuppressUrlReading ? SpeechTextSanitizer.SuppressUrls(text) : text;
    }

    private void StopReading()
    {
        _speech.Stop();
    }

    private void ShowBalloon(string title, string message)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.ShowBalloonTip(4000);
    }

    protected override void ExitThreadCore()
    {
        _exiting = true;
        _dictationShutdown.Cancel();
        _dictation.Dispose();
        _dictationPill.Dispose();
        _notifyIcon.Visible = false;
        _mouseMenu.Dispose();
        _selectedTextContextMenu.Dispose();
        _notifyIcon.Dispose();
        _appIcon.Dispose();
        _speech.Dispose();
        _hotkeys.Dispose();
        base.ExitThreadCore();
    }
}
