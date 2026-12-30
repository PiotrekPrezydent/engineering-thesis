using System.Text.Json;
using Dara.Contracts.Http;

namespace Dara.Clients.Sdk.Api.Http;

// reads the problem details of a refused request by the names of ProblemFields and its Retry-After; an answer without
// json gives the status alone
internal static class ProblemReader
{
    public static async Task<DaraApiException> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var retryAfter = RetryAfter(response);
        string? body;
        try
        {
            body = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (HttpRequestException)
        {
            body = null;
        }

        if (string.IsNullOrWhiteSpace(body))
            return new DaraApiException(response.StatusCode) { RetryAfter = retryAfter };

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new DaraApiException(response.StatusCode, detail: body) { RetryAfter = retryAfter };

            return new DaraApiException(
                response.StatusCode,
                Text(root, ProblemFields.Code),
                Text(root, "detail"),
                Text(root, ProblemFields.Rule),
                Text(root, "type"),
                Texts(root, ProblemFields.Problems),
                Text(root, ProblemFields.TraceId))
            { RetryAfter = retryAfter };
        }
        catch (JsonException)
        {
            // no problem details, the text of the answer says what it says
            return new DaraApiException(response.StatusCode, detail: body.Length > 500 ? body[..500] : body) { RetryAfter = retryAfter };
        }
    }

    // seconds or a date, both never below zero
    private static TimeSpan? RetryAfter(HttpResponseMessage response)
    {
        var pause = response.Headers.RetryAfter switch
        {
            { Delta: { } delta } => delta,
            { Date: { } date } => date - DateTimeOffset.UtcNow,
            _ => (TimeSpan?)null
        };
        return pause < TimeSpan.Zero ? TimeSpan.Zero : pause;
    }

    private static string? Text(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    // a list of texts; anything else in the list is kept as its json
    private static IReadOnlyList<string>? Texts(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
            return null;

        return value.EnumerateArray()
            .Select(item => item.ValueKind == JsonValueKind.String ? item.GetString()! : item.GetRawText())
            .ToList();
    }
}
