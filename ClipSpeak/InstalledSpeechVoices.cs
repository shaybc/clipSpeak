// Opens installed offline Hebrew voice tokens, including Windows OneCore voices.
using System.Globalization;
using System.Reflection;
using System.Security;
using Microsoft.Win32;

namespace ClipSpeak;

/// <summary>Finds Hebrew voices without copying or modifying Windows voice registration.</summary>
internal static class InstalledSpeechVoices
{
    /// <summary>Returns a Hebrew SAPI token owned by the caller, or null when none can be opened.</summary>
    public static object? OpenHebrewVoice()
    {
        var tokenType = Type.GetTypeFromProgID("SAPI.SpObjectToken");
        if (tokenType is null)
        {
            return null;
        }

        foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            foreach (var path in new[] { @"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens", @"SOFTWARE\Microsoft\Speech\Voices\Tokens" })
            {
                try
                {
                    using var voices = root.OpenSubKey(path);
                    if (voices is null)
                    {
                        continue;
                    }

                    // Prefer Asaf when multiple Hebrew voices are installed.
                    foreach (var name in voices.GetSubKeyNames().OrderByDescending(name => name.EndsWith("_Asaf", StringComparison.OrdinalIgnoreCase)))
                    {
                        using var attributes = voices.OpenSubKey(name + @"\Attributes");
                        var languages = attributes?.GetValue("Language") as string;
                        if (languages is null || !languages.Split(';').Any(IsHebrewLanguage))
                        {
                            continue;
                        }

                        object? token = null;
                        try
                        {
                            token = Activator.CreateInstance(tokenType);
                            tokenType.InvokeMember("SetId", BindingFlags.InvokeMethod, null, token,
                                new object[] { root.Name + "\\" + path + "\\" + name, string.Empty, false });
                            return token;
                        }
                        catch (Exception exception) when (exception is COMException or TargetInvocationException)
                        {
                            if (token is not null)
                            {
                                Marshal.FinalReleaseComObject(token);
                            }
                        }
                    }
                }
                catch (Exception exception) when (exception is SecurityException or UnauthorizedAccessException or IOException)
                {
                    // An inaccessible optional voice must not disable existing English speech.
                }
            }
        }

        return null;
    }

    private static bool IsHebrewLanguage(string language)
    {
        return int.TryParse(language, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var languageId)
            && (languageId & 0x3FF) == 0x0D;
    }
}
