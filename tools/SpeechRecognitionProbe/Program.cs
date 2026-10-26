// Probes the installed desktop recognizer without saving speech or contacting a service.
global using System.Windows.Forms;
using System.Reflection;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Speech.AudioFormat;
using System.Speech.Recognition;

Console.WriteLine($"OS: {Environment.OSVersion}; process: {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}");
var inputCount = AudioDeviceInfo.waveInGetNumDevs();
Console.WriteLine($"WinMM recording inputs: {inputCount}");
for (uint id = 0; id < inputCount; id++)
{
    if (AudioDeviceInfo.waveInGetDevCapsW(new UIntPtr(id), out var caps, (uint)Marshal.SizeOf<AudioDeviceInfo.Capabilities>()) == 0)
        Console.WriteLine($"Available input {id}: {caps.Name}");
}
ReportPreferredInput("Multimedia default", 0x2015); // DRVM_MAPPER_PREFERRED_GET
ReportPreferredInput("Communications default", 0x2017); // DRVM_MAPPER_CONSOLEVOICECOM_GET
var installed = SpeechRecognitionEngine.InstalledRecognizers();
foreach (var info in installed)
{
    Console.WriteLine($"Recognizer: {info.Id}, {info.Culture.Name}");
}

Console.WriteLine($"Windows UI culture: {CultureInfo.CurrentUICulture.Name}");
// Match ClipSpeak's selection so a diagnostic does not silently test another engine.
var english = installed.Where(info => info.Culture.TwoLetterISOLanguageName == "en")
    .OrderByDescending(info => info.Culture.Name == CultureInfo.CurrentUICulture.Name)
    .ThenByDescending(info => info.Culture.Name == "en-US")
    .ThenBy(info => info.Id, StringComparer.Ordinal)
    .FirstOrDefault();
if (english is null)
{
    Console.Error.WriteLine("No installed English desktop recognizer.");
    return 1;
}

try
{
    using var engine = new SpeechRecognitionEngine(english);
    engine.LoadGrammar(new DictationGrammar());
    Console.WriteLine($"Selected recognizer (same rule as ClipSpeak): {english.Id}, {english.Culture.Name}");
    Console.WriteLine("English engine and dictation grammar loaded.");
    if (args.Contains("--check"))
    {
        return MicrophoneAccuracyCheck.Run(english, ReportDevice, ReportSignal);
    }
    if (args.Contains("--self-test"))
    {
        var captureType = typeof(ClipSpeak.MicrophoneCapture);
        var waveFormat = captureType.GetNestedType("WaveFormat", BindingFlags.NonPublic)!;
        var waveHeader = captureType.GetNestedType("WaveHeader", BindingFlags.NonPublic)!;
        if (Marshal.SizeOf(waveFormat) != 18 || Marshal.SizeOf(waveHeader) != (IntPtr.Size == 8 ? 48 : 32)
            || Marshal.OffsetOf(waveFormat, "BitsPerSample").ToInt32() != 14
            || Marshal.OffsetOf(waveHeader, "BytesRecorded").ToInt32() != IntPtr.Size + 4)
            throw new InvalidOperationException("Native audio structure layout mismatch.");
        Console.WriteLine("Native PCM format and buffer layouts verified.");
        var samplesPassed = true;
        foreach (var expected in new[] { "This is a test of offline speech recognition.", "Hi this is a test one two three.", "Can you hear me now?", "Tell me what you hear this is a test one two three." })
        {
            using var audio = new MemoryStream();
            var format = new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono);
            using (var voice = new System.Speech.Synthesis.SpeechSynthesizer())
            {
                voice.SetOutputToAudioStream(audio, format);
                voice.Speak(expected);
            }
            using var captured = VerifyBufferDrain(audio.ToArray());
            using (var playback = MicrophoneAccuracyCheck.BuildWave(audio.ToArray()))
            using (var reader = new BinaryReader(playback))
            {
                playback.Position = 24;
                if (reader.ReadInt32() != 16000 || reader.ReadInt32() != 32000
                    || reader.ReadInt16() != 2 || reader.ReadInt16() != 16
                    || playback.Length != audio.Length + 44)
                    throw new InvalidOperationException("Memory playback WAV format mismatch.");
                playback.Position = 44;
                if (!reader.ReadBytes((int)audio.Length).SequenceEqual(audio.ToArray()))
                    throw new InvalidOperationException("Playback changed PCM samples.");
            }
            using var sampleEngine = new SpeechRecognitionEngine(english);
            sampleEngine.LoadGrammar(new DictationGrammar());
            sampleEngine.InitialSilenceTimeout = TimeSpan.Zero;
            sampleEngine.BabbleTimeout = TimeSpan.Zero;
            var recognize = typeof(ClipSpeak.SpeechRecognitionService).GetMethod("RecognizeAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
            var actual = ((Task<string>)recognize.Invoke(null, new object[] { sampleEngine, captured, CancellationToken.None })!).GetAwaiter().GetResult();
            Console.WriteLine($"Known synthesized input: {expected}");
            Console.WriteLine($"Production recognition: {actual}");
            var wordErrorRate = WordErrorRate(expected, actual);
            Console.WriteLine($"Known-sample word error rate (number formatting normalized): {wordErrorRate:P1}");
            if (wordErrorRate > 0.25) samplesPassed = false;
        }
        Console.WriteLine("Memory playback header, duration, and PCM bytes verified; physical capture/playback still require a real device.");
        return samplesPassed ? 0 : 2;
    }
    if (args.Contains("--capture"))
    {
        using var capture = new ClipSpeak.MicrophoneCapture();
        ReportDevice(capture);
        capture.Start();
        Thread.Sleep(500);
        using var pcm = capture.Stop();
        Console.WriteLine($"Default microphone captured {pcm.Length} bytes in memory and was released.");
        ReportSignal(pcm);
        return pcm.Length > 0 ? 0 : 2;
    }
    if (args.Contains("--diagnose"))
    {
        using var capture = new ClipSpeak.MicrophoneCapture();
        ReportDevice(capture);
        capture.Start();
        var started = Environment.TickCount64;
        Console.WriteLine("Recording the Windows default recording input at 16000 Hz, 16-bit mono. Speak, then press Enter (maximum 30 seconds). No playback, transcription, or saved audio.");
        var input = Task.Run(() => Console.ReadLine());
        _ = Task.WhenAny(input, Task.Delay(TimeSpan.FromSeconds(30))).GetAwaiter().GetResult();
        using var pcm = capture.Stop();
        Console.WriteLine($"Wall duration: {(Environment.TickCount64 - started) / 1000.0:F2} seconds.");
        ReportSignal(pcm);
        return 0;
    }
    if (!args.Contains("--microphone"))
    {
        Console.WriteLine("Use --microphone for an interactive default-input/stop test.");
        return 0;
    }

    using var completed = new ManualResetEventSlim();
    engine.SpeechRecognized += (_, e) => Console.WriteLine($"{DateTime.UtcNow:O} Final phrase ({e.Result.Text.Length} characters; content omitted)");
    engine.RecognizeCompleted += (_, e) =>
    {
        Console.WriteLine($"{DateTime.UtcNow:O} Completed: cancelled={e.Cancelled}, error={e.Error?.GetType().Name}");
        completed.Set();
    };
    engine.SetInputToDefaultAudioDevice();
    engine.RecognizeAsync(RecognizeMode.Multiple);
    Console.WriteLine("Listening. Press Enter to request graceful stop.");
    Console.ReadLine();
    Console.WriteLine($"{DateTime.UtcNow:O} Stop requested");
    engine.RecognizeAsyncStop();
    if (!completed.Wait(TimeSpan.FromSeconds(10)))
    {
        engine.RecognizeAsyncCancel();
        Console.Error.WriteLine("Graceful stop exceeded 10 seconds; cancelled.");
        return 2;
    }
    engine.SetInputToNull();
    Console.WriteLine("Microphone released.");
    return 0;
}

catch (Exception ex)
{
    Console.Error.WriteLine($"Probe failed: {ex.GetType().Name}: {ex.Message}");
    return 1;
}

// Summarizes only signal measurements; recorded speech is never printed or saved.
static void ReportSignal(MemoryStream pcm)
{
    var bytes = pcm.ToArray();
    double squareSum = 0;
    var peak = 0;
    var clipped = 0;
    for (var i = 0; i + 1 < bytes.Length; i += 2)
    {
        var sample = (short)(bytes[i] | bytes[i + 1] << 8);
        var magnitude = Math.Abs((int)sample);
        peak = Math.Max(peak, magnitude);
        squareSum += (double)sample * sample;
        if (magnitude >= 32760) clipped++;
    }
    var count = bytes.Length / 2;
    var rms = count == 0 ? 0 : Math.Sqrt(squareSum / count) / 32768;
    Console.WriteLine($"PCM duration: {bytes.Length / 32000.0:F2}s; peak: {peak / 32768.0:P1}; RMS: {(rms == 0 ? double.NegativeInfinity : 20 * Math.Log10(rms)):F1} dBFS; clipped: {(count == 0 ? 0 : (double)clipped / count):P2}.");
}

static void ReportDevice(ClipSpeak.MicrophoneCapture capture)
{
    var device = (IntPtr)typeof(ClipSpeak.MicrophoneCapture).GetField("_device", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(capture)!;
    if (AudioDeviceInfo.waveInGetID(device, out var id) == 0
        && AudioDeviceInfo.waveInGetDevCapsW(new UIntPtr(id), out var caps, (uint)Marshal.SizeOf<AudioDeviceInfo.Capabilities>()) == 0)
        Console.WriteLine(id == uint.MaxValue
            ? "Opened input reports Windows Sound Mapper; this driver does not expose the resolved physical device through waveInGetID. Compare available/preferred inputs above."
            : $"Actual recording input: {caps.Name} (WinMM device {id}).");
}

static void ReportPreferredInput(string role, uint message)
{
    if (AudioDeviceInfo.waveInMessage(new IntPtr(-1), message, out var id, out _) == 0
        && id != uint.MaxValue
        && AudioDeviceInfo.waveInGetDevCapsW(new UIntPtr(id), out var caps, (uint)Marshal.SizeOf<AudioDeviceInfo.Capabilities>()) == 0)
        Console.WriteLine($"{role} input: {caps.Name} (WinMM device {id}).");
    else Console.WriteLine($"{role} input: unavailable from the WinMM mapper query.");
}

static double WordErrorRate(string expected, string actual)
{
    static string[] Words(string text) => System.Text.RegularExpressions.Regex.Matches(
        System.Text.RegularExpressions.Regex.Replace(text.ToLowerInvariant(), @"\b123\b", "one two three"), @"[a-z0-9]+")
        .Select(match => match.Value).ToArray();
    var reference = Words(expected);
    var result = Words(actual);
    var distance = new int[reference.Length + 1, result.Length + 1];
    for (var i = 0; i <= reference.Length; i++) distance[i, 0] = i;
    for (var j = 0; j <= result.Length; j++) distance[0, j] = j;
    for (var i = 1; i <= reference.Length; i++)
        for (var j = 1; j <= result.Length; j++)
            distance[i, j] = Math.Min(Math.Min(distance[i - 1, j] + 1, distance[i, j - 1] + 1),
                distance[i - 1, j - 1] + (reference[i - 1] == result[j - 1] ? 0 : 1));
    return (double)distance[reference.Length, result.Length] / reference.Length;
}

// Exercises the production drain with known PCM, including a short final buffer.
static MemoryStream VerifyBufferDrain(byte[] expected)
{
    var type = typeof(ClipSpeak.MicrophoneCapture);
    var headerType = type.GetNestedType("WaveHeader", BindingFlags.NonPublic)!;
    var capture = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);
    using var output = new MemoryStream();
    var pending = new Queue<IntPtr>();
    type.GetField("_audio", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(capture, output);
    type.GetField("_pendingBuffers", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(capture, pending);
    var allocated = new List<(IntPtr Header, IntPtr Data)>();
    try
    {
        for (var offset = 0; offset < expected.Length; offset += 3200)
        {
            var count = Math.Min(3200, expected.Length - offset);
            var data = Marshal.AllocHGlobal(3200);
            var header = Marshal.AllocHGlobal(Marshal.SizeOf(headerType));
            allocated.Add((header, data));
            Marshal.Copy(expected, offset, data, count);
            Marshal.Copy(new byte[Marshal.SizeOf(headerType)], 0, header, Marshal.SizeOf(headerType));
            Marshal.WriteIntPtr(header, data);
            Marshal.WriteInt32(header, Marshal.OffsetOf(headerType, "BufferLength").ToInt32(), 3200);
            Marshal.WriteInt32(header, Marshal.OffsetOf(headerType, "BytesRecorded").ToInt32(), count);
            Marshal.WriteInt32(header, Marshal.OffsetOf(headerType, "Flags").ToInt32(), 1);
            pending.Enqueue(header);
        }
        type.GetMethod("DrainCompletedBuffers", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(capture, null);
        if (!output.ToArray().SequenceEqual(expected) || pending.Count != 0)
            throw new InvalidOperationException("Capture reordered or truncated known PCM buffers.");
        // A coalesced or duplicate notification must not append the same data again.
        type.GetMethod("DrainCompletedBuffers", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(capture, null);
        if (output.Length != expected.Length) throw new InvalidOperationException("Capture duplicated audio.");
        Console.WriteLine("Production buffer drain preserved known PCM byte-for-byte; duplicate drain was empty.");
        return new MemoryStream(output.ToArray(), writable: false);
    }
    finally
    {
        foreach (var allocation in allocated)
        {
            Marshal.FreeHGlobal(allocation.Header);
            Marshal.FreeHGlobal(allocation.Data);
        }
    }
}

// Diagnostic-only interop identifies the mapper-selected input without changing it.
static class AudioDeviceInfo
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct Capabilities
    {
        public ushort Manufacturer, Product;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        public uint Formats;
        public ushort Channels, Reserved;
    }

    [DllImport("winmm.dll")] internal static extern uint waveInGetID(IntPtr device, out uint id);
    [DllImport("winmm.dll")] internal static extern uint waveInGetNumDevs();
    [DllImport("winmm.dll")] internal static extern uint waveInMessage(IntPtr device, uint message, out uint id, out uint flags);
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] internal static extern uint waveInGetDevCapsW(UIntPtr id, out Capabilities caps, uint size);
}
