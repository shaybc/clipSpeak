// Preserves native clipboard representations when a metafile cannot be read by Windows Forms.
using System.Runtime.InteropServices.ComTypes;

namespace ClipSpeak;

/// <summary>Owns independent native clipboard handles, including nested metafiles and embedded-object bytes.</summary>
internal sealed class NativeSelectionClipboardSnapshot : IDisposable
{
    private readonly List<(ushort Format, IntPtr Handle)> _formats = new();

    /// <summary>Duplicates the advertised content formats without replacing any clipboard data.</summary>
    public static NativeSelectionClipboardSnapshot Capture(string[] formats)
    {
        var snapshot = new NativeSelectionClipboardSnapshot();
        if (!OpenClipboard(IntPtr.Zero)) throw ClipboardError("open for native backup");
        try
        {
            foreach (var name in formats)
            {
                var format = checked((ushort)DataFormats.GetFormat(name).Id);
                if (format == 128) throw new ExternalException("Owner-rendered clipboard data cannot be backed up independently.");
                var source = GetClipboardData(format);
                if (source == IntPtr.Zero) throw ClipboardError("read native format");
                snapshot._formats.Add((format, Duplicate(source, format)));
                SelectionReadDiagnostics.Write("clipboard.native.format.backedUp", $"formatId={format}");
            }
            return snapshot;
        }
        catch { snapshot.Dispose(); throw; }
        finally { CloseClipboard(); }
    }

    /// <summary>Restores all content formats together; Windows receives new copies and the backup remains reusable.</summary>
    public void Restore()
    {
        var owner = new NativeWindow();
        owner.CreateHandle(new CreateParams());
        try
        {
            if (!OpenClipboard(owner.Handle)) throw ClipboardError("open for native restoration");
            try
            {
                if (!EmptyClipboard()) throw ClipboardError("clear for native restoration");
                foreach (var format in _formats)
                {
                    var copy = Duplicate(format.Handle, format.Format);
                    if (SetClipboardData(format.Format, copy) == IntPtr.Zero)
                    {
                        var error = Marshal.GetLastWin32Error();
                        Release(copy, format.Format);
                        SelectionReadDiagnostics.Write("clipboard.native.set.failed", $"formatId={format.Format} win32Error={error}");
                        throw new ExternalException("Could not restore a native clipboard format.");
                    }
                    // Windows owns the restored copy. The independent backup remains ours.
                }
                SelectionReadDiagnostics.Write("clipboard.native.restore.success", $"formats={_formats.Count}");
            }
            finally { CloseClipboard(); }
        }
        finally { owner.DestroyHandle(); }
    }

    private static IntPtr Duplicate(IntPtr source, ushort format)
    {
        var nativeFormat = format switch { 130 => (ushort)2, 131 => (ushort)3, 142 => (ushort)14, _ => format };
        var duplicate = nativeFormat == 14 ? CopyEnhMetaFile(source, null) : OleDuplicateData(source, nativeFormat, 0);
        if (duplicate == IntPtr.Zero) throw ClipboardError("duplicate native format");
        return duplicate;
    }

    private static ExternalException ClipboardError(string operation)
    {
        SelectionReadDiagnostics.Write("clipboard.native.failed", $"operation={operation} win32Error={Marshal.GetLastWin32Error()}");
        return new ExternalException("Could not " + operation + ".");
    }

    private static void Release(IntPtr handle, ushort format)
    {
        var medium = new STGMEDIUM
        {
            tymed = format switch
            {
                2 or 9 or 130 => TYMED.TYMED_GDI,
                3 or 131 => TYMED.TYMED_MFPICT,
                14 or 142 => TYMED.TYMED_ENHMF,
                _ => TYMED.TYMED_HGLOBAL
            },
            unionmember = handle
        };
        ReleaseStgMedium(ref medium);
    }

    /// <summary>Releases private handles without freeing the copies now owned by Windows.</summary>
    public void Dispose()
    {
        foreach (var format in _formats) Release(format.Handle, format.Format);
        _formats.Clear();
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenClipboard(IntPtr window);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseClipboard();
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyClipboard();
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetClipboardData(uint format);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClipboardData(uint format, IntPtr data);
    [DllImport("ole32.dll", SetLastError = true)]
    private static extern IntPtr OleDuplicateData(IntPtr source, ushort format, uint flags);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CopyEnhMetaFile(IntPtr source, string? filename);
    [DllImport("ole32.dll")]
    private static extern void ReleaseStgMedium(ref STGMEDIUM medium);
}
