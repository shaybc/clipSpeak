// Owns bounded, memory-only capture from the Windows default microphone.
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ClipSpeak;

/// <summary>Records mono PCM until stopped, without creating an audio file.</summary>
internal sealed class MicrophoneCapture : IDisposable
{
    private const int BufferSize = 3200;
    private const int MaximumBytes = 16000 * 2 * 60 * 10;
    private readonly object _gate = new();
    private readonly MemoryStream _audio = new();
    private readonly MicrophoneActivityDetector _activity = new();
    private readonly List<(IntPtr Header, IntPtr Data)> _buffers = [];
    private readonly AutoResetEvent _bufferReady = new(false);
    private readonly Queue<IntPtr> _pendingBuffers = new();
    private Thread? _bufferThread;
    private IntPtr _device;
    private bool _recording;
    private bool _closing;
    private string? _error;

    /// <summary>Opens the current default input device at 16 kHz, 16-bit mono.</summary>
    public MicrophoneCapture()
    {
        var format = new WaveFormat { FormatTag = 1, Channels = 1, SamplesPerSecond = 16000, AverageBytesPerSecond = 32000, BlockAlign = 2, BitsPerSample = 16 };
        try
        {
            // CALLBACK_EVENT avoids invoking wave APIs from a native audio callback,
            // which WinMM explicitly forbids because it can deadlock the driver.
            Check(waveInOpen(out _device, uint.MaxValue, ref format, _bufferReady.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000));
            for (var i = 0; i < 4; i++)
            {
                var data = Marshal.AllocHGlobal(BufferSize);
                var header = Marshal.AllocHGlobal(Marshal.SizeOf<WaveHeader>());
                _buffers.Add((header, data));
                Marshal.StructureToPtr(new WaveHeader { Data = data, BufferLength = BufferSize }, header, false);
                Check(waveInPrepareHeader(_device, header, Marshal.SizeOf<WaveHeader>()));
                Check(waveInAddBuffer(_device, header, Marshal.SizeOf<WaveHeader>()));
                _pendingBuffers.Enqueue(header);
            }
            _bufferThread = new Thread(ProcessBuffers) { IsBackground = true, Name = "ClipSpeak microphone buffers" };
            _bufferThread.Start();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Begins capture after the start cue has finished.</summary>
    public void Start()
    {
        lock (_gate) _recording = true;
        Check(waveInStart(_device));
    }

    private void ProcessBuffers()
    {
        try
        {
            while (true)
            {
                _bufferReady.WaitOne();
                lock (_gate)
                {
                    DrainCompletedBuffers();
                    if (_closing) return;
                }
            }
        }
        catch
        {
            lock (_gate)
            {
                _error = "Microphone capture failed.";
                _recording = false;
            }
        }
    }

    private void DrainCompletedBuffers()
    {
        // Event notifications may coalesce. Drain every completed buffer in submission
        // order, including the partial final buffer returned by waveInReset.
        while (_pendingBuffers.TryPeek(out var headerPointer))
        {
            var header = Marshal.PtrToStructure<WaveHeader>(headerPointer);
            if ((header.Flags & 1) == 0) return; // WHDR_DONE
            _pendingBuffers.Dequeue();
            if (header.BytesRecorded > header.BufferLength || header.BytesRecorded % 2 != 0)
                throw new InvalidOperationException("Invalid PCM buffer returned by the microphone.");
            if (_audio.Length + header.BytesRecorded > MaximumBytes)
            {
                _error = "Dictation reached the ten-minute limit. Stop and start a shorter recording.";
                _recording = false;
            }
            else if (header.BytesRecorded > 0)
            {
                var bytes = new byte[header.BytesRecorded];
                Marshal.Copy(header.Data, bytes, 0, bytes.Length);
                _audio.Write(bytes);
                _activity.Update(bytes, Environment.TickCount64);
            }
            if (_recording)
            {
                Check(waveInAddBuffer(_device, headerPointer, Marshal.SizeOf<WaveHeader>()));
                _pendingBuffers.Enqueue(headerPointer);
            }
        }
    }

    /// <summary>Reports a capture failure or recording limit without exposing audio.</summary>
    public string? Error { get { lock (_gate) return _error; } }

    /// <summary>Reports recent microphone activity for the recording indicator.</summary>
    public bool HasActivity { get { lock (_gate) return _activity.HasActivity; } }

    /// <summary>Reports the latest measured microphone volume for display only.</summary>
    public double Level { get { lock (_gate) return _activity.Level; } }

    /// <summary>Copies captured PCM for a streaming reader without interrupting the device.</summary>
    public byte[] Snapshot(int startByte = 0)
    {
        lock (_gate)
        {
            if (startByte < 0 || startByte > _audio.Length) throw new ArgumentOutOfRangeException(nameof(startByte));
            var bytes = new byte[(int)_audio.Length - startByte];
            Buffer.BlockCopy(_audio.GetBuffer(), startByte, bytes, 0, bytes.Length);
            return bytes;
        }
    }

    /// <summary>Stops input and returns the captured PCM in memory.</summary>
    public MemoryStream Stop()
    {
        CloseDevice();
        lock (_gate)
        {
            if (_error is not null) throw new InvalidOperationException(_error);
            return new MemoryStream(_audio.ToArray(), writable: false);
        }
    }

    private void CloseDevice()
    {
        if (_device == IntPtr.Zero) return;
        lock (_gate) _recording = false;
        // Stop requeuing before reset; drain returned data before releasing native memory.
        Check(waveInReset(_device));
        lock (_gate) _closing = true;
        _bufferReady.Set();
        _bufferThread?.Join();
        foreach (var buffer in _buffers)
        {
            waveInUnprepareHeader(_device, buffer.Header, Marshal.SizeOf<WaveHeader>());
            Marshal.FreeHGlobal(buffer.Header);
            Marshal.FreeHGlobal(buffer.Data);
        }
        _buffers.Clear();
        waveInClose(_device);
        _device = IntPtr.Zero;
        GC.KeepAlive(_bufferReady);
    }

    /// <summary>Releases microphone resources and discards captured audio.</summary>
    public void Dispose()
    {
        CloseDevice();
        _bufferReady.Dispose();
        _audio.Dispose();
    }

    private static void Check(uint result)
    {
        if (result != 0) throw new Win32Exception((int)result, $"Could not use the default microphone (audio error {result}). Check desktop microphone permissions and the default input device.");
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct WaveFormat
    {
        public ushort FormatTag, Channels;
        public uint SamplesPerSecond, AverageBytesPerSecond;
        public ushort BlockAlign, BitsPerSample, ExtraSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHeader
    {
        public IntPtr Data;
        public uint BufferLength, BytesRecorded;
        public IntPtr User;
        public uint Flags, Loops;
        public IntPtr Next, Reserved;
    }

    [DllImport("winmm.dll")] private static extern uint waveInOpen(out IntPtr device, uint deviceId, ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);
    [DllImport("winmm.dll")] private static extern uint waveInPrepareHeader(IntPtr device, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern uint waveInUnprepareHeader(IntPtr device, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern uint waveInAddBuffer(IntPtr device, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern uint waveInStart(IntPtr device);
    [DllImport("winmm.dll")] private static extern uint waveInReset(IntPtr device);
    [DllImport("winmm.dll")] private static extern uint waveInClose(IntPtr device);
}
