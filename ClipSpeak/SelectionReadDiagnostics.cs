// Records selection capture stages without recording selected text or clipboard contents.
namespace ClipSpeak;

/// <summary>Writes bounded local troubleshooting logs; logging failures never interrupt reading.</summary>
internal static class SelectionReadDiagnostics
{
    private const long MaximumLogBytes = 1024 * 1024;
    private static readonly object FileLock = new();
    private static int _nextRequest;
    [ThreadStatic] private static int _request;
    [ThreadStatic] private static long _started;

    /// <summary>Gets the selection log path beside existing diagnostic recordings.</summary>
    public static string LogPath => Path.Combine(AppSettings.SettingsDirectory, "Diagnostics", "selected-text.log");

    /// <summary>Correlates synchronous capture stages, preserving context during UI reentrancy.</summary>
    public static IDisposable Begin(IntPtr targetWindow) => new RequestScope(targetWindow);

    /// <summary>Records a stage only while a selected-text request is active on this thread.</summary>
    public static void Write(string stage, string details = "", Exception? error = null)
    {
        if (_request != 0) Record(stage, details, error);
    }

    /// <summary>Records lifecycle or dispatch metadata without exception messages or text payloads.</summary>
    public static void Record(string stage, string details = "", Exception? error = null)
    {
        try
        {
            var elapsed = _request == 0 ? 0 : Environment.TickCount64 - _started;
            var exception = error is null ? string.Empty
                : $" exception={error.GetType().FullName} hresult=0x{error.HResult:X8} method={error.TargetSite?.Name}";
            var line = $"{DateTimeOffset.UtcNow:O} pid={Environment.ProcessId} thread={Environment.CurrentManagedThreadId} request={_request} elapsedMs={elapsed} {stage} {details}{exception}{Environment.NewLine}";
            lock (FileLock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                if (File.Exists(LogPath) && new FileInfo(LogPath).Length >= MaximumLogBytes)
                    File.Move(LogPath, LogPath + ".previous", overwrite: true);
                File.AppendAllText(LogPath, line);
            }
        }
        catch
        {
            // Diagnostics must not change selection capture or surface another error dialog.
        }
    }

    private sealed class RequestScope : IDisposable
    {
        private readonly int _previousRequest = _request;
        private readonly long _previousStarted = _started;

        public RequestScope(IntPtr targetWindow)
        {
            _request = Interlocked.Increment(ref _nextRequest);
            _started = Environment.TickCount64;
            Write("request.begin", $"target=0x{targetWindow.ToInt64():X} foreground=0x{ForegroundWindow.Current.ToInt64():X} parentRequest={_previousRequest}");
        }

        public void Dispose()
        {
            Write("request.end");
            _request = _previousRequest;
            _started = _previousStarted;
        }
    }
}
