using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dara.Plugins.Wikipedia.Guards;
using Dara.Plugins.Wikipedia.Http;

namespace Dara.Plugins.Wikipedia.Functions;

// sample plugin: summaries, search and "on this day" from the public REST API of Wikipedia. The host is fixed in code
// to <language>.wikipedia.org (no key, nothing else is reachable, so a redirect cannot leave it); the language is a
// preference the model may override, the length of the result and the time limit are hidden limits of the device
public partial class Wikipedia
{
    private const int MaxDownloadKilobytes = 4096;
    private const int MinChars = 100;

    public async Task<string> GetSummary(
        [StringLength(200, MinimumLength = 1)] string title,
        [RegularExpression("^([a-z]{2,3})?$")] string language = "en",
        int maxChars = 3000,
        int timeoutSeconds = 10,
        CancellationToken cancellationToken = default)
    {
        CheckLimits(maxChars, timeoutSeconds);
        var lang = CheckLanguage(language);
        var name = title.Trim().Replace(' ', '_');
        if (name.Length == 0)
            throw new ArgumentException("the title is empty", nameof(title));

        string json;
        try
        {
            json = await GetJsonAsync($"https://{lang}.wikipedia.org/api/rest_v1/page/summary/{Uri.EscapeDataString(name)}", lang, timeoutSeconds, cancellationToken);
        }
        catch (HttpRequestException e) when (e.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            throw new ArgumentException($"no article called {title.Trim()}", nameof(title));
        }

        return Finish(ReadSummary(json), maxChars, title.Trim());
    }

    public async Task<string> Search(
        [StringLength(200, MinimumLength = 1)] string query,
        [Range(1, 10)] int limit = 5,
        [RegularExpression("^([a-z]{2,3})?$")] string language = "en",
        int maxChars = 3000,
        int timeoutSeconds = 10,
        CancellationToken cancellationToken = default)
    {
        CheckLimits(maxChars, timeoutSeconds);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, 10);
        var lang = CheckLanguage(language);
        if (string.IsNullOrWhiteSpace(query))
            throw new ArgumentException("the query is empty", nameof(query));

        var json = await GetJsonAsync(
            $"https://{lang}.wikipedia.org/w/rest.php/v1/search/page?q={Uri.EscapeDataString(query.Trim())}&limit={limit}",
            lang,
            timeoutSeconds,
            cancellationToken);
        return Finish(ReadSearch(json, limit), maxChars, query.Trim());
    }

    public async Task<string> GetOnThisDay(
        [Range(1, 12)] int month,
        [Range(1, 31)] int day,
        [Range(1, 15)] int limit = 5,
        [RegularExpression("^([a-z]{2,3})?$")] string language = "en",
        int maxChars = 3000,
        int timeoutSeconds = 10,
        CancellationToken cancellationToken = default)
    {
        CheckLimits(maxChars, timeoutSeconds);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, 15);
        var lang = CheckLanguage(language);
        if (month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(2000, month))
            throw new ArgumentException($"there is no date {month}/{day}", nameof(day));

        var json = await GetJsonAsync(
            $"https://{lang}.wikipedia.org/api/rest_v1/feed/onthisday/events/{month:00}/{day:00}",
            lang,
            timeoutSeconds,
            cancellationToken);
        return Finish(ReadOnThisDay(json, limit), maxChars, $"{month:00}/{day:00}");
    }

    private static void CheckLimits(int maxChars, int timeoutSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxChars, MinChars);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeoutSeconds, 1);
    }

    // empty means English; direct calls skip DataAnnotations, so the shape is checked again
    private static string CheckLanguage(string? language)
    {
        var value = string.IsNullOrEmpty(language) ? "en" : language;
        if (!LanguagePattern().IsMatch(value))
            throw new ArgumentException("the language must be 2 or 3 lower case letters like en or pl", nameof(language));

        return value;
    }

    [GeneratedRegex("^[a-z]{2,3}$")]
    private static partial Regex LanguagePattern();

    private static async Task<string> GetJsonAsync(string address, string lang, int timeoutSeconds, CancellationToken cancellationToken)
    {
        var uri = new Uri(address);
        var answer = await PluginHttp.GetLimitedStringAsync(
            uri,
            new HostAllowList($"{lang}.wikipedia.org"),
            MaxDownloadKilobytes,
            TimeSpan.FromSeconds(timeoutSeconds),
            cancellationToken);
        if (answer.Cut)
            throw new InvalidOperationException($"the answer of {uri.Host} is too long");

        Console.WriteLine($"wikipedia: {uri.GetLeftPart(UriPartial.Path)} in {answer.Elapsed.TotalMilliseconds:0} ms");
        return answer.Text;
    }

    // the whole result is cut at maxChars, with " ..." at the end
    private static string Finish(string text, int maxChars, string subject)
    {
        var result = text.Length <= maxChars ? text : text[..(maxChars - 4)] + " ...";
        Console.WriteLine($"wikipedia: {subject}, {result.Length} chars");
        return result;
    }

    private static string ReadSummary(string json)
    {
        using var document = Parse(json);
        var root = document.RootElement;
        var lines = new List<string> { Text(root, "title") };
        var description = Text(root, "description");
        if (description.Length > 0)
            lines.Add(description);

        var extract = Text(root, "extract");
        if (extract.Length > 0)
            lines.Add(extract);

        if (root.TryGetProperty("content_urls", out var urls) && urls.ValueKind == JsonValueKind.Object
            && urls.TryGetProperty("desktop", out var desktop) && desktop.ValueKind == JsonValueKind.Object)
        {
            var page = Text(desktop, "page");
            if (page.Length > 0)
                lines.Add(page);
        }

        return string.Join('\n', lines);
    }

    private static string ReadSearch(string json, int limit)
    {
        using var document = Parse(json);
        var lines = new List<string>();
        if (document.RootElement.TryGetProperty("pages", out var pages) && pages.ValueKind == JsonValueKind.Array)
        {
            foreach (var page in pages.EnumerateArray().Take(limit))
            {
                var description = Text(page, "description");
                lines.Add(description.Length == 0 ? Text(page, "title") : $"{Text(page, "title")}: {description}");
            }
        }

        return lines.Count == 0 ? "no articles found" : string.Join('\n', lines);
    }

    private static string ReadOnThisDay(string json, int limit)
    {
        using var document = Parse(json);
        var events = new List<(int Year, string Text)>();
        if (document.RootElement.TryGetProperty("events", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in list.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("year", out var year) && year.TryGetInt32(out var value))
                    events.Add((value, Text(item, "text")));
            }
        }

        if (events.Count == 0)
            return "no events found";

        return string.Join('\n', events.OrderByDescending(e => e.Year).Take(limit)
            .Select(e => string.Create(CultureInfo.InvariantCulture, $"{e.Year}: {e.Text}")));
    }

    private static JsonDocument Parse(string json)
    {
        try
        {
            var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
                return document;

            document.Dispose();
        }
        catch (JsonException)
        {
        }

        throw new InvalidOperationException("Wikipedia sent an answer that is not understood");
    }

    private static string Text(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? (value.GetString() ?? "").Trim()
            : "";
    }
}
