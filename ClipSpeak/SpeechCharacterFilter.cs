// Filters optional emoji and decorative characters from text prepared for speech.
using System.Globalization;
using System.Text;

namespace ClipSpeak;

internal static class SpeechCharacterFilter
{
    /// <summary>Filters speech text according to the independent character options without changing the source.</summary>
    public static string Filter(string text, bool ignoreEmojis, bool ignoreSpecialCharacters)
    {
        if (!ignoreEmojis && !ignoreSpecialCharacters) return text;
        var result = new StringBuilder(text.Length);
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();
            var emoji = element.EnumerateRunes().Any(IsEmoji);
            if (emoji)
            {
                // Keep joined families, flags, skin tones and keycaps together.
                result.Append(ignoreEmojis ? " " : element);
                continue;
            }
            foreach (var rune in element.EnumerateRunes())
            {
                var category = Rune.GetUnicodeCategory(rune);
                var special = category is UnicodeCategory.MathSymbol or UnicodeCategory.CurrencySymbol
                    or UnicodeCategory.ModifierSymbol or UnicodeCategory.OtherSymbol
                    or UnicodeCategory.ConnectorPunctuation or UnicodeCategory.DashPunctuation
                    or UnicodeCategory.OpenPunctuation or UnicodeCategory.ClosePunctuation
                    or UnicodeCategory.InitialQuotePunctuation or UnicodeCategory.FinalQuotePunctuation
                    or UnicodeCategory.OtherPunctuation;
                var sentencePunctuation = ".,!?;:'\"-()\u2018\u2019\u201c\u201d\u2013\u2014\u2026".Contains(rune.ToString(), StringComparison.Ordinal);
                result.Append(ignoreSpecialCharacters && special && !sentencePunctuation ? " " : rune.ToString());
            }
        }
        return result.ToString();
    }

    private static bool IsEmoji(Rune rune) => rune.Value is
        >= 0x1F000 and <= 0x1FAFF or >= 0x2600 and <= 0x27BF
        or >= 0x2194 and <= 0x21FF or >= 0x2300 and <= 0x23FF
        or >= 0x2B00 and <= 0x2BFF or 0x00A9 or 0x00AE or 0x203C
        or 0x2049 or 0x20E3 or 0x2122 or 0x2139 or 0x3030 or 0x303D
        or 0x3297 or 0x3299;
}
