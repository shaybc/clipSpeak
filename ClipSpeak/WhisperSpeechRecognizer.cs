// Runs bundled Whisper models in process, using CPU and memory only.
using System.Reflection;
using System.Runtime.InteropServices;

namespace ClipSpeak;

/// <summary>Owns one native CPU-only Whisper context with no temporary audio or transcript files.</summary>
internal sealed class WhisperSpeechRecognizer : IDisposable
{
    private const string LibraryName = "ClipSpeak.Whisper";
    private IntPtr _context;
    private readonly string _language;
    private static string LibraryFileName => System.Runtime.Intrinsics.X86.Avx2.IsSupported ? "ClipSpeak.Whisper.Avx2.dll" : "ClipSpeak.Whisper.dll";

    static WhisperSpeechRecognizer()
    {
        NativeLibrary.SetDllImportResolver(typeof(WhisperSpeechRecognizer).Assembly, ResolveLibrary);
    }

    /// <summary>Loads the model packaged beside ClipSpeak; no network fallback is attempted.</summary>
    public WhisperSpeechRecognizer() : this(DictationLanguage.English) { }

    /// <summary>Loads the bundled model for the selected spoken language without network fallback.</summary>
    public WhisperSpeechRecognizer(DictationLanguage language) : this(language, SpeechRecognitionBackend.WhisperCpp) { }

    /// <summary>Loads the selected bundled Whisper-compatible model; ivrit.ai is restricted to Hebrew.</summary>
    public WhisperSpeechRecognizer(DictationLanguage language, SpeechRecognitionBackend backend)
    {
        if (!Enum.IsDefined(language)) throw new ArgumentOutOfRangeException(nameof(language));
        if (backend != SpeechRecognitionBackend.WhisperCpp && backend != SpeechRecognitionBackend.IvritAi)
            throw new ArgumentOutOfRangeException(nameof(backend));
        if (backend == SpeechRecognitionBackend.IvritAi && language != DictationLanguage.Hebrew)
            throw new InvalidOperationException("The ivrit.ai model supports Hebrew dictation. Choose Whisper.cpp or Windows for English.");
        _language = language == DictationLanguage.Auto ? "auto" : language == DictationLanguage.Hebrew ? "he" : "en";
        var languageName = language == DictationLanguage.Auto ? "automatic multilingual" : backend == SpeechRecognitionBackend.IvritAi ? "ivrit.ai Hebrew" : language == DictationLanguage.Hebrew ? "Hebrew" : "English";
        var directory = Path.Combine(AppContext.BaseDirectory, "Whisper");
        var model = Path.Combine(directory, backend == SpeechRecognitionBackend.IvritAi ? "ivrit-large-v3-turbo-q8_0.bin" : language != DictationLanguage.English ? "ggml-base.bin" : "ggml-base.en.bin");
        if (!File.Exists(model) || !File.Exists(Path.Combine(directory, LibraryFileName)))
            throw new InvalidOperationException($"The bundled Whisper engine or {languageName} model is missing. Reinstall the complete ClipSpeak package.");
        try
        {
            _context = clipspeak_whisper_create_for_language(model, _language);
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            throw new InvalidOperationException("The bundled Whisper CPU engine could not be loaded. Reinstall the complete x64 ClipSpeak package.", ex);
        }
        if (_context == IntPtr.Zero) throw new InvalidOperationException($"Whisper could not load a compatible {languageName} model. Check available memory or reinstall ClipSpeak.");
    }

    /// <summary>Recognizes unchanged 16 kHz signed mono PCM, aborting on cancellation or timeout.</summary>
    public string Recognize(MemoryStream audio, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_context == IntPtr.Zero) throw new ObjectDisposedException(nameof(WhisperSpeechRecognizer));
        var bytes = audio.ToArray();
        var samples = new float[bytes.Length / 2];
        var hasSignal = false;
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = (short)(bytes[2 * i] | bytes[2 * i + 1] << 8) / 32768f;
            hasSignal |= samples[i] != 0;
        }
        if (!hasSignal) return "";
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        AbortCallback abort = () => token.IsCancellationRequested || timeout.IsCancellationRequested ? 1 : 0;
        var result = clipspeak_whisper_transcribe_language(_context, samples, samples.Length, Math.Clamp(Environment.ProcessorCount / 2, 1, 8), abort, _language);
        GC.KeepAlive(abort);
        token.ThrowIfCancellationRequested();
        if (timeout.IsCancellationRequested) throw new TimeoutException("Whisper recognition took too long. Try a shorter recording.");
        if (result != 0) throw new InvalidOperationException("Whisper could not recognize the recording. The clipboard was left unchanged.");
        var phrases = new List<string>();
        for (var i = 0; i < clipspeak_whisper_segments(_context); i++)
        {
            var text = Marshal.PtrToStringUTF8(clipspeak_whisper_text(_context, i))?.Trim();
            if (!string.IsNullOrWhiteSpace(text)) phrases.Add(text);
        }
        return string.Join(" ", phrases);
    }

    private static IntPtr ResolveLibrary(string name, Assembly assembly, DllImportSearchPath? searchPath) =>
        name == LibraryName ? NativeLibrary.Load(Path.Combine(AppContext.BaseDirectory, "Whisper", LibraryFileName)) : IntPtr.Zero;

    /// <summary>Releases the model and native recognition resources.</summary>
    public void Dispose()
    {
        if (_context == IntPtr.Zero) return;
        clipspeak_whisper_free(_context);
        _context = IntPtr.Zero;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int AbortCallback();
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)] private static extern IntPtr clipspeak_whisper_create_for_language([MarshalAs(UnmanagedType.LPWStr)] string path, [MarshalAs(UnmanagedType.LPUTF8Str)] string language);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] private static extern int clipspeak_whisper_transcribe_language(IntPtr context, float[] samples, int count, int threads, AbortCallback abort, [MarshalAs(UnmanagedType.LPUTF8Str)] string language);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] private static extern int clipspeak_whisper_segments(IntPtr context);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr clipspeak_whisper_text(IntPtr context, int segment);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] private static extern void clipspeak_whisper_free(IntPtr context);
}
