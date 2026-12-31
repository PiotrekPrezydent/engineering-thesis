using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using Dara.Plugins.NetworkProbe.Guards;

namespace Dara.Plugins.NetworkProbe.Http;

// one HttpClient for the plugin process without automatic redirects: the host is checked against the allowed hosts
// before every request and at each of at most three redirects, the body is read only up to a limit of bytes, and the
// User-Agent carries no personal data
internal static class PluginHttp
{
    private const int MaxRedirects = 3;

    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    })
    {
        Timeout = Timeout.InfiniteTimeSpan,
        DefaultRequestHeaders = { UserAgent = { new ProductInfoHeaderValue("Dara-Plugin", "1.0") } },
    };

    // the text of the answer; a body over the limit is cut there (Cut), the caller decides whether a cut text is of use
    public static async Task<HttpText> GetLimitedStringAsync(
        Uri address,
        HostAllowList allowList,
        int maxKilobytes,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxKilobytes, 1);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        var clock = Stopwatch.StartNew();
        var current = address;
        try
        {
            for (var redirects = 0; ; redirects++)
            {
                allowList.Check(current);
                using var response = await Client.GetAsync(current, HttpCompletionOption.ResponseHeadersRead, limit.Token);
                if (IsRedirect(response.StatusCode) && response.Headers.Location is { } location)
                {
                    if (redirects == MaxRedirects)
                        throw new InvalidOperationException($"{address.Host} redirects more than {MaxRedirects} times");

                    current = location.IsAbsoluteUri ? location : new Uri(current, location);
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                    throw new HttpRequestException($"{current.Host} answered {(int)response.StatusCode} {response.ReasonPhrase}", null, response.StatusCode);

                var (text, cut) = await ReadAsync(response.Content, maxKilobytes * 1024, limit.Token);
                return new HttpText(current, response.StatusCode, response.Content.Headers.ContentType?.MediaType, text, cut, clock.Elapsed);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"{current.Host} did not answer within {timeout.TotalSeconds:0} s");
        }
    }

    private static bool IsRedirect(HttpStatusCode status)
    {
        return status is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;
    }

    // stops reading at the limit; the charset of the answer, else UTF-8
    private static async Task<(string Text, bool Cut)> ReadAsync(HttpContent content, int maxBytes, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        var buffer = new byte[maxBytes];
        var length = 0;
        int read;
        while (length < maxBytes && (read = await stream.ReadAsync(buffer.AsMemory(length, maxBytes - length), cancellationToken)) > 0)
            length += read;

        var cut = length == maxBytes && await stream.ReadAsync(new byte[1], cancellationToken) > 0;
        return (Charset(content.Headers.ContentType?.CharSet).GetString(buffer, 0, length), cut);
    }

    private static System.Text.Encoding Charset(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return System.Text.Encoding.UTF8;

        try
        {
            // the code pages of older pages, like windows-1250, come only from their own provider
            var charset = name.Trim('"', ' ');
            return System.Text.CodePagesEncodingProvider.Instance.GetEncoding(charset) ?? System.Text.Encoding.GetEncoding(charset);
        }
        catch (ArgumentException)
        {
            return System.Text.Encoding.UTF8;
        }
    }
}
