// Groups speech text by language without separating neutral characters from words.
namespace ClipSpeak;

/// <summary>Identifies Hebrew and default-voice runs without changing the input text.</summary>
internal static class SpeechLanguageSegmenter
{
    /// <summary>Attaches neutral characters to the preceding language, or the first language for leading characters.</summary>
    public static IEnumerable<(string Text, bool IsHebrew)> Split(string text)
    {
        var start = 0;
        bool? currentLanguage = null;
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (!char.IsLetter(character))
            {
                continue;
            }

            var isHebrew = character is >= '\u0590' and <= '\u05FF'
                or >= '\uFB1D' and <= '\uFB4F';
            if (currentLanguage.HasValue && currentLanguage.Value != isHebrew)
            {
                yield return (text[start..index], currentLanguage.Value);
                start = index;
            }

            currentLanguage = isHebrew;
        }

        if (start < text.Length)
        {
            yield return (text[start..], currentLanguage ?? false);
        }
    }
}
