// Discovers offline Windows SAPI and OneCore voices without changing their registration.
using System.Globalization;
using System.Reflection;
using System.Security;
using Microsoft.Win32;

namespace ClipSpeak;

internal static class InstalledSpeechVoices
{
    /// <summary>Lists installed voice tokens and their supported language tags.</summary>
    public static IReadOnlyList<InstalledSpeechVoice> GetAvailableVoices()
    {
        var result = new List<InstalledSpeechVoice>();
        foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            foreach (var path in new[] { @"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens", @"SOFTWARE\Microsoft\Speech\Voices\Tokens" })
            {
                try
                {
                    using var voices = root.OpenSubKey(path);
                    if (voices is null) continue;
                    foreach (var name in voices.GetSubKeyNames().OrderByDescending(name => name.EndsWith("_Asaf", StringComparison.OrdinalIgnoreCase)))
                    {
                        using var voice = voices.OpenSubKey(name);
                        using var attributes = voice?.OpenSubKey("Attributes");
                        var languages = attributes?.GetValue("Language") as string;
                        if (languages is null) continue;
                        var description = attributes?.GetValue("Name") as string ?? voice?.GetValue(null) as string ?? name;
                        foreach (var languageId in languages.Split(';'))
                        {
                            if (!int.TryParse(languageId, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var id)) continue;
                            try
                            {
                                var culture = CultureInfo.GetCultureInfo(id);
                                result.Add(new InstalledSpeechVoice(root.Name + "\\" + path + "\\" + name, description, culture.Name));
                            }
                            catch (CultureNotFoundException) { }
                        }
                    }
                }
                catch (Exception exception) when (exception is SecurityException or UnauthorizedAccessException or IOException)
                {
                    // Optional or inaccessible voice registrations must not disable speech.
                }
            }
        }
        return result.DistinctBy(voice => (voice.Id, voice.Language)).ToArray();
    }

    /// <summary>Opens an installed voice token owned by the caller, or returns null if it was removed.</summary>
    public static object? OpenVoice(string id)
    {
        var tokenType = Type.GetTypeFromProgID("SAPI.SpObjectToken");
        if (tokenType is null) return null;
        object? token = null;
        try
        {
            token = Activator.CreateInstance(tokenType);
            tokenType.InvokeMember("SetId", BindingFlags.InvokeMethod, null, token, new object[] { id, string.Empty, false });
            return token;
        }
        catch (Exception exception) when (exception is COMException or TargetInvocationException)
        {
            if (token is not null) Marshal.FinalReleaseComObject(token);
            return null;
        }
    }

    /// <summary>Returns the preferred installed Hebrew token while preserving the existing Asaf preference.</summary>
    public static object? OpenHebrewVoice()
    {
        foreach (var voice in GetAvailableVoices().Where(voice => voice.Language.StartsWith("he", StringComparison.OrdinalIgnoreCase)))
        {
            var token = OpenVoice(voice.Id);
            if (token is not null) return token;
        }
        return null;
    }
}
