using System.Reflection;

namespace ClipSpeak;

internal sealed class HelpForm : Form
{
    public HelpForm(Icon appIcon, AppSettings settings)
    {
        Text = "ClipSpeak Help";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(560, 460);
        Icon = appIcon;

        var content = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            BorderStyle = BorderStyle.FixedSingle,
            ScrollBars = ScrollBars.Vertical,
            Location = new Point(16, 16),
            Size = new Size(528, 386),
            Text = BuildHelpText(settings)
        };

        var closeButton = new Button
        {
            Text = "OK",
            DialogResult = DialogResult.OK,
            Location = new Point(469, 416),
            Size = new Size(75, 28)
        };

        AcceptButton = closeButton;
        CancelButton = closeButton;

        Controls.AddRange([
            content,
            closeButton
        ]);
    }

    private static string BuildHelpText(AppSettings settings)
    {
        return string.Join(Environment.NewLine, [
            "ClipSpeak Help",
            $"Version {GetVersion()}",
            "",
            "What ClipSpeak does",
            "ClipSpeak runs in the Windows notification area and reads text aloud using your default Windows speech voice.",
            "",
            "Default actions",
            $"Read clipboard: {settings.ReadHotkey}",
            $"Read selected text: {settings.ReadSelectionHotkey}",
            $"Pause or stop reading: {settings.StopHotkey}",
            $"Start/stop dictation: {settings.DictationHotkey}",
            $"Switch dictation language: {settings.SwitchDictationLanguageHotkey}",
            $"Switch dictation language: {settings.SwitchDictationLanguageHotkey}",
            "",
            "Offline English / Hebrew dictation",
            "Dictation output in Configure selects exactly one mode: Clipboard at end; Live pill preview + clipboard at end; Focused application at end; or Live finalized chunks into focused app. The selected mode stays fixed until that recording ends. Existing settings use Clipboard at end.",
            "Live modes periodically recognize audio while recording continues. The pill shows at most five visible text rows with vertical scrolling. Muted blue draft text can change; finalized chunks are committed at pauses or bounded audio windows. Updates depend on CPU speed. At stop, remaining audio is finalized once. Right-click the transcript to Copy transcript manually.",
            "For application modes, click the intended editable field before starting. Only finalized text is typed, with no automatic clipboard changes or Enter shortcut. The original window and field must remain focused. Changing focus or Windows blocking input pauses further typing for that session; some earlier chunks may already have been inserted. Undelivered text stays in the pill until you dismiss its preview or start again. Right-click to copy it manually. Elevated/protected apps may reject simulated input.",
            "Enable Keep floating pill visible when idle in Configure to keep a microphone button available. Click the microphone to start dictation; once listening, it becomes the stop square. After ready/error notices, the pill returns to idle. This is off by default, and changing it does not interrupt an active recording.",
            "Drag the floating pill by its body to position it anywhere on your screen. The recording stop square still stops recording. Its position is remembered across recordings and app restarts, and brought back on-screen if your monitor layout changes.",
            "Whisper is the English default; ivrit.ai is the Hebrew default. New settings start in Auto for mixed English/Hebrew speech; existing saved languages are preserved. Each explicit language keeps its own saved engine choice. The original saved engine remains the English choice; older settings without a separate Hebrew choice use ivrit.ai. A floating pill stays above your windows without taking keyboard focus: animated bars mean listening, the square stops recording, a spinner means transcription is running, and Ready to paste appears for four seconds only after the clipboard copy succeeds. Empty recordings and errors show a separate notice.",
            "Select Auto, English, or Hebrew under Dictation language in Configure. Auto uses bundled multilingual Whisper; explicit languages keep their own Dictation engine. English offers Windows or Whisper.cpp; Hebrew offers Windows, Whisper.cpp, or ivrit.ai Hebrew (large-v3-turbo q8_0). All run locally on CPU. Windows requires a matching installed desktop recognizer. The bundled English base.en, multilingual base, and ivrit.ai Hebrew models and runtimes are included in the installer; no downloads, API key, or Windows recognizer are needed for bundled models. The pill can change the language of unfinalized audio while listening. Already delivered text stays unchanged.",
            "Click Auto, EN, or HE on the pill while idle or listening. Auto detects the spoken language again at pauses or bounded audio chunks, supporting mixed English/Hebrew speech in every output mode without translating it. Rapid changes within a chunk remain best effort. Explicit English and Hebrew use their saved engines, defaulting to Whisper and ivrit.ai. The language shortcut cycles Auto, English, and Hebrew; choices are saved immediately. Changes affect unfinalized audio, leaving already delivered text intact. Selection is locked during preparation, final transcription, and while Configure is open. Auto preview direction follows the first letter; held recovery text retains its direction.",
            "Click Auto, EN, or HE on the pill while idle or listening. Auto detects the spoken language again at pauses or bounded audio chunks, supporting mixed English/Hebrew speech in every output mode without translating it. Rapid changes within a chunk remain best effort. Explicit English and Hebrew use their saved engines, defaulting to Whisper and ivrit.ai. The language shortcut cycles Auto, English, and Hebrew; choices are saved immediately. Changes affect unfinalized audio, leaving already delivered text intact. Selection is locked during preparation, final transcription, and while Configure is open. Auto preview direction follows the first letter; held recovery text retains its direction.",
            "Hebrew is transcribed in Hebrew rather than translated to English. The transcript preview uses right-to-left text; copying and insertion preserve normal Unicode text order. The destination application controls its own paragraph direction. Mixed Hebrew/English recognition quality and live update speed depend on the recording and CPU.",
            "Press the dictation hotkey, wait for the short high tone, and speak into the default Windows microphone. Press the same hotkey to stop. After the low tone, ClipSpeak finishes local recognition and copies the text; paste it anywhere with Ctrl + V. The tray menu also starts/stops dictation.",
            "If you choose Windows, install a desktop speech recognition component matching the dictation language before offline use; TTS voices and Voice Access language packs alone do not confirm desktop recognizer availability. Enable microphone access for desktop apps and select a default input in Windows settings.",
            "Dictation uses the selected CPU-only local engine, with no online service. Audio stays in memory unless you enable Save dictation audio for troubleshooting in Configure; no transcript files are saved. Recording is limited to ten minutes. Windows recognition has a one-minute processing timeout; Whisper and ivrit.ai have a five-minute timeout and its speed depends on the CPU and recording length. Empty or failed recognition leaves the clipboard unchanged. Clipboard history/sync follows your Windows settings.",
            "Troubleshooting audio saving is off by default. When enabled, each stopped recording replaces %AppData%\\ClipSpeak\\Diagnostics\\latest-dictation.wav with the exact audio sent to recognition, even if recognition later fails. The tray notice reports save success or failure. Open that folder using Win + R to listen to or manually share the WAV. Nothing is uploaded automatically. Disabling saving keeps the existing WAV but saves no future recordings; delete the old WAV yourself when finished.",
            "Existing speech output continues independently and can be picked up by the microphone. Use headphones or stop reading before dictating. Pause/stop reading still controls only text-to-speech.",
            "",
            "Reading clipboard text",
            "Copy any text to the clipboard, then press the Read clipboard hotkey. ClipSpeak reads the clipboard aloud.",
            "",
            "Reading selected text",
            "Select text in the focused app, then press the Read selected text hotkey. ClipSpeak reads the selection aloud without changing the clipboard.",
            "",
            "Mouse popup",
            "Hold Ctrl and right-click selected text to show the ClipSpeak popup menu, then choose ClipSpeak selected text. This is a ClipSpeak menu, not an item added to each app's own right-click menu. A normal right-click still shows the app's own menu.",
            "",
            "If selected text is unavailable",
            "Some apps do not expose selected text to Windows UI Automation or run with higher privileges than ClipSpeak. If that happens, ClipSpeak shows a tray notice and does not read old clipboard text by mistake.",
            "",
            "Configuring hotkeys",
            "Right-click the ClipSpeak tray icon and choose Configure. Click a hotkey field, press the new key combination, then choose Save. Each hotkey must use a modifier such as Ctrl, Alt, or Shift, and all hotkeys must be different.",
            "Enable Don't read URLs aloud to speak link text without reading the URL itself.",
            "",
            "Setting up Windows speech",
            "ClipSpeak uses the built-in Windows speech engine. You do not need to keep Narrator running, but Narrator settings are a good place to test that speech works.",
            "",
            "To choose or download a voice:",
            "1. Open Windows Settings.",
            "2. Go to Accessibility > Narrator and choose a voice under Narrator voice.",
            "3. To add more voices, go to Time & language > Speech and download voices for the language you want.",
            "4. Test the voice in Windows settings, then use ClipSpeak again.",
            "",
            "Exiting ClipSpeak",
            "Right-click the tray icon and choose Exit."
        ]);
    }

    private static string GetVersion()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        return version is null ? "unknown" : $"{version.Major}.{version.Minor}.{version.Build}";
    }
}
