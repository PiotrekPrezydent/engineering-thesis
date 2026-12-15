using System.Text.Json;
using Dara.Contracts.Http;

namespace Dara.Clients.Sdk.Api.Http;

// reads the problem details of a refused request by the names of ProblemFields; an answer without json gives the status
// alone
internal static class ProblemReader
{
    public static async Task<DaraApiException> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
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
            return new DaraApiException(response.StatusCode);

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new DaraApiException(response.StatusCode, detail: body);

            return new DaraApiException(
                response.StatusCode,
                Text(root, ProblemFields.Code),
                Text(root, "detail"),
                Text(root, ProblemFields.Rule),
                Text(root, "type"),
                Texts(root, ProblemFields.Problems),
                Text(root, ProblemFields.TraceId));
        }
        catch (JsonException)
        {
            // no problem details, the text of the answer says what it says
            return new DaraApiException(response.StatusCode, detail: body.Length > 500 ? body[..500] : body);
        }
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
