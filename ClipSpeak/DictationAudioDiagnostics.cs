// Saves only the latest explicitly enabled diagnostic recording.
using System.Text;

namespace ClipSpeak;

/// <summary>Writes unchanged recognition PCM into a local troubleshooting WAV.</summary>
internal static class DictationAudioDiagnostics
{
    /// <summary>Gets the stable path of the latest opted-in recording.</summary>
    public static string RecordingPath => Path.Combine(AppSettings.SettingsDirectory, "Diagnostics", "latest-dictation.wav");

    /// <summary>Saves 16 kHz, 16-bit mono PCM without changing its position or bytes.</summary>
    /// <remarks>Failure returns an error instead of interrupting recognition. Only a completed WAV replaces the previous recording.</remarks>
    public static bool TrySave(MemoryStream audio, string path, out string? error)
    {
        error = null;
        string? temporaryPath = null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            temporaryPath = path + ".tmp";
            using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new BinaryWriter(stream, Encoding.ASCII))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(checked(36 + (int)audio.Length));
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((ushort)1);
                writer.Write((ushort)1);
                writer.Write(16000);
                writer.Write(32000);
                writer.Write((ushort)2);
                writer.Write((ushort)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(checked((int)audio.Length));
                audio.WriteTo(stream);
            }
            File.Move(temporaryPath, path, overwrite: true);
            temporaryPath = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            error = "Could not save diagnostic audio. Dictation continues; any existing WAV is from an earlier session.";
            return false;
        }
        finally
        {
            if (temporaryPath is not null)
            {
                try { File.Delete(temporaryPath); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
            }
        }
    }
}
