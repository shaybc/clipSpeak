// Identifies the user's local dictation engine.
namespace ClipSpeak;

/// <summary>Available offline English speech-to-text engines; values are persisted in settings.</summary>
internal enum SpeechRecognitionBackend
{
    Windows = 0,
    WhisperCpp = 1
}
