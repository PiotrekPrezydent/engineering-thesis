namespace Dara.Plugins.Feeds.Parsing;

// one entry of a feed; PublishedAt is null when the feed gives no usable date
internal sealed record FeedItem(string Title, string Link, DateTimeOffset? PublishedAt, string Summary);
