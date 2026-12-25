// Presents the next dictation language without changing transcript direction or taking focus.
namespace ClipSpeak;

internal sealed partial class DictationPillForm
{
    private ContextMenuStrip? _dictationLanguageMenu;
    private DictationLanguage _selectedDictationLanguage;
    private DictationLanguage _sessionLanguage;
    private bool _languageSwitchingEnabled = true;
    private Rectangle DictationLanguageBounds => new(ClientSize.Width - Pixels(134), Pixels(7), Pixels(54), Pixels(32));
    private bool HasDictationLanguageIndicator => State is DictationPillState.Idle or DictationPillState.Starting or DictationPillState.Listening or DictationPillState.Transcribing or DictationPillState.Copying;
    private bool CanChooseDictationLanguage => LanguageSwitchingEnabled && State == DictationPillState.Idle;

    /// <summary>Requests a language change; the owner validates and persists it before updating the pill.</summary>
    public event Action<DictationLanguage>? DictationLanguageRequested;

    /// <summary>Shows the language selected for the next recording, leaving held transcripts untouched.</summary>
    public DictationLanguage SelectedDictationLanguage
    {
        get => _selectedDictationLanguage;
        set { _selectedDictationLanguage = value; Invalidate(); }
    }

    /// <summary>Allows Hebrew in the menu only when the configured engine supports it.</summary>
    public bool HebrewDictationAvailable { get; set; }

    /// <summary>Locks the selector during recording, transcription, and configuration.</summary>
    public bool LanguageSwitchingEnabled
    {
        get => _languageSwitchingEnabled;
        set
        {
            _languageSwitchingEnabled = value;
            if (!value) _dictationLanguageMenu?.Close();
            Invalidate();
        }
    }

    private void DrawDictationLanguage(Graphics graphics)
    {
        var language = State == DictationPillState.Idle ? SelectedDictationLanguage : _sessionLanguage;
        var text = language == DictationLanguage.Hebrew ? "HE" : "EN";
        if (CanChooseDictationLanguage) text += " ▾";
        TextRenderer.DrawText(graphics, text, _labelFont, DictationLanguageBounds,
            CanChooseDictationLanguage ? _palette.Foreground : _palette.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }

    private bool UpdateDictationLanguageCursor(Point location)
    {
        if (!HasDictationLanguageIndicator || !DictationLanguageBounds.Contains(location)) return false;
        Cursor = CanChooseDictationLanguage ? Cursors.Hand : Cursors.Default;
        _toolTip.SetToolTip(this, CanChooseDictationLanguage ? "Choose dictation language" : "Dictation language is fixed until the session finishes");
        return true;
    }

    private bool HandleDictationLanguageClick(Point location)
    {
        if (!HasDictationLanguageIndicator || !DictationLanguageBounds.Contains(location)) return false;
        if (!CanChooseDictationLanguage) return true;
        _dictationLanguageMenu?.Dispose();
        _dictationLanguageMenu = MenuStyling.CreateMenu();
        foreach (var language in new[] { DictationLanguage.English, DictationLanguage.Hebrew })
        {
            var available = language == DictationLanguage.English || HebrewDictationAvailable;
            var item = new ToolStripMenuItem(language == DictationLanguage.English ? "English" : available ? "Hebrew" : "Hebrew (requires Whisper.cpp)")
            {
                Checked = language == SelectedDictationLanguage,
                Enabled = available
            };
            item.Click += (_, _) =>
            {
                if (CanChooseDictationLanguage) DictationLanguageRequested?.Invoke(language);
            };
            _dictationLanguageMenu.Items.Add(item);
        }
        _dictationLanguageMenu.Show(this, new Point(DictationLanguageBounds.Left, DictationLanguageBounds.Bottom));
        return true;
    }
}
