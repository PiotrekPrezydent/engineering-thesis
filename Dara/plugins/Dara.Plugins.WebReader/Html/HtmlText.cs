using System.Net;
using System.Text.RegularExpressions;

namespace Dara.Plugins.WebReader.Html;

// the readable parts of a page: text without menus and scripts, title, headings, links and sentences. Regex based, so
// it is made for ordinary pages and not for every broken one
internal sealed partial class HtmlText
{
    private HtmlText(string text, string title, List<(int Level, string Text)> headings, List<(string Text, string Address)> links)
    {
        Text = text;
        Title = title;
        Headings = headings;
        Links = links;
        Sentences = SplitSentences(text);
    }

    public string Text { get; }

    public string Title { get; }

    // h1 to h3 in the order of the page
    public IReadOnlyList<(int Level, string Text)> Headings { get; }

    // text and absolute address, http and https only, no address twice
    public IReadOnlyList<(string Text, string Address)> Links { get; }

    public IReadOnlyList<string> Sentences { get; }

    // a page that keeps a pattern busy longer than this is refused instead of hanging the call
    private const int MatchTimeoutMilliseconds = 2000;

    // address is the page after redirects, the base of relative links
    public static HtmlText FromHtml(string html, Uri address)
    {
        return Limited(() => Read(html, address));
    }

    // a plain text page: the same handling of spaces and sentences, no tags
    public static HtmlText FromPlain(string text)
    {
        return Limited(() => new HtmlText(Tidy(text), "", [], []));
    }

    private static HtmlText Limited(Func<HtmlText> read)
    {
        try
        {
            return read();
        }
        catch (RegexMatchTimeoutException)
        {
            throw new InvalidOperationException("the page is too tangled to read");
        }
    }

    private static HtmlText Read(string html, Uri address)
    {
        var clean = CommentRegex().Replace(html, "");
        clean = DroppedRegex().Replace(clean, "");

        var title = Plain(TitleRegex().Match(clean).Groups[1].Value);
        var headings = new List<(int, string)>();
        foreach (Match match in HeadingRegex().Matches(clean))
        {
            var text = Plain(match.Groups[2].Value);
            if (text.Length > 0)
                headings.Add((int.Parse(match.Groups[1].Value), text));
        }

        if (title.Length == 0)
            title = headings.FirstOrDefault(heading => heading.Item1 == 1).Item2 ?? "";

        var links = new List<(string, string)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in LinkRegex().Matches(clean))
        {
            var href = WebUtility.HtmlDecode(match.Groups[1].Success ? match.Groups[1].Value
                : match.Groups[2].Success ? match.Groups[2].Value : match.Groups[3].Value).Trim();
            if (!Uri.TryCreate(address, href, out var target)
                || (target.Scheme != Uri.UriSchemeHttp && target.Scheme != Uri.UriSchemeHttps)
                || !seen.Add(target.AbsoluteUri))
                continue;

            var text = Plain(match.Groups[4].Value);
            links.Add((text.Length > 0 ? text : target.AbsoluteUri, target.AbsoluteUri));
        }

        var body = TitleRegex().Replace(clean, "");
        body = BlockRegex().Replace(body, "\n");
        body = LinkEndRegex().Replace(body, " ");
        body = TagRegex().Replace(body, "");
        return new HtmlText(Tidy(WebUtility.HtmlDecode(body)), title, headings, links);
    }

    private static string Plain(string html)
    {
        return Tidy(WebUtility.HtmlDecode(TagRegex().Replace(html, ""))).Replace('\n', ' ');
    }

    // collapses spaces, trims lines and drops empty ones
    private static string Tidy(string text)
    {
        var lines = text.Replace("\r", "").Split('\n')
            .Select(line => SpaceRegex().Replace(line, " ").Trim())
            .Where(line => line.Length > 0);
        return string.Join('\n', lines);
    }

    private static List<string> SplitSentences(string text)
    {
        return text.Split('\n')
            .SelectMany(line => SentenceEndRegex().Split(line))
            .Select(sentence => sentence.Trim())
            .Where(sentence => sentence.Length > 0)
            .ToList();
    }

    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline, MatchTimeoutMilliseconds)]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"<(script|style|noscript|svg|nav|footer|header)\b[^>]*>.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline, MatchTimeoutMilliseconds)]
    private static partial Regex DroppedRegex();

    [GeneratedRegex(@"<title\b[^>]*>(.*?)</title\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline, MatchTimeoutMilliseconds)]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"<h([1-3])\b[^>]*>(.*?)</h\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline, MatchTimeoutMilliseconds)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex("""<a\b[^>]*?\bhref\s*=\s*(?:"([^"]*)"|'([^']*)'|([^\s>]+))[^>]*>(.*?)</a\s*>""", RegexOptions.IgnoreCase | RegexOptions.Singleline, MatchTimeoutMilliseconds)]
    private static partial Regex LinkRegex();

    [GeneratedRegex(@"</?(?:p|div|br|li|h[1-6]|tr)\b[^>]*>", RegexOptions.IgnoreCase, MatchTimeoutMilliseconds)]
    private static partial Regex BlockRegex();

    [GeneratedRegex(@"</a\s*>", RegexOptions.IgnoreCase, MatchTimeoutMilliseconds)]
    private static partial Regex LinkEndRegex();

    [GeneratedRegex("<[^>]*>", RegexOptions.Singleline, MatchTimeoutMilliseconds)]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"[ \t\f\v\u00A0]+", RegexOptions.None, MatchTimeoutMilliseconds)]
    private static partial Regex SpaceRegex();

    [GeneratedRegex(@"(?<=[.!?])\s+", RegexOptions.None, MatchTimeoutMilliseconds)]
    private static partial Regex SentenceEndRegex();
}
