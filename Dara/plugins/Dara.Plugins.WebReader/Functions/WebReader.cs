using System.ComponentModel.DataAnnotations;
using System.Text;
using Dara.Plugins.WebReader.Guards;
using Dara.Plugins.WebReader.Html;
using Dara.Plugins.WebReader.Http;

namespace Dara.Plugins.WebReader.Functions;

// sample plugin: reads web pages as plain text. The hosts it may reach, the download limit, the length of a result and
// the time limit of a request are hidden limits of the device; only text/html and text/plain pages are read
public class WebReader
{
    public async Task<string> GetPageText(
        Uri address,
        [Range(200, 20000)] int maxChars = 4000,
        string allowedHosts = "*.wikipedia.org,example.com",
        int maxDownloadKilobytes = 512,
        int maxResultChars = 8000,
        int timeoutSeconds = 15,
        CancellationToken cancellationToken = default)
    {
        var (page, note) = await LoadAsync(address, allowedHosts, maxDownloadKilobytes, maxResultChars, timeoutSeconds, cancellationToken);
        var text = page.Text.Length > 0 ? page.Text : "the page has no text";
        return Finish(note, text, Math.Min(maxChars, maxResultChars));
    }

    public async Task<string> GetPageOutline(
        Uri address,
        string allowedHosts = "*.wikipedia.org,example.com",
        int maxDownloadKilobytes = 512,
        int maxResultChars = 8000,
        int timeoutSeconds = 15,
        CancellationToken cancellationToken = default)
    {
        var (page, note) = await LoadAsync(address, allowedHosts, maxDownloadKilobytes, maxResultChars, timeoutSeconds, cancellationToken);
        var lines = new List<string> { page.Title.Length > 0 ? $"Title: {page.Title}" : "Title: (none)" };
        lines.AddRange(page.Headings.Select(heading => new string(' ', (heading.Level - 1) * 2) + heading.Text));
        return Finish(note, string.Join('\n', lines), maxResultChars);
    }

    public async Task<string> FindOnPage(
        Uri address,
        [StringLength(100, MinimumLength = 2)] string phrase,
        string allowedHosts = "*.wikipedia.org,example.com",
        int maxDownloadKilobytes = 512,
        int maxResultChars = 8000,
        int timeoutSeconds = 15,
        CancellationToken cancellationToken = default)
    {
        var (page, note) = await LoadAsync(address, allowedHosts, maxDownloadKilobytes, maxResultChars, timeoutSeconds, cancellationToken);
        var found = page.Sentences
            .Where(sentence => sentence.Contains(phrase, StringComparison.OrdinalIgnoreCase))
            .Select((sentence, index) => $"{index + 1}. {sentence}")
            .ToList();
        return Finish(note, found.Count > 0 ? string.Join('\n', found) : "the phrase was not found", maxResultChars);
    }

    public async Task<string> ListLinks(
        Uri address,
        [StringLength(60)] string contains = "",
        string allowedHosts = "*.wikipedia.org,example.com",
        int maxDownloadKilobytes = 512,
        int maxResultChars = 8000,
        int timeoutSeconds = 15,
        CancellationToken cancellationToken = default)
    {
        var (page, note) = await LoadAsync(address, allowedHosts, maxDownloadKilobytes, maxResultChars, timeoutSeconds, cancellationToken);
        var lines = page.Links
            .Where(link => contains.Length == 0
                || link.Text.Contains(contains, StringComparison.OrdinalIgnoreCase)
                || link.Address.Contains(contains, StringComparison.OrdinalIgnoreCase))
            .Select(link => $"{link.Text}: {link.Address}")
            .ToList();
        return Finish(note, lines.Count > 0 ? string.Join('\n', lines) : "no links found", maxResultChars);
    }

    // checks the limits and the address, reads the page and returns its parts and the note of a cut page
    private static async Task<(HtmlText Page, string Note)> LoadAsync(
        Uri address,
        string allowedHosts,
        int maxDownloadKilobytes,
        int maxResultChars,
        int timeoutSeconds,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDownloadKilobytes, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxResultChars, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeoutSeconds, 1);
        ArgumentNullException.ThrowIfNull(address);
        var allowList = new HostAllowList(allowedHosts);
        allowList.Check(address);

        var answer = await PluginHttp.GetLimitedStringAsync(address, allowList, maxDownloadKilobytes, TimeSpan.FromSeconds(timeoutSeconds), cancellationToken);
        var mediaType = answer.MediaType?.Trim().ToLowerInvariant();
        if (mediaType is not (null or "" or "text/html" or "text/plain"))
            throw new InvalidOperationException($"the page is {mediaType}, only text/html and text/plain are read");

        var page = mediaType == "text/plain" ? HtmlText.FromPlain(answer.Text) : HtmlText.FromHtml(answer.Text, answer.Address);
        Console.WriteLine($"webreader: {answer.Address.GetLeftPart(UriPartial.Path)} 200, {Encoding.UTF8.GetByteCount(answer.Text) / 1024.0:0.#} KB, {page.Text.Length} chars, {answer.Elapsed.TotalMilliseconds:0} ms");
        return (page, answer.Cut ? $"(page cut at {maxDownloadKilobytes} KB)\n" : "");
    }

    // the result cut to the limit, ending with " ..."
    private static string Finish(string note, string text, int limit)
    {
        const string Ending = " ...";
        if (text.Length > limit)
            text = limit > Ending.Length ? text[..(limit - Ending.Length)].TrimEnd() + Ending : text[..limit];

        return note + text;
    }
}
