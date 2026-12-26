// Identifies the user's local dictation engine.
namespace ClipSpeak;

/// <summary>Available offline speech-to-text engines; values are persisted in settings.</summary>
internal enum SpeechRecognitionBackend
{
    Windows = 0,
    WhisperCpp = 1,
    IvritAi = 2
}
