// Filters hash-like identifiers and encoded payloads before speech preparation removes symbols.
using System.Text.RegularExpressions;

namespace ClipSpeak;

internal static class SpeechNonWordFilter
{
    private static readonly Regex Tokens = new(@"(?:%[0-9A-Fa-f]{2})[^\s<>,;!?]*|\b[A-Za-z0-9]+(?:&#(?:x[0-9A-Fa-f]+|[0-9]+);)?", RegexOptions.Compiled);

    /// <summary>Replaces likely machine-generated tokens with spaces, preserving surrounding prose.</summary>
    public static string Filter(string text) => Tokens.Replace(text, match => IsNonWord(match.Value) ? " " : match.Value);

    private static bool IsNonWord(string token)
    {
        if (Regex.Matches(token, @"%[0-9A-Fa-f]{2}").Count >= 2) return true;
        var entity = token.IndexOf("&#", StringComparison.Ordinal);
        var value = entity >= 0 ? token[..entity] : token;
        if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return value.Length >= 6 && value.AsSpan(2).ToArray().All(Uri.IsHexDigit);
        var digits = value.Count(char.IsAsciiDigit);
        var letters = value.Count(char.IsAsciiLetter);
        if (value.Length >= 8 && letters > 0 && digits > 0 && value.All(Uri.IsHexDigit)) return true;
        if (value.Length >= 16 && value.All(Uri.IsHexDigit) && letters > 0) return true;

        // Several letter/digit transitions distinguish random identifiers from words with a year suffix.
        var transitions = 0;
        for (var i = 1; i < value.Length; i++)
            if (char.IsAsciiDigit(value[i]) != char.IsAsciiDigit(value[i - 1])) transitions++;
        if (value.Length >= 12 && digits >= 3 && letters >= 3 && transitions >= 4) return true;

        // Do not apply English vowel heuristics to Hebrew or other scripts.
        return value.Length >= 20 && letters == value.Length
            && value.Count(character => "aeiouAEIOU".Contains(character)) * 8 < value.Length;
    }
}
