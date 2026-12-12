// Materializes clipboard formats before temporary selection copies replace their owner.
using System.Collections.Specialized;

namespace ClipSpeak;

/// <summary>Owns an independent clipboard backup for one selected-text capture.</summary>
internal sealed class SelectionClipboardSnapshot : IDisposable
{
    private const int RetryCount = 10;
    private readonly DataObject _data = new();
    private readonly List<IDisposable> _ownedCopies = new();
    private NativeSelectionClipboardSnapshot? _nativeSnapshot;
    private bool _empty = true;

    /// <summary>Copies original clipboard formats into memory; failure leaves the clipboard untouched.</summary>
    public static SelectionClipboardSnapshot? TryCapture()
    {
        for (var attempt = 0; attempt < RetryCount; attempt++)
        {
            var snapshot = new SelectionClipboardSnapshot();
            var formatIndex = 0;
            try
            {
                SelectionReadDiagnostics.Write("clipboard.backup.attempt", $"attempt={attempt + 1}");
                var sequence = GetClipboardSequenceNumber();
                var source = Clipboard.GetDataObject();
                SelectionReadDiagnostics.Write("clipboard.backup.object", $"present={source is not null}");
                if (source is not null)
                {
                    var formats = source.GetFormats(false);
                    // Embedded-object streams must retain their native representation; replaying them
                    // through a managed DataObject can crash OleFlushClipboard during restoration.
                    if (formats.Contains(DataFormats.MetafilePict)
                        || formats.Any(format => format is "Embed Source" or "Embedded Object" or "Link Source" or "Object Descriptor"))
                    {
                        SelectionReadDiagnostics.Write("clipboard.native.backup.begin", $"formats={formats.Length}");
                        var nativeSnapshot = NativeSelectionClipboardSnapshot.Capture(formats);
                        snapshot._nativeSnapshot = nativeSnapshot;
                        snapshot._ownedCopies.Add(nativeSnapshot);
                        formatIndex = formats.Length;
                    }
                    else foreach (var format in formats)
                    {
                        formatIndex++;
                        SelectionReadDiagnostics.Write("clipboard.format.read.begin", $"index={formatIndex}");
                        var value = source.GetData(format, false);
                        SelectionReadDiagnostics.Write("clipboard.format.read.end", $"index={formatIndex} present={value is not null} isCom={value is not null && Marshal.IsComObject(value)}");
                        // Some clipboard owners advertise plain text with no data. Preserve its
                        // empty-text meaning instead of preventing every subsequent selection copy.
                        if (value is null && format is "System.String" or "UnicodeText" or "Text" or "OEMText")
                            value = string.Empty;
                        if (value is null)
                            throw new ExternalException("A clipboard format is not ready to be backed up.");
                        var copy = snapshot.CopyValue(value);
                        SelectionReadDiagnostics.Write("clipboard.format.copied", $"index={formatIndex}");
                        snapshot._data.SetData(format, false, copy);
                        snapshot._empty = false;
                    }
                }
                if (GetClipboardSequenceNumber() != sequence)
                    throw new ExternalException("The clipboard changed while it was being backed up.");
                SelectionReadDiagnostics.Write("clipboard.backup.success", $"formats={formatIndex}");
                return snapshot;
            }
            catch (Exception ex) when (ex is ExternalException or ThreadStateException or IOException)
            {
                SelectionReadDiagnostics.Write("clipboard.backup.retry", $"attempt={attempt + 1} formatIndex={formatIndex}", ex);
                snapshot.Dispose();
                if (attempt + 1 < RetryCount) WaitForClipboard();
            }
        }
        SelectionReadDiagnostics.Write("clipboard.backup.exhausted");
        return null;
    }

    /// <summary>Restores every captured format, retrying temporary clipboard contention.</summary>
    public bool TryRestore()
    {
        for (var attempt = 0; attempt < RetryCount; attempt++)
        {
            try
            {
                SelectionReadDiagnostics.Write("clipboard.restore.attempt", $"attempt={attempt + 1} empty={_empty && _nativeSnapshot is null}");
                if (_nativeSnapshot is not null) _nativeSnapshot.Restore();
                else if (_empty) Clipboard.Clear();
                else Clipboard.SetDataObject(_data, true, 1, 0);
                return true;
            }
            catch (Exception ex) when (ex is ExternalException or ThreadStateException)
            {
                SelectionReadDiagnostics.Write("clipboard.restore.retry", $"attempt={attempt + 1}", ex);
                if (attempt + 1 < RetryCount) WaitForClipboard();
            }
        }
        SelectionReadDiagnostics.Write("clipboard.restore.exhausted");
        return false;
    }

    private object CopyValue(object value)
    {
        switch (value)
        {
            case Image image:
                var imageCopy = (Image)image.Clone();
                _ownedCopies.Add(imageCopy);
                return imageCopy;
            case Stream stream:
                var copy = new MemoryStream();
                var position = stream.CanSeek ? stream.Position : 0;
                try
                {
                    if (stream.CanSeek) stream.Position = 0;
                    stream.CopyTo(copy);
                    copy.Position = 0;
                    _ownedCopies.Add(copy);
                    return copy;
                }
                catch { copy.Dispose(); throw; }
                finally { if (stream.CanSeek) stream.Position = position; }
            case byte[] bytes: return bytes.ToArray();
            case string[] strings: return strings.ToArray();
            case StringCollection files:
                var fileCopy = new StringCollection();
                fileCopy.AddRange(files.Cast<string>().ToArray());
                return fileCopy;
            default:
                // A live COM object could become invalid as soon as the selection is copied.
                if (Marshal.IsComObject(value)) throw new ExternalException("Clipboard format could not be backed up independently.");
                return value;
        }
    }

    private static void WaitForClipboard()
    {
        Thread.Sleep(50);
        Application.DoEvents();
    }

    /// <summary>Releases cloned images and streams after clipboard restoration has been flushed.</summary>
    public void Dispose()
    {
        foreach (var copy in _ownedCopies) copy.Dispose();
        _ownedCopies.Clear();
    }

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();
}
