// Organizes existing settings into subject pages with a persistent right-hand navigation.
namespace ClipSpeak;

internal sealed partial class ConfigureForm
{
    private readonly Dictionary<string, Panel> _settingsPages = new();
    private readonly Dictionary<string, Button> _navigationButtons = new();
    private readonly List<Button> _themeChoices = new();
    private readonly List<SettingsDeliveryChoice> _deliveryChoices = new();
    private Panel _pageHost = null!;
    private SettingsAppearancePreview _appearancePreview = null!;
    private string _selectedPage = "Read aloud";

    private static CheckBox SettingCheckBox(string text, bool value) => new()
    {
        Text = text, Checked = value, AutoSize = true, Margin = new Padding(0, 6, 0, 6)
    };

    private void BuildSettingsLayout(Button save, Button cancel, Button highlightColor)
    {
        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = Padding.Empty };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 224));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        _pageHost = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(28, 28, 28, 12) };
        shell.Controls.Add(_pageHost, 0, 0);
        var navigation = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(16, 26, 16, 20), Name = "SettingsNavigation" };
        var brand = SettingsText("ClipSpeak", 20, true);
        brand.Location = new Point(20, 28);
        navigation.Controls.Add(brand);
        var subtitle = SettingsText("SETTINGS", 9, false, true);
        subtitle.Location = new Point(22, 72);
        navigation.Controls.Add(subtitle);
        var pageNames = new[] { "Read aloud", "Dictation", "Appearance", "Shortcuts", "Diagnostics" };
        for (var i = 0; i < pageNames.Length; i++)
        {
            var name = pageNames[i];
            var button = new SettingsNavigationButton(i)
            {
                Text = name, Bounds = new Rectangle(12, 120 + i * 58, 200, 48),
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(46, 0, 0, 0),
                FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, TabIndex = i
            };
            button.FlatAppearance.BorderSize = 0;
            button.Click += (_, _) => SelectSettingsPage(name);
            _navigationButtons.Add(name, button);
            navigation.Controls.Add(button);
        }
        var about = new Button
        {
            Text = "ⓘ   About ClipSpeak", Dock = DockStyle.Bottom, Height = 44,
            FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleLeft, Cursor = Cursors.Hand
        };
        about.FlatAppearance.BorderSize = 0;
        about.Click += (_, _) =>
        {
            using var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? (Icon)SystemIcons.Application.Clone();
            using var dialog = new AboutForm(icon);
            WindowTheme.Apply(dialog, SelectedTheme);
            dialog.ShowDialog(this);
        };
        navigation.Controls.Add(about);
        shell.Controls.Add(navigation, 1, 0);
        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Padding = new Padding(28, 16, 24, 16), Margin = Padding.Empty, Name = "SettingsFooter" };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 152));
        var saveHint = SettingsText("Changes apply when you save.", 9, false, true);
        saveHint.Anchor = AnchorStyles.Left;
        footer.Controls.Add(saveHint, 0, 0);
        cancel.Dock = save.Dock = DockStyle.Fill;
        cancel.Margin = new Padding(0, 0, 12, 0);
        save.Margin = Padding.Empty;
        footer.Controls.Add(cancel, 1, 0);
        footer.Controls.Add(save, 2, 0);
        shell.Controls.Add(footer, 0, 1);
        shell.SetColumnSpan(footer, 2);
        Controls.Add(shell);

        var reading = CreateSettingsPage("Read aloud", "Choose what you hear and how you follow the text.");
        AddSettingsCard(reading, "Windows voices", "Choose a language and preview its installed offline voices.", BuildVoiceSettings());
        AddSettingsCard(reading, "Text filtering", "Keep speech focused on the content you want to hear.",
            _suppressUrlReadingCheckBox, _ignoreEmojisCheckBox, _ignoreSpecialCharactersCheckBox, _skipNonWordsCheckBox);
        AddSettingsCard(reading, "Reading window", "Follow the spoken words in a separate text window.",
            _showReadAloudTextCheckBox, _attachReadAloudTextCheckBox,
            SettingsText("Use the pill's chevron to show or hide text. Follow reading is remembered.\nChange the word highlight color in Appearance.", 9, false, true));
        var dictation = CreateSettingsPage("Dictation", "Control recognition, text delivery, and audio feedback.");
        AddSettingsCard(dictation, "Recognition", "", SettingsText("Dictation engine", 10), _dictationBackendBox,
            SettingsText("Dictation language", 10), _dictationLanguageBox,
            SettingsText("English defaults to Whisper; Hebrew to ivrit.ai. Auto uses multilingual Whisper for mixed speech.\nChoose Auto, EN, or HE on the pill while idle or listening. Windows needs a matching recognizer.", 9, false, true));
        AddSettingsCard(dictation, "Text delivery", "Choose where recognized text goes when you dictate.", BuildDeliveryChoices(), _dictationModeBox);
        AddSettingsCard(dictation, "Sounds", "Audio cues keep you informed without looking at the pill.",
            _dictationStartSoundCheckBox, _transcriptReadySoundCheckBox,
            SettingsText("The ready sound plays only after a successful clipboard copy.", 9, false, true));
        BuildAppearancePage(highlightColor);
        var shortcuts = CreateSettingsPage("Shortcuts", "Start reading or dictating from wherever you are working.");
        AddSettingsCard(shortcuts, "Keyboard shortcuts", "Click a field, then press the hotkey combination.",
            ShortcutRow("Read clipboard", _readHotkeyBox), ShortcutRow("Read selected text", _readSelectionHotkeyBox),
            ShortcutRow("Pause or stop", _stopHotkeyBox), ShortcutRow("Start / stop dictation", _dictationHotkeyBox),
            ShortcutRow("Switch dictation language", _switchDictationLanguageHotkeyBox));
        AddSettingsCard(shortcuts, "Selection menu", "Quick access to ClipSpeak actions for selected text.", _showSelectedTextMouseMenuCheckBox);
        var diagnostics = CreateSettingsPage("Diagnostics", "Keep a recording when you need to investigate transcription accuracy.");
        AddSettingsCard(diagnostics, "Diagnostic audio", "Audio stays on this computer.", _saveDictationAudioCheckBox,
            SettingsText("Only the latest WAV is kept and replaced each time.\n%AppData%\\ClipSpeak\\Diagnostics\\latest-dictation.wav", 9, false, true));
        SelectSettingsPage(_selectedPage);
    }

    private FlowLayoutPanel CreateSettingsPage(string name, string description)
    {
        var page = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Visible = false, Name = "SettingsPage" + name };
        var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Location = Point.Empty };
        flow.Controls.Add(SettingsText(name, 25, true));
        var detail = SettingsText(description, 10, false, true);
        detail.Margin = new Padding(0, 4, 0, 18);
        flow.Controls.Add(detail);
        page.Controls.Add(flow);
        page.ClientSizeChanged += (_, _) =>
        {
            flow.Width = Math.Max(100, page.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2);
            foreach (Control child in flow.Controls) child.Width = flow.Width - child.Margin.Horizontal;
        };
        _settingsPages.Add(name, page);
        _pageHost.Controls.Add(page);
        return flow;
    }

    private static Label SettingsText(string text, float size, bool bold = false, bool muted = false) => new()
    {
        Text = text, AutoSize = true, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
        ForeColor = muted ? SystemColors.GrayText : SystemColors.ControlText, Margin = Padding.Empty
    };

    private static void AddSettingsCard(FlowLayoutPanel page, string title, string description, params Control[] controls)
    {
        var card = new SettingsCard { Padding = new Padding(20, 12, 20, 12), Margin = new Padding(0, 0, 0, 12), Width = 820, Height = 100 };
        var contents = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Margin = Padding.Empty };
        contents.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var heading = SettingsText(title, 13, true);
        heading.Margin = new Padding(0, 0, 0, 6);
        contents.Controls.Add(heading);
        if (description.Length > 0)
        {
            var explanation = SettingsText(description, 9, false, true);
            explanation.Margin = new Padding(0, 0, 0, 6);
            contents.Controls.Add(explanation);
        }
        foreach (var control in controls)
        {
            control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            if (control is ComboBox) { control.Margin = new Padding(0, 4, 0, 6); control.Width = 350; }
            if (control is Label) control.Margin = new Padding(0, 8, 0, 0);
            contents.Controls.Add(control);
        }
        card.Controls.Add(contents);
        contents.SizeChanged += (_, _) => card.Height = contents.Height + card.Padding.Vertical;
        card.Height = contents.Height + card.Padding.Vertical;
        page.Controls.Add(card);
    }

    private static Control ShortcutRow(string label, HotkeyBox input)
    {
        var row = new TableLayoutPanel { Height = 44, Width = 600, ColumnCount = 2, Margin = new Padding(0, 4, 0, 4) };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        var caption = SettingsText(label, 10);
        caption.Anchor = AnchorStyles.Left;
        input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        row.Controls.Add(caption, 0, 0);
        row.Controls.Add(input, 1, 0);
        return row;
    }

    private void BuildAppearancePage(Button highlightColor)
    {
        var page = CreateSettingsPage("Appearance", "See how your pill and reading window will look.");
        var columns = new TableLayoutPanel { ColumnCount = 2, Height = 476, Width = 820, Margin = Padding.Empty };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
        var left = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Margin = new Padding(0, 0, 16, 0) };
        left.SizeChanged += (_, _) => { foreach (Control child in left.Controls) child.Width = Math.Max(100, left.ClientSize.Width - 2); };
        var choices = new TableLayoutPanel { ColumnCount = 2, Height = 86, Margin = new Padding(0, 4, 0, 10) };
        choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        foreach (var theme in new[] { AppTheme.Dark, AppTheme.Light })
        {
            var button = new SettingsThemeChoice(theme) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, theme == AppTheme.Dark ? 10 : 0, 0), Cursor = Cursors.Hand };
            button.Click += (_, _) => _themeBox.SelectedIndex = theme == AppTheme.Light ? 1 : 0;
            _themeChoices.Add(button);
            choices.Controls.Add(button);
        }
        var colorRow = new FlowLayoutPanel { Height = 38, WrapContents = false, Margin = new Padding(0, 4, 0, 0) };
        _highlightColorPreview.Margin = new Padding(0, 0, 12, 0);
        highlightColor.Height = 32;
        colorRow.Controls.AddRange([_highlightColorPreview, highlightColor]);
        _themeBox.Visible = false;
        AddSettingsCard(left, "Color theme", "Preview a different look.", choices, _themeBox,
            SettingsText("Word highlight", 13, true),
            SettingsText("Color of the word being read.", 9, false, true), colorRow,
            SettingsText("Floating pill", 13, true), _keepPillVisibleCheckBox);
        _appearancePreview = new SettingsAppearancePreview { Dock = DockStyle.Fill, Margin = Padding.Empty };
        columns.Controls.Add(left, 0, 0);
        columns.Controls.Add(_appearancePreview, 1, 0);
        page.Controls.Add(columns);
        _highlightColorPreview.BackColorChanged += (_, _) => UpdateAppearancePreview();
    }

    private Control BuildDeliveryChoices()
    {
        _dictationModeBox.Visible = false;
        var grid = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, Height = 144, Margin = new Padding(0, 4, 0, 0) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        var titles = new[] { "Clipboard at end", "Live preview + clipboard", "Focused field at end", "Live into focused field" };
        var descriptions = new[] { "Paste the transcript with Ctrl + V.", "Show text live, then copy it.", "Insert text when recording stops.", "Insert finalized chunks as you speak." };
        for (var i = 0; i < titles.Length; i++)
        {
            var index = i;
            var choice = new SettingsDeliveryChoice(titles[i], descriptions[i])
            {
                Dock = DockStyle.Fill, Margin = new Padding(0, 0, i % 2 == 0 ? 12 : 0, i < 2 ? 10 : 0),
                Cursor = Cursors.Hand, AccessibleName = titles[i]
            };
            choice.Click += (_, _) => _dictationModeBox.SelectedIndex = index;
            _deliveryChoices.Add(choice);
            grid.Controls.Add(choice, i % 2, i / 2);
        }
        _dictationModeBox.SelectedIndexChanged += (_, _) => UpdateDeliveryChoices();
        return grid;
    }

    private void UpdateDeliveryChoices()
    {
        for (var i = 0; i < _deliveryChoices.Count; i++)
            _deliveryChoices[i].SetSelected(i == _dictationModeBox.SelectedIndex, SelectedTheme);
    }

    private void SelectSettingsPage(string name)
    {
        _selectedPage = name;
        foreach (var entry in _settingsPages) entry.Value.Visible = entry.Key == name;
        _settingsPages[name].BringToFront();
        ApplySettingsTheme();
    }

    private void ApplySettingsTheme()
    {
        if (_pageHost is null) return;
        WindowTheme.Apply(this, SelectedTheme);
        SettingsScreenStyle.Apply(this, SelectedTheme);
        foreach (var entry in _navigationButtons)
            ((SettingsNavigationButton)entry.Value).SetSelected(entry.Key == _selectedPage, SelectedTheme);
        foreach (SettingsThemeChoice choice in _themeChoices) choice.SetSelected(SelectedTheme);
        UpdateDeliveryChoices();
        UpdateAppearancePreview();
    }

    private void UpdateAppearancePreview() => _appearancePreview?.UpdatePreview(SelectedTheme, _highlightColorPreview.BackColor);
}
