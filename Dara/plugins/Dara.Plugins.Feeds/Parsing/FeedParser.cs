using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Dara.Plugins.Feeds.Parsing;

// RSS 2.0 and Atom through XmlReader without DTDs and external resources, then XDocument; text is plain, without tags
internal static partial class FeedParser
{
    // a feed that keeps a pattern busy longer than this is refused instead of hanging the call
    private const int MatchTimeoutMilliseconds = 2000;

    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";

    public static List<FeedItem> Parse(string feed, string xml)
    {
        try
        {
            return Read(feed, xml);
        }
        catch (RegexMatchTimeoutException)
        {
            throw new InvalidOperationException($"{feed} is too tangled to read");
        }
    }

    private static List<FeedItem> Read(string feed, string xml)
    {
        XDocument document;
        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(new StringReader(xml), settings);
            document = XDocument.Load(reader);
        }
        catch (XmlException)
        {
            throw NotAFeed(feed);
        }

        var root = document.Root;
        if (root is { Name.LocalName: "rss", Name.NamespaceName: "" })
        {
            var items = root.Element("channel")?.Elements("item") ?? throw NotAFeed(feed);
            return items.Select(ReadRss).ToList();
        }

        if (root?.Name == Atom + "feed")
            return root.Elements(Atom + "entry").Select(ReadAtom).ToList();

        throw NotAFeed(feed);
    }

    private static InvalidOperationException NotAFeed(string feed)
    {
        return new InvalidOperationException($"{feed} is not a valid RSS or Atom feed");
    }

    private static FeedItem ReadRss(XElement item)
    {
        return new FeedItem(
            Plain((string?)item.Element("title")),
            ((string?)item.Element("link"))?.Trim() ?? "",
            Date((string?)item.Element("pubDate")),
            Plain((string?)item.Element("description")));
    }

    private static FeedItem ReadAtom(XElement entry)
    {
        var link = entry.Elements(Atom + "link")
            .FirstOrDefault(element => ((string?)element.Attribute("rel") ?? "alternate") == "alternate");
        var summary = entry.Element(Atom + "summary") ?? entry.Element(Atom + "content");
        return new FeedItem(
            Plain((string?)entry.Element(Atom + "title")),
            ((string?)link?.Attribute("href"))?.Trim() ?? "",
            Date((string?)entry.Element(Atom + "published") ?? (string?)entry.Element(Atom + "updated")),
            Plain((string?)summary));
    }

    // tags removed, entities decoded, white space collapsed
    private static string Plain(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "";

        var withoutTags = TagPattern().Replace(text, " ");
        return SpacePattern().Replace(WebUtility.HtmlDecode(withoutTags), " ").Trim();
    }

    // RFC 1123 (also with +0200 zones) and ISO 8601; null when unknown
    private static DateTimeOffset? Date(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var fixedZone = ZonePattern().Replace(text.Trim(), "$1$2:$3");
        return DateTimeOffset.TryParse(fixedZone, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? date
            : null;
    }

    [GeneratedRegex("<[^>]*>", RegexOptions.None, MatchTimeoutMilliseconds)]
    private static partial Regex TagPattern();

    [GeneratedRegex(@"\s+", RegexOptions.None, MatchTimeoutMilliseconds)]
    private static partial Regex SpacePattern();

    [GeneratedRegex(@"(\s)([+-]\d\d)(\d\d)$", RegexOptions.None, MatchTimeoutMilliseconds)]
    private static partial Regex ZonePattern();
}
