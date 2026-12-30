using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Dara.Plugins.Feeds.Guards;
using Dara.Plugins.Feeds.Http;
using Dara.Plugins.Feeds.Parsing;

namespace Dara.Plugins.Feeds.Functions;

// sample plugin: headlines from RSS and Atom feeds the owner configures. The list of feeds is hidden; the hosts of its
// addresses are the only hosts the plugin reaches, and the model names a feed, never gives an address
public class Feeds
{
    private const string NoFeeds = "no feeds are configured on this device";

    public string ListFeeds(string feeds = "")
    {
        var list = ParseFeeds(feeds);
        return list.Count == 0 ? NoFeeds : string.Join(Environment.NewLine, list.Select(feed => feed.Name));
    }

    public async Task<string> GetHeadlines(
        [StringLength(40)] string feed,
        [Range(1, 20)] int count = 5,
        [Range(1, 168)] int? sinceHours = null,
        string feeds = "",
        int maxItems = 20,
        int maxDownloadKilobytes = 1024,
        int timeoutSeconds = 10,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        if (sinceHours is { } hours)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(hours, 1, nameof(sinceHours));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(hours, 168, nameof(sinceHours));
        }

        CheckLimits(maxItems, maxDownloadKilobytes, timeoutSeconds);
        var list = ParseFeeds(feeds);
        if (list.Count == 0)
            throw new InvalidOperationException(NoFeeds);

        var chosen = list.FirstOrDefault(item => item.Name.Equals(feed?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"unknown feed, the feeds are: {string.Join(", ", list.Select(item => item.Name))}", nameof(feed));
        var items = await LoadAsync(chosen, AllowList(list), maxDownloadKilobytes, timeoutSeconds, cancellationToken);
        if (sinceHours is { } since)
        {
            var from = DateTimeOffset.UtcNow.AddHours(-since);
            items = items.Where(item => item.PublishedAt >= from).ToList();
        }

        var lines = Newest(items.Select(item => (chosen.Name, item)))
            .Take(Math.Min(count, maxItems))
            .Select(entry => $"{Date(entry.Item)} | {entry.Item.Title} | {entry.Item.Link}")
            .ToList();
        return lines.Count == 0 ? $"no headlines in {chosen.Name}" : string.Join(Environment.NewLine, lines);
    }

    public async Task<string> SearchFeeds(
        [StringLength(80, MinimumLength = 2)] string query,
        [Range(1, 20)] int count = 5,
        string feeds = "",
        int maxItems = 20,
        int maxDownloadKilobytes = 1024,
        int timeoutSeconds = 10,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        CheckLimits(maxItems, maxDownloadKilobytes, timeoutSeconds);
        var words = (query ?? "").Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            throw new ArgumentException("the query has no words", nameof(query));

        var list = ParseFeeds(feeds);
        if (list.Count == 0)
            throw new InvalidOperationException(NoFeeds);

        var allowList = AllowList(list);
        var loads = list.Select(async feed =>
        {
            try
            {
                return (Feed: feed, Items: await LoadAsync(feed, allowList, maxDownloadKilobytes, timeoutSeconds, cancellationToken), Error: (string?)null);
            }
            catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                return (Feed: feed, Items: [], Error: Short(e.Message));
            }
        }).ToList();
        var loaded = await Task.WhenAll(loads);
        var found = Newest(loaded
                .SelectMany(load => load.Items.Select(item => (load.Feed.Name, item)))
                .Where(entry => words.All(word => Mentions(entry.item, word))))
            .Take(Math.Min(count, maxItems))
            .Select(entry => $"{entry.Name} | {Date(entry.Item)} | {entry.Item.Title} | {entry.Item.Link}")
            .ToList();
        if (found.Count == 0)
            found.Add($"no headlines mention {string.Join(" ", words)}");

        found.AddRange(loaded.Where(load => load.Error is not null).Select(load => $"{load.Feed.Name}: unavailable ({load.Error})"));
        return string.Join(Environment.NewLine, found);
    }

    private static void CheckLimits(int maxItems, int maxDownloadKilobytes, int timeoutSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxItems, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDownloadKilobytes, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeoutSeconds, 1);
    }

    private static async Task<List<FeedItem>> LoadAsync(
        FeedAddress feed,
        HostAllowList allowList,
        int maxDownloadKilobytes,
        int timeoutSeconds,
        CancellationToken cancellationToken)
    {
        var answer = await PluginHttp.GetLimitedStringAsync(feed.Address, allowList, maxDownloadKilobytes, TimeSpan.FromSeconds(timeoutSeconds), cancellationToken);
        if (answer.Cut)
            throw new InvalidOperationException($"{feed.Name} is larger than {maxDownloadKilobytes} KB");

        var items = FeedParser.Parse(feed.Name, answer.Text);
        Console.WriteLine($"feeds: {feed.Name}, {items.Count} items, {answer.Elapsed.TotalMilliseconds:0} ms");
        return items;
    }

    // newest first, items without a date after the dated ones in feed order
    private static IEnumerable<(string Name, FeedItem Item)> Newest(IEnumerable<(string Name, FeedItem Item)> items)
    {
        var all = items.ToList();
        return all.Where(entry => entry.Item.PublishedAt is not null).OrderByDescending(entry => entry.Item.PublishedAt)
            .Concat(all.Where(entry => entry.Item.PublishedAt is null));
    }

    private static bool Mentions(FeedItem item, string word)
    {
        return item.Title.Contains(word, StringComparison.OrdinalIgnoreCase)
            || item.Summary.Contains(word, StringComparison.OrdinalIgnoreCase);
    }

    private static string Date(FeedItem item)
    {
        return item.PublishedAt is { } date ? date.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "-";
    }

    private static string Short(string message)
    {
        var oneLine = message.ReplaceLineEndings(" ");
        return oneLine.Length <= 80 ? oneLine : oneLine[..80] + "...";
    }

    private static HostAllowList AllowList(List<FeedAddress> feeds)
    {
        return new HostAllowList(string.Join(',', feeds.Select(feed => feed.Address.Host).Distinct()));
    }

    // "news=https://a/rss;tech=https://b/atom": a repeated name, a pair without name or address and an address that is
    // not absolute http or https are errors; the message names the feed, never shows the address
    private static List<FeedAddress> ParseFeeds(string feeds)
    {
        var result = new List<FeedAddress>();
        var number = 0;
        foreach (var pair in (feeds ?? "").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            number++;
            var at = pair.IndexOf('=');
            var name = at < 0 ? "" : pair[..at].Trim();
            var text = at < 0 ? "" : pair[(at + 1)..].Trim();
            if (name.Length == 0 || text.Length == 0)
                throw new ArgumentException($"feed number {number} needs a name and an address", nameof(feeds));

            if (!Uri.TryCreate(text, UriKind.Absolute, out var address)
                || (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps))
                throw new ArgumentException($"the address of feed {name} is not an http or https address", nameof(feeds));

            if (result.Any(feed => feed.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException($"feed {name} is listed twice", nameof(feeds));

            result.Add(new FeedAddress(name, address));
        }

        return result;
    }

    private sealed record FeedAddress(string Name, Uri Address);
}
