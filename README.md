# ClipSpeak

ClipSpeak is a Windows tray application that reads the current clipboard text aloud using the user's default Windows speech voice.

## Offline English / Hebrew dictation

**Dictation output** in Configure is one mutually exclusive choice:

| Mode | During recording | When stopped |
| --- | --- | --- |
| Clipboard at end (default) | Normal recording indicator | Recognize the full recording and copy it |
| Live pill preview + clipboard at end | Revisable live text in the pill | Finalize remaining chunks and copy the complete transcript |
| Focused application at end | Normal recording indicator | Insert the finalized transcript into the original focused field |
| Live finalized chunks into focused app | Compact status pill; finalized chunks typed periodically | Insert only the remaining finalized chunks, without repeating earlier text |

The mode is frozen for a recording. Live modes work with either local engine, using serialized finite-audio recognition while capture continues. Pauses normally end a chunk; uninterrupted speech is divided into bounded windows near a low-energy frame. Draft updates are coalesced on slower CPUs. CPU latency and the accuracy of chunk boundaries vary; drafts can be revised, but already inserted chunks are never automatically rewritten. The live panel has five visible rows, vertical scrolling, and distinct draft coloring. Clipboard modes copy only at the end; application modes never automatically replace the clipboard.

For application output, focus the destination text field before starting. ClipSpeak remembers its window, field, and process, checks them before each input batch, and monitors focus while dictating. A focus change, held modifier, or blocked/partial input pauses insertion for the remainder of that session. It never switches to a different destination, retries partially accepted input, sends Enter to submit a message, or deletes previously inserted text. Standard editable controls should accept Unicode input; elevated/protected applications may reject it. If delivery fails, the full transcript remains in a held pill preview. Press **Escape** or click the **×** in the pill header to dismiss the transcript and return to idle. Escape works while another app has focus and is reserved only while a dismissible recovery message is visible. **Dismiss transcript** is also available in the pill/tray menu. Right-click the text to **Copy transcript** manually or **Dismiss preview**; a new recording clears it. Keep the target focused and avoid editing its caret position while automatic insertion is active.

Press `Ctrl + Alt + D`, wait for the short high tone, and speak into your default Windows microphone. Press the same shortcut again to stop recording. In the default Clipboard at end mode, after the low tone ClipSpeak recognizes the recording locally and copies the finalized text to the clipboard. Paste it anywhere with `Ctrl + V`. The tray menu also offers Start/Stop dictation, and Configure lets you change its shortcut. A small always-on-top pill near the bottom centre of the active monitor shows starting, animated recording bars with a clickable stop square, and transcription/copying progress without taking focus. A pulsing check and Ready to paste appear for four seconds only after copying succeeds. Empty speech and failures show separate messages. Application output modes insert text as described above. Right-click the pill to open the same menu as the tray icon, including Configure, Help, About, and Exit. Drag the pill body to move it without taking keyboard focus; the recording stop square remains clickable. Its position is saved after dragging and reused across recordings and app restarts. If a monitor is removed, the pill is brought back into a visible working area. Enable **Keep floating pill visible when idle** in Configure to leave a microphone button on-screen at the remembered position. A speaker button beside the idle microphone runs the same Read selected text action as its configured shortcut, without taking focus from your selection. Click the microphone to start dictation; it becomes the stop square once listening begins. Starting/transcribing states do not offer another start action. Ready/error notices still appear briefly, then return to the idle microphone. The option is off by default, applies immediately when idle, and does not interrupt a running session. While recording, volume bars remain visible for both speech and silence. Quiet input produces shorter, thinner bars, and louder input produces taller, thicker bars. Heights follow actual microphone RMS volume: newer volume samples appear on the right and move left, with short smoothing between updates. Background noise can also raise the bars; this indicator does not filter audio or change transcription. The display maps microphone volume from -54 to -12 dBFS into its visual height range; it does not measure physical sound pressure or change microphone gain.

The dictation pill shows an MM:SS recording timer while listening. The duration freezes when recording stops and remains visible during transcription and completion notices, including held recovery previews, until the pill returns to idle or starts a new recording. Click the X while recording or transcribing to cancel and discard the pending result; text already delivered by a live mode remains in the destination application.

Choose **Auto (English / Hebrew)**, **English**, or **Hebrew** under **Dictation language** in Configure or on the pill while idle or listening, independently of read-aloud language and voices. Each language saves its own **Dictation engine** choice: English offers **Windows speech recognition** and **Whisper.cpp**, while Hebrew also offers **ivrit.ai Hebrew (large-v3-turbo q8_0, CPU)**. English defaults to Whisper; Hebrew defaults to ivrit.ai. The original saved engine setting remains the English choice; settings without a separate Hebrew choice use ivrit.ai. Windows requires an installed desktop speech recognizer matching the selected language; if it is missing, recording reports an error without switching engines. New settings default to Auto; existing saved language choices are preserved. Auto always uses bundled multilingual Whisper and leaves the saved English/Hebrew engine choices unchanged. Changes on the pill while listening apply to unfinalized audio; previously finalized or delivered text stays unchanged. Output mode stays fixed for the recording. All three options run locally on CPU; none uses Win+H, an online service, or Voice Access automation. Missing or invalid backend assets produce an error rather than silently changing engines.

The complete installer includes the pinned whisper.cpp CPU runtime, English `base.en` and multilingual `base` models (approximately 148 MB each), and ivrit.ai's Hebrew `large-v3-turbo` q8_0 model (approximately 874 MB), plus license notices. The ivrit.ai model and its checksummed parts are copied unchanged from Signalbot and stored in this repository; see [its provenance and licenses](ClipSpeak/IvritAi/README.md). Copy that installer to an offline Windows 10/11 x64 computer; no model download, API key, Python, .NET runtime installation, GPU, or Windows speech recognizer is required for the bundled models. English keeps its existing model; both explicit bundled Hebrew choices use language `he`; Auto uses multilingual `base` with automatic language detection. Translation is disabled in every mode. Model loading and compatibility validation happen before the start cue; wait for the cue before speaking. Transcription accuracy is not guaranteed, including on silence/noise.

Hebrew works with all four output modes. Hebrew transcript previews use right-to-left text with the same finalized/draft coloring, scrolling, and recovery actions. Clipboard and application output preserve logical Unicode order without reversing text or adding direction-control characters. The destination application controls its paragraph direction; ClipSpeak does not change its keyboard layout. Leave the selector at **Auto** for mixed English/Hebrew speech, or click **Auto / EN / HE** on the pill while idle or listening to choose a language explicitly. **Ctrl + Alt + L** (configurable under Shortcuts) cycles Auto, English, and Hebrew without starting recording. Auto detects again at pauses or bounded audio chunks in every output mode; rapid language switches within a chunk remain best effort and can be misrecognized. Switching languages selects that language's saved engine. A tray notification confirms the selection even when the idle pill is hidden. Successful changes are saved immediately and reflected in Configure. Selection is available while listening and locked during preparation, final transcription, and while Configure is open. The current language remains visible during recording/transcription. Auto preview direction follows its first letter; copying and insertion keep normal Unicode order. Held recovery transcripts retain their direction. If the new shortcut conflicts with an existing binding, the existing shortcut is preserved and the registration issue is reported. Real Hebrew microphone accuracy, mixed Hebrew/English accuracy, and live CPU latency require validation on the target computer; the larger ivrit.ai model needs more memory and processing time than `base`.

The Windows option requires an installed English Windows desktop speech recognition component before offline use; a TTS voice or a Voice Access language pack alone does not establish compatibility. In Windows language/speech settings, add English speech recognition, enable microphone access for desktop apps, and select the desired default recording input. Component downloads may require internet during setup; dictation itself does not. Both options use the same microphone capture, toggle shortcut, cues, clipboard publication, and opt-in diagnostic WAV. TTS is unchanged.

Audio stays in memory by default. End-only modes recognize after recording stops; live modes recognize chunks during capture. No transcript files are saved. Sessions are limited to ten minutes, and Windows recognition times out after sixty seconds; Whisper after five minutes. CPU processing time depends on recording length and hardware. No speech, microphone/recognizer errors, cancellation, or recognition timeout leave the clipboard unchanged. Clipboard history and synchronization follow your Windows settings. A busy clipboard is retried briefly; ClipSpeak reports a failure if copying is unsuccessful.

To inspect the app's actual recording, open Configure, enable **Save dictation audio for troubleshooting**, and save. After stopping dictation, the exact PCM input sent to recognition is retained as `%AppData%\ClipSpeak\Diagnostics\latest-dictation.wav` (16 kHz, 16-bit mono WAV). Only the latest recording is kept; each successful save replaces the previous WAV. The tray result reports save success or failure; a failed save does not interrupt dictation and any existing WAV may be from an older session. The WAV is saved before recognition, so it is also available if recognition subsequently fails. Nothing is uploaded automatically. Open `%AppData%\ClipSpeak\Diagnostics` using Win + R to listen to or manually upload the file. Disable the checkbox afterward to stop future saves; the existing file is kept until you delete it yourself. Clear playback helps diagnose capture, but does not guarantee Windows recognition accuracy.

Existing text-to-speech continues independently; its stop shortcut still controls reading only. Use headphones or stop reading before dictating to avoid recording speaker output. The new shortcut does not repeat while held and must differ from the other shortcuts. If another app owns it, use the tray action or choose a different shortcut.

### Compatibility verification

Native recognizer availability must be checked on the target installation, particularly current Windows 11 releases where the legacy Windows Speech Recognition UI was replaced. The `System.Speech` package supplies a wrapper, not an English recognizer. Existing TTS remains usable if dictation prerequisites are missing.

The standalone probe reports recognizer availability without saving speech:

```powershell
dotnet run --project .\tools\SpeechRecognitionProbe
dotnet run --project .\tools\SpeechRecognitionProbe -- --self-test
dotnet run --project .\tools\SpeechRecognitionProbe -- --capture
dotnet run --project .\tools\SpeechRecognitionProbe -- --diagnose
dotnet run --project .\tools\SpeechRecognitionProbe -- --check
dotnet run --project .\tools\SpeechRecognitionProbe -- --microphone
```

`--self-test` verifies native structure layouts, drains known PCM through the production buffer code byte-for-byte (including final partial data), and prints known synthetic inputs alongside their production-recognizer transcripts and word error rates. It fails above 25% word error on any sample, normalizing punctuation/case and the sample's `123` number formatting. The original sentence was recognized correctly apart from punctuation; “Hi this is a test one two three” returned “I this is a test 123” on the development host. These are synthetic checks, not proof of microphone accuracy.

`--capture` briefly tests default microphone capture and release. `--diagnose` records until Enter or thirty seconds and prints the actual mapper-selected input name, wall/PCM duration, peak/RMS levels, and clipping percentage. It does not play, transcribe, or save recorded audio. If dictation is inaccurate, compare that input with the intended microphone in Windows recording settings and check for unexpectedly short PCM duration, very low signal, or clipping. The app uses the Windows recording mapper, which can select an input capable of the requested format; the headphone output device does not identify the recording input.

Capture uses WinMM event notifications with ordered buffer draining on a separate reader thread. Native audio callbacks no longer invoke wave APIs, avoiding the callback deadlock documented by Microsoft. The requested and recognized format is 16 kHz, signed 16-bit little-endian mono PCM; Windows format conversion is allowed. Start audio is played before recording starts; stop audio is played after recording input is closed. `--microphone` interactively investigates the desktop engine's graceful-stop behavior; the application instead closes bounded in-memory recording before recognizing it.

Development-host checks verified an installed en-US engine, dictation grammar loading, finite-audio recognition, empty results for silence, cancellation cleanup, rejection of disposed sessions, and backward-compatible settings defaults on Windows 10 build 19045 x64. Default microphone capture could not be verified on that host (Windows audio error 2). Physical microphone quality, full UI/clipboard interactions, a run with networking explicitly disabled, and current Windows 11 compatibility remain unverified. Before release, repeat on Windows 10 and current Windows 11 with networking disabled, testing silence, multiple phrases/pauses, rapid toggles, clipboard contention, device removal, shutdown, and existing TTS actions.

For persistent accuracy problems, use the standalone diagnostic at `artifacts/diagnostics/Check microphone.cmd` after it has been published locally. It requires no .NET SDK or runtime installation. It runs `SpeechRecognitionProbe.exe --check`, asks before recording six seconds in memory, reports the actual recording input and signal, and offers separately approved playback at the production PCM format. It then recognizes the same audio with the same recognizer-selection rule and recognition method as ClipSpeak, printing culture, transcript, and engine confidence. No audio is saved or uploaded, and the clipboard is untouched. Share the console output and whether playback was clear, complete, and at normal speed; no voice recording needs to be sent. There are no start/stop tones in this diagnostic, so it can also help isolate cue interference. A clear playback with wrong text points toward recognizer/language/profile fit; wrong-input, distorted, quiet, clipped, or speed-shifted playback requires capture/device investigation first. This is diagnostic evidence, not a claimed accuracy fix.

Some drivers return only the Windows Sound Mapper ID for an open input. The diagnostic labels this as unresolved rather than reporting the mapper as a physical microphone, and separately lists available inputs plus multimedia and communications defaults. These default roles can differ; ClipSpeak does not request the communications role explicitly.

Selected-text troubleshooting logs are written automatically to `%AppData%\ClipSpeak\Diagnostics\selected-text.log`. They record app version, shortcut dispatch, request timing, focus handles, clipboard backup/restore stages, input delivery, and speech handoff. Selected text, clipboard contents, window titles, and exception messages are not recorded. The log rotates at approximately 1 MB, retaining one older file as `selected-text.log.previous`. Logging failures do not interrupt reading.

If selected-text reading stops working, try the shortcut once and the Ctrl + Right Click action once, then copy both log files before restarting or opening Configuration. Include whether clipboard reading still works. A stage with no matching completion helps identify a blocked operation; `request.ignored` identifies an existing capture or dictation publication that prevented another read.

Current version: `2.15.0`

## Features

- Runs in the notification area.
- Global hotkey to read the clipboard.
- Global hotkey to read selected text from the focused app.
- `Ctrl + Right Click` popup menu to read selected text.
- Global hotkey to pause or stop speech.
- Configure, Help, and About dialogs available from the tray icon.
- Dark tray menus with small action icons.
- Settings are saved under `%APPDATA%\ClipSpeak`.
- Inno Setup installer script for Program Files installation, Start Menu shortcuts, and uninstall support.

## Minimum Requirements

- Windows 10 or Windows 11, 64-bit.
- At least one installed Windows text-to-speech voice.
- A default Windows speech voice selected.
- Clipboard text to read.
- Selected text in an app that exposes selections through Windows UI Automation, when using selected-text reading.

ClipSpeak uses the built-in Windows speech engine. You do not need to keep Narrator running, but Narrator or Windows speech settings are the usual place to confirm that speech output works.

To select or download a voice:

1. Open Windows Settings.
2. Go to `Accessibility` > `Narrator` and choose a voice under Narrator voice.
3. If you need more voices, go to `Time & language` > `Speech`, then add or download voices for the language you want.
4. Test the selected voice in Windows settings before using ClipSpeak.

## Default Hotkeys

- Read clipboard: `Ctrl + Alt + C`
- Read selected text: `Ctrl + Alt + R`
- Pause or stop reading: `Ctrl + Alt + S`
- Switch dictation language: `Ctrl + Alt + L`

You can also hold `Ctrl` and right-click selected text to open the ClipSpeak popup menu, then choose `ClipSpeak selected text`.

## Build

### Build Requirements

- Windows 10 or Windows 11.
- .NET 8 SDK with the Windows Desktop workload/runtime.
- Inno Setup 6 to compile the installer.
- Visual Studio C++ Build Tools (x64) and CMake 3.20+ to build the bundled Whisper bridge.
- Internet access on the build computer for the initial pinned source/model download; subsequent builds reuse verified local assets.
- PowerShell or another Windows shell for the build commands below.

The app targets `net8.0-windows` and uses Windows Forms, clipboard APIs, Windows UI Automation, global hotkeys, and the built-in Windows speech engine, so it must be built on Windows.

Use the root build script to build, publish, and compile the installer:

Every run of `build.bat` automatically increments the minor version and resets the patch to zero before building the application. It updates the project, installer, and this README together. About and Help display that assembly version. A failed build may leave a skipped version; a retry receives another new version. For manual installer builds, run the same version script before building/publishing so installers never reuse a version.

```cmd
build.bat
```

Or build manually:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\prepare-whisper.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\bump-installer-version.ps1
dotnet build .\ClipSpeak.sln -c Release
dotnet publish .\ClipSpeak\ClipSpeak.csproj -c Release -r win-x64 --self-contained true -o .\artifacts\publish\ClipSpeak
iscc .\installer\ClipSpeak.iss
```

## Installer

The installer is written to `artifacts\installer\ClipSpeakSetup.exe`.

The build verifies pinned SHA-256 checksums and compiles CPU bridges with a statically linked C runtime: a baseline x64 runtime and an AVX2 runtime automatically selected on supported CPUs. `prepare-whisper.ps1` also runs `prepare-ivrit-ai.ps1`, which verifies and joins the ten committed model parts without downloading them. It copies `Whisper\ClipSpeak.Whisper.dll`, `Whisper\ClipSpeak.Whisper.Avx2.dll`, `Whisper\ggml-base.en.bin`, `Whisper\ggml-base.bin`, `Whisper\ivrit-large-v3-turbo-q8_0.bin`, and license notices (including `IvritAi\licenses`) into the publish directory. The installer includes these assets recursively; the source parts are not duplicated in it. Publishing fails if either native runtime or any model is missing. The installed application contains no model downloader or cloud fallback; development model/source caches are not required on the destination computer. Copy the complete installer, rather than just ClipSpeak.exe, when moving to an offline computer.
