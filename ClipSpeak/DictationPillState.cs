// Describes the floating dictation indicator's visible lifecycle.
namespace ClipSpeak;

/// <summary>Distinct user-visible recording, processing, and completion states.</summary>
internal enum DictationPillState
{
    Starting,
    Listening,
    Transcribing,
    Copying,
    Ready,
    Empty,
    Error,
    Idle,
    Inserted,
    ReadingAloud,
    PlaybackPaused
}
