using System.Net;
using System.Text.RegularExpressions;

namespace ClipSpeak;

internal static class SpeechTextSanitizer
{
    private const string UrlReplacement = "HTTP URL";

    private static readonly Regex HtmlAnchorRegex = new(
        @"<a\b[^>]*\bhref\s*=\s*(?:""[^""]*""|'[^']*'|[^\s>]+)[^>]*>(?<text>.*?)</a>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex MarkdownLinkRegex = new(
        @"(?<!!)\[(?<text>[^\]\r\n]*)\]\(\s*(?:(?:https?://|www\.|file:///|[A-Za-z]:[\\/]|\\\\|/)[^)]*)(?:\s+""[^""]*"")?\s*\)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex MarkdownAutolinkRegex = new(
        @"<\s*(?:https?://|www\.)[^\s>]+\s*>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex FileUriRegex = new(
        @"<?\bfile:///(?<path>[^\s<>""']*[\\/](?<file>[^\\/\s<>""']+\.[A-Za-z0-9]{1,12}))>?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex FilePathRegex = new(
        @"(?<![\w:/\\])(?:[A-Za-z]:|\\\\[^\\/\s]+[\\/][^\\/\s]+|/)[^\r\n<>""|]*[\\/](?<file>[^\\/\r\n<>:""|?*]+\.[A-Za-z0-9]{1,12})",
        RegexOptions.Compiled);

    private static readonly Regex ForwardPathRegex = new(
        @"(?<![\w:/\\])(?:[A-Za-z]:/|\.{1,2}/|/)?(?:[^\s/\\<>""'():?*|]+/)+(?<file>[^\s/\\<>""'():?*|]+)[/]?",
        RegexOptions.Compiled);

    private static readonly Regex BareUrlRegex = new(
        @"\b(?:https?://|www\.)[^\s<>()]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex HtmlTagRegex = new(
        @"<[^>]+>",
        RegexOptions.Singleline | RegexOptions.Compiled);

    public static string SuppressUrls(string text)
    {
        var sanitizedText = HtmlAnchorRegex.Replace(text, match => LinkTextOrUrlReplacement(match.Groups["text"].Value));
        sanitizedText = MarkdownLinkRegex.Replace(sanitizedText, match => LinkTextOrUrlReplacement(match.Groups["text"].Value));
        sanitizedText = MarkdownAutolinkRegex.Replace(sanitizedText, match => ReplaceBareUrl(match.Value.Trim('<', '>').Trim()));
        sanitizedText = BareUrlRegex.Replace(sanitizedText, match => ReplaceBareUrl(match.Value));
        sanitizedText = FileUriRegex.Replace(sanitizedText, ReplaceFilePath);
        sanitizedText = ForwardPathRegex.Replace(sanitizedText, match => ReplaceFilePath(match) + GetTrailingPunctuation(match.Groups["file"].Value));
        return FilePathRegex.Replace(sanitizedText, ReplaceFilePath);
    }

    private static string LinkTextOrUrlReplacement(string linkText)
    {
        var visibleText = HtmlTagRegex.Replace(linkText, string.Empty);
        visibleText = WebUtility.HtmlDecode(visibleText).Trim();
        return string.IsNullOrWhiteSpace(visibleText) ? UrlReplacement : visibleText;
    }

    private static string ReplaceFilePath(Match match)
    {
        return TrimTrailingPunctuation(match.Groups["file"].Value);
    }

    private static string ReplaceBareUrl(string text)
    {
        var punctuation = GetTrailingPunctuation(text);
        var address = TrimTrailingPunctuation(text);
        if (!address.StartsWith("http", StringComparison.OrdinalIgnoreCase)) address = "https://" + address;
        if (Uri.TryCreate(address, UriKind.Absolute, out var uri))
        {
            var path = uri.AbsolutePath.TrimEnd('/');
            if (path.Length > 0)
                return Uri.UnescapeDataString(path[(path.LastIndexOf('/') + 1)..]) + punctuation;
        }
        return UrlReplacement + punctuation;
    }

    private static string TrimTrailingPunctuation(string text)
    {
        var trimmedText = text;
        while (trimmedText.Length > 0 && IsTrailingPunctuation(trimmedText[^1]))
        {
            trimmedText = trimmedText[..^1];
        }

        return trimmedText;
    }

    private static string GetTrailingPunctuation(string text)
    {
        var trailingPunctuation = string.Empty;
        while (text.Length > 0 && IsTrailingPunctuation(text[^1]))
        {
            trailingPunctuation = text[^1] + trailingPunctuation;
            text = text[..^1];
        }

        return trailingPunctuation;
    }

    private static bool IsTrailingPunctuation(char value)
    {
        return value is '.' or ',' or ';' or ':' or '!' or '?';
    }
}