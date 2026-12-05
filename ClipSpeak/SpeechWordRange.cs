// Identifies a spoken word in the full prepared reading text.
namespace ClipSpeak;

/// <summary>A zero-based UTF-16 character offset and length within the complete reading text.</summary>
internal readonly record struct SpeechWordRange(int Start, int Length);
