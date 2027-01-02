namespace ClipSpeak;

internal sealed partial class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _notifyIcon;
    private readonly GlobalHotkeyManager _hotkeys = new();
    private readonly SpeechService _speech = new();
    private readonly ReadAloudPlaybackController _readAloudPlayback;
    private readonly ReadAloudTextController _readAloudText;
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
    private bool _dictationCanceled;
    private bool _showDictationPreview;
    private bool _publishingDictation;
    private bool _exiting;
    private readonly DictationPillForm _dictationPill = new();
    private readonly SemaphoreSlim _clipboardPublication = new(1, 1);

    public TrayApplicationContext()
    {
        SelectionReadDiagnostics.Record("app.start", $"version={Application.ProductVersion} os={Environment.OSVersion.Version} is64Bit={Environment.Is64BitProcess}");
        _settings = AppSettings.Load();
        SynchronizeDictationLanguage();
        _dictationPill.DictationLanguageRequested += ChangeDictationLanguage;
        _speech.SetVoicePreferences(_settings.ReadAloudLanguage, _settings.ReadAloudVoices ?? new());
        MenuStyling.Theme = _settings.Theme;
        _dictationPill.ApplyTheme(_settings.Theme);
        _readAloudPlayback = new ReadAloudPlaybackController(_speech, _dictationPill);
        _readAloudText = new ReadAloudTextController(_speech, _dictationPill)
        {
            Theme = _settings.Theme,
            HighlightColor = Color.FromArgb(_settings.ReadAloudHighlightColorArgb),
            AttachToPill = _settings.AttachReadAloudTextToPill,
            FollowReading = _settings.FollowReadAloudText,
            Enabled = _settings.ShowReadAloudTextWindow
        };
        _readAloudText.VisibilityPreferenceChanged += SaveReadAloudTextVisibility;
        _readAloudText.FollowReadingPreferenceChanged += SaveReadAloudFollowPreference;
        _dictationPill.SavedPosition = _settings.DictationPillPosition;
        _dictationPill.UserPositionChanged += (_, _) => SaveDictationPillPosition();
        _appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        _selectedTextContextMenu = BuildSelectedTextContextMenu();
        _mouseMenu = new GlobalMouseMenu(ShowSelectedTextMouseMenu);
        _notifyIcon = BuildNotifyIcon();
        _dictationPill.ContextMenuStrip = _notifyIcon.ContextMenuStrip;
        _notifyIcon.Visible = true;
        _dictation.Initialize();
        _dictation.StateChanged += UpdateDictationStatus;
        _dictation.ActivityChanged += active =>
        {
            if (_exiting || !_dictating || _dictationPill.State != DictationPillState.Listening) return;
            _dictationPill.HasMicrophoneActivity = active;
            _dictationPill.Invalidate();
        };
        _dictation.LevelChanged += level =>
        {
            if (_exiting || !_dictating || _dictationPill.State != DictationPillState.Listening) return;
            _dictationPill.UpdateMicrophoneLevel(level);
        };
        _dictation.TranscriptUpdated += update =>
        {
            if (!_exiting && _dictating && _showDictationPreview) _dictationPill.UpdateTranscript(update);
        };
        _dictationPill.CopyTranscriptRequested += async text =>
        {
            try
            {
                var copied = await CopyDictationTextAsync(text);
                if (!_exiting) ShowBalloon(copied ? "Transcript copied" : "Could not copy transcript",
                    copied ? "Paste the text anywhere with Ctrl + V." : "The clipboard is busy. Please try again.");
            }
            catch (OperationCanceledException) when (_exiting) { }
        };
        _dictationPill.ReadSelectionRequested += (_, _) => { if (!_exiting) ReadSelectedTextAloud(); };
        _dictationPill.CancelRequested += (_, _) =>
        {
            if (_exiting || !_dictating || _dictationPill.State is not (DictationPillState.Listening or DictationPillState.Transcribing)) return;
            _dictationCanceled = true;
            _showDictationPreview = false;
            _dictation.Cancel();
            _dictationPill.BeginPreview(false);
            _dictationPill.ShowStatus(DictationPillState.Idle);
        };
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
        var dismissTranscript = new ToolStripMenuItem("Dismiss transcript", null, (_, _) => _dictationPill.DismissPreview()) { Visible = false };
        menu.Items.Add(dismissTranscript);
        menu.Opening += (_, _) => dismissTranscript.Visible = _dictationPill.CanDismissPreview;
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
        SelectionReadDiagnostics.Record("configuration.open");
        using var dialog = new ConfigureForm(_settings);
        DialogResult result;
        _configurationOpen = true;
        _dictationPill.LanguageSwitchingEnabled = false;
        try { result = dialog.ShowDialog(); }
        finally
        {
            _configurationOpen = false;
            _dictationPill.LanguageSwitchingEnabled = !_dictating;
        }
        if (result != DialogResult.OK)
        {
            SelectionReadDiagnostics.Record("configuration.cancelled");
            return;
        }

        _settings = dialog.Settings;
        SynchronizeDictationLanguage();
        _speech.SetVoicePreferences(_settings.ReadAloudLanguage, _settings.ReadAloudVoices ?? new());
        _settings.Save();
        MenuStyling.Theme = _settings.Theme;
        _dictationPill.ApplyTheme(_settings.Theme);
        if (_notifyIcon.ContextMenuStrip is { } trayMenu) MenuStyling.ApplyTheme(trayMenu, _settings.Theme);
        MenuStyling.ApplyTheme(_selectedTextContextMenu, _settings.Theme);
        _readAloudText.Theme = _settings.Theme;
        _readAloudText.HighlightColor = Color.FromArgb(_settings.ReadAloudHighlightColorArgb);
        _readAloudText.AttachToPill = _settings.AttachReadAloudTextToPill;
        _readAloudText.Enabled = _settings.ShowReadAloudTextWindow;
        _dictation.SaveDiagnosticAudio = _settings.SaveDictationAudioForTroubleshooting;
        _dictationPill.KeepVisibleWhenIdle = _settings.KeepDictationPillVisibleWhenIdle;
        _mouseMenu.Enabled = _settings.ShowSelectedTextMouseMenu;
        RegisterHotkeys();
    }

    private void ShowHelpDialog()
    {
        using var dialog = new HelpForm(_appIcon, _settings);
        WindowTheme.Apply(dialog, _settings.Theme);
        dialog.ShowDialog();
    }

    private void ShowAboutDialog()
    {
        using var dialog = new AboutForm(_appIcon);
        WindowTheme.Apply(dialog, _settings.Theme);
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
        SelectionReadDiagnostics.Record("selection.mouseMenu", $"target=0x{targetWindow.ToInt64():X}");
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

        RegisterDictationLanguageHotkey(errors);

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
        _dictationPill.LanguageSwitchingEnabled = false;
        _dictationCanceled = false;
        FocusedTextWriter? target = null;
        var mode = _settings.DictationMode;
        var streaming = mode is DictationMode.LivePreviewAndClipboard or DictationMode.LiveFocusedApplication;
        var typing = mode is DictationMode.FocusedApplicationAtEnd or DictationMode.LiveFocusedApplication;
        try
        {
            _readAloudPlayback.BeginRecording();
            if (!Enum.IsDefined(mode)) throw new InvalidOperationException("Choose a valid dictation output mode in Configure.");
            _showDictationPreview = mode == DictationMode.LivePreviewAndClipboard;
            _dictationPill.TranscriptLanguage = _settings.DictationLanguage;
            _dictationPill.BeginPreview(_showDictationPreview);
            if (typing)
            {
                target = FocusedTextWriter.Capture();
                target.Paused += message =>
                {
                    if (_exiting) return;
                    _dictationPill.TypingPaused = true;
                    _dictationPill.Invalidate();
                    ShowBalloon("Dictation typing paused", message);
                };
            }
            _dictation.PlayStartSound = _settings.PlayDictationStartSound;
            _dictation.SaveDiagnosticAudio = _settings.SaveDictationAudioForTroubleshooting;
            _dictation.Backend = _settings.GetDictationBackend(_settings.DictationLanguage);
            _dictation.Language = _settings.DictationLanguage;
            _dictation.Streaming = streaming;
            _dictation.FinalizedChunkHandler = mode == DictationMode.LiveFocusedApplication
                ? async chunk => { await target!.TryWriteChunkAsync(chunk, _dictationShutdown.Token); }
                : null;
            var text = await _dictation.ListenAsync();
            if (_exiting || _dictationCanceled) return;
            if (string.IsNullOrWhiteSpace(text))
            {
                _dictationPill.ShowStatus(DictationPillState.Empty);
                ShowBalloon("No speech recognized", AppendDiagnosticAudioNotice("The clipboard was left unchanged."));
                return;
            }

            if (_showDictationPreview) _dictationPill.UpdateTranscript(new DictationTranscriptUpdate(text, ""));
            if (typing)
            {
                if (mode == DictationMode.FocusedApplicationAtEnd)
                    await target!.TryWriteChunkAsync(text, _dictationShutdown.Token);
                if (_exiting) return;
                if (target!.Error is { } error)
                {
                    _dictationPill.HoldPreview = true;
                    _dictationPill.TypingPaused = true;
                    _dictationPill.UpdateTranscript(new DictationTranscriptUpdate(text, ""));
                    _dictationPill.ShowStatus(DictationPillState.Error);
                    ShowBalloon("Text remains in the pill", AppendDiagnosticAudioNotice(error));
                }
                else
                {
                    _dictationPill.ShowStatus(DictationPillState.Inserted);
                    ShowBalloon("Dictation inserted", AppendDiagnosticAudioNotice("The finalized text was sent to the original focused field."));
                }
                return;
            }
            UpdateDictationStatus("Copying dictation");
            var copied = await CopyDictationTextAsync(text);
            if (_exiting) return;
            _dictationPill.ShowStatus(copied ? DictationPillState.Ready : DictationPillState.Error);
            ShowBalloon(copied ? "Dictation copied" : "Could not copy dictation",
                AppendDiagnosticAudioNotice(copied ? "Paste the text anywhere with Ctrl + V." : "The clipboard is busy. Please try dictation again."));
            if (copied && _settings.PlayTranscriptReadySound)
                await Task.Run(DictationSounds.PlayTranscriptReady, _dictationShutdown.Token);
        }
        catch (OperationCanceledException) when (_exiting || _dictationCanceled) { }
        catch (Exception ex)
        {
            if (!_exiting)
            {
                if (typing && _dictationPill.HasTranscript) _dictationPill.HoldPreview = true;
                _dictationPill.ShowStatus(DictationPillState.Error);
                ShowBalloon("Dictation unavailable", AppendDiagnosticAudioNotice(ex is TimeoutException
                    ? "Recognition took too long. The clipboard was left unchanged. Try a shorter recording."
                    : ex.Message));
            }
        }
        finally
        {
            _dictation.FinalizedChunkHandler = null;
            target?.Dispose();
            _dictating = false;
            if (!_exiting) SynchronizeDictationLanguage();
            if (!_exiting)
            {
                _readAloudPlayback.EndRecording();
                UpdateDictationStatus("ClipSpeak");
            }
        }
    }

    private async Task<bool> CopyDictationTextAsync(string text)
    {
        await _clipboardPublication.WaitAsync(_dictationShutdown.Token);
        try
        {
            // Selection reading restores its temporary clipboard before publication.
            while (_readingSelectedText) await Task.Delay(25, _dictationShutdown.Token);
            _publishingDictation = true;
            return await _clipboardWriter.TryWriteTextAsync(text, _dictationShutdown.Token);
        }
        finally
        {
            _publishingDictation = false;
            _clipboardPublication.Release();
        }
    }

    private void SaveReadAloudTextVisibility(bool visible)
    {
        _settings.ShowReadAloudTextWindow = visible;
        try
        {
            _settings.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            ShowBalloon("Could not remember text window visibility", "The choice is kept for this session, but could not be saved for next time.");
        }
    }

    private void SaveReadAloudFollowPreference(bool follow)
    {
        _settings.FollowReadAloudText = follow;
        try
        {
            _settings.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            ShowBalloon("Could not remember Follow reading", "The choice is kept for this session, but could not be saved for next time.");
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
        _dictationPill.LanguageSwitchingEnabled = !_configurationOpen && (!_dictating || _dictationPill.State == DictationPillState.Listening);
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
        using var diagnostics = SelectionReadDiagnostics.Begin(targetWindow);
        if (_readingSelectedText || _publishingDictation)
        {
            SelectionReadDiagnostics.Write("request.ignored", $"readingSelectedText={_readingSelectedText} publishingDictation={_publishingDictation}");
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
            catch (Exception ex)
            {
                SelectionReadDiagnostics.Write("capture.unexpectedError", error: ex);
                ShowBalloon("Could not read selection", "ClipSpeak hit an unexpected error while reading selected text.");
                return;
            }

            if (text is null)
            {
                SelectionReadDiagnostics.Write("capture.noText.notification");
                ShowBalloon("No selected text found", "Select text in the focused app, then use the selected-text hotkey.");
                return;
            }

            SelectionReadDiagnostics.Write("speech.prepare.begin", $"characters={text.Length}");
            var preparedText = PrepareTextForSpeech(text);
            SelectionReadDiagnostics.Write("speech.begin", $"characters={preparedText.Length} available={_speech.IsAvailable}");
            _speech.SpeakAsync(preparedText);
            SelectionReadDiagnostics.Write("speech.returned", $"speaking={_speech.IsSpeaking} paused={_speech.IsPaused}");
        }
        catch (Exception ex)
        {
            SelectionReadDiagnostics.Write("request.failed", error: ex);
            throw;
        }
        finally
        {
            _readingSelectedText = false;
            SelectionReadDiagnostics.Write("request.busyFlag.cleared");
        }
    }

    private string PrepareTextForSpeech(string text)
    {
        var filteredText = _settings.SkipNonWordsWhenReading ? SpeechNonWordFilter.Filter(text) : text;
        var preparedText = _settings.SuppressUrlReading ? SpeechTextSanitizer.SuppressUrls(filteredText) : filteredText;
        return SpeechCharacterFilter.Filter(preparedText, _settings.IgnoreEmojisWhenReading, _settings.IgnoreSpecialCharactersWhenReading);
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
        _readAloudText.Dispose();
        _readAloudPlayback.Dispose();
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
