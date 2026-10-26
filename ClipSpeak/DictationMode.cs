// Stores the mutually exclusive dictation delivery choice.
namespace ClipSpeak;

/// <summary>Values are persisted; clipboard-at-end preserves existing settings behavior.</summary>
internal enum DictationMode
{
    ClipboardAtEnd = 0,
    LivePreviewAndClipboard = 1,
    FocusedApplicationAtEnd = 2,
    LiveFocusedApplication = 3
}
