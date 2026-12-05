// Describes an installed Windows voice without retaining a live COM token.
namespace ClipSpeak;

/// <summary>A Windows speech token and the language advertised by its installed metadata.</summary>
internal sealed record InstalledSpeechVoice(string Id, string Name, string Language)
{
    public override string ToString() => Name;
}
