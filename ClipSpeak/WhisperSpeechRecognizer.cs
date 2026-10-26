// Runs the bundled English Whisper model in process, using CPU and memory only.
using System.Reflection;
using System.Runtime.InteropServices;

namespace ClipSpeak;

/// <summary>Owns one native CPU-only Whisper context with no temporary audio or transcript files.</summary>
internal sealed class WhisperSpeechRecognizer : IDisposable
{
    private const string LibraryName = "ClipSpeak.Whisper";
    private IntPtr _context;
    private static string LibraryFileName => System.Runtime.Intrinsics.X86.Avx2.IsSupported ? "ClipSpeak.Whisper.Avx2.dll" : "ClipSpeak.Whisper.dll";

    static WhisperSpeechRecognizer()
    {
        NativeLibrary.SetDllImportResolver(typeof(WhisperSpeechRecognizer).Assembly, ResolveLibrary);
    }

    /// <summary>Loads the model packaged beside ClipSpeak; no network fallback is attempted.</summary>
    public WhisperSpeechRecognizer()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "Whisper");
        var model = Path.Combine(directory, "ggml-base.en.bin");
        if (!File.Exists(model) || !File.Exists(Path.Combine(directory, LibraryFileName)))
            throw new InvalidOperationException("The bundled Whisper engine or English model is missing. Reinstall the complete ClipSpeak package.");
        try
        {
            _context = clipspeak_whisper_create(model);
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            throw new InvalidOperationException("The bundled Whisper CPU engine could not be loaded. Reinstall the complete x64 ClipSpeak package.", ex);
        }
        if (_context == IntPtr.Zero) throw new InvalidOperationException("Whisper could not load its English model. Check available memory or reinstall ClipSpeak.");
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
        var result = clipspeak_whisper_transcribe(_context, samples, samples.Length, Math.Clamp(Environment.ProcessorCount / 2, 1, 8), abort);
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
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern IntPtr clipspeak_whisper_create([MarshalAs(UnmanagedType.LPWStr)] string path);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] private static extern int clipspeak_whisper_transcribe(IntPtr context, float[] samples, int count, int threads, AbortCallback abort);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] private static extern int clipspeak_whisper_segments(IntPtr context);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr clipspeak_whisper_text(IntPtr context, int segment);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] private static extern void clipspeak_whisper_free(IntPtr context);
}
