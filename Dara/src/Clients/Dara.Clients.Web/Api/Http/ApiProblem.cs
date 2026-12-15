using System.Text.Json;

namespace Dara.Clients.Web.Api.Http;

// an error answer of the server (problem details) or a local one (a check of the browser)
public sealed record ApiProblem(
    string? Code,
    string? Rule,
    string? Detail,
    string? Title,
    int Status,
    IReadOnlyList<string> Problems)
{
    public const string LocalCode = "local";

    // the main text for the user: detail, then title, never the rule
    public string Message => !string.IsNullOrWhiteSpace(Detail) ? Detail
        : !string.IsNullOrWhiteSpace(Title) ? Title
        : Status switch
        {
            401 => "You are signed out.",
            403 => "This action is not allowed.",
            404 => "Not found.",
            0 => "The server cannot be reached.",
            _ => $"The request failed (status {Status})."
        };

    public static ApiProblem Local(string message) => new(LocalCode, null, message, null, 0, []);

    public static ApiProblem Network(string message) => new("network", null, message, null, 0, []);

    // reads a problem details body; an empty or foreign body gives a problem of the status only
    public static ApiProblem From(int status, string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return new ApiProblem(null, null, null, null, status, []);

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new ApiProblem(null, null, null, null, status, []);

            var problems = new List<string>();
            if (root.TryGetProperty("problems", out var list) && list.ValueKind == JsonValueKind.Array)
                foreach (var item in list.EnumerateArray())
                    problems.Add(item.ValueKind == JsonValueKind.String ? item.GetString() ?? "" : item.GetRawText());

            return new ApiProblem(Text(root, "code"), Text(root, "rule"), Text(root, "detail"), Text(root, "title"), status, problems);
        }
        catch (JsonException)
        {
            return new ApiProblem(null, null, null, null, status, []);
        }
    }

    private static string? Text(JsonElement root, string name)
    {
        return root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }
}
