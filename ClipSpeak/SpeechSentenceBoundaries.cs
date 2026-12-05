// Finds sentence starts without changing the text offsets used by speech highlighting.
using System.Text.RegularExpressions;

namespace ClipSpeak;

internal static class SpeechSentenceBoundaries
{
    /// <summary>Returns sentence starts for English and Hebrew punctuation and paragraph breaks.</summary>
    public static int[] FindStarts(string text)
    {
        var starts = new List<int>();
        var first = 0;
        while (first < text.Length && char.IsWhiteSpace(text[first])) first++;
        if (first < text.Length) starts.Add(first);
        foreach (Match boundary in Regex.Matches(text, """(?:[.!?…׃]+["'”’»)}\]]*\s+|[\r\n]+)"""))
        {
            var next = boundary.Index + boundary.Length;
            while (next < text.Length && char.IsWhiteSpace(text[next])) next++;
            if (next < text.Length && (starts.Count == 0 || starts[^1] != next)) starts.Add(next);
        }
        return starts.ToArray();
    }
}
