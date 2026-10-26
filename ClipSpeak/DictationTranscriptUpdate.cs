// Describes committed words separately from a revisable live hypothesis.
namespace ClipSpeak;

/// <summary>A live transcript snapshot; only finalized chunks may be typed elsewhere.</summary>
internal sealed record DictationTranscriptUpdate(string FinalizedText, string ProvisionalText)
{
    /// <summary>Combines the committed transcript and its current draft for display.</summary>
    public string Text => string.Join(" ", new[] { FinalizedText, ProvisionalText }.Where(text => !string.IsNullOrWhiteSpace(text)));
}
