using System.Text.Json;
using Dara.Contracts.Errors;
using Dara.Contracts.Http;

namespace Dara.Clients.Web.Api.Http;

// an error answer of the server (problem details with the fields of ProblemFields) or a local one (a check of the
// browser, no answer at all); the panel recognizes a problem by its code, the type (/problems/{code}) is only logged
public sealed record ApiProblem(
    string? Code,
    string? Detail,
    int Status,
    IReadOnlyList<string> Problems,
    string? Type = null,
    string? TraceId = null,
    TimeSpan? RetryAfter = null)
{
    public const string LocalCode = "local";
    public const string NetworkCode = "network";

    public bool Is(string code) => string.Equals(Code, code, StringComparison.Ordinal);

    // the resource does not exist for the caller any more; any other failed refresh leaves the page with what it has
    public bool IsGone => Status is 403 or 404;

    // the text for the user: the sentence of the code from ProblemMessages; a local problem and a broken rule carry their
    // own text in the detail; without a code the detail, then the text of the status
    public string Message => Code switch
    {
        LocalCode or NetworkCode => Detail ?? ProblemMessages.ForStatus(Status),
        CommonErrorCodes.RuleBroken when !string.IsNullOrWhiteSpace(Detail) => Detail,
        CommonErrorCodes.TooManyRequests => ProblemMessages.TooManyRequests(RetryAfter),
        null => !string.IsNullOrWhiteSpace(Detail) ? Detail : ProblemMessages.ForStatus(Status),
        _ => ProblemMessages.For(Code, Status)
    };

    public static ApiProblem Local(string message) => new(LocalCode, message, 0, []);

    public static ApiProblem Network(string message) => new(NetworkCode, message, 0, []);

    // reads a problem details body; an empty or foreign body gives a problem of the status only
    public static ApiProblem From(int status, string? body, TimeSpan? retryAfter = null)
    {
        var statusOnly = new ApiProblem(null, null, status, [], RetryAfter: retryAfter);
        if (string.IsNullOrWhiteSpace(body))
            return statusOnly;

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return statusOnly;

            var problems = new List<string>();
            if (root.TryGetProperty(ProblemFields.Problems, out var list) && list.ValueKind == JsonValueKind.Array)
                foreach (var item in list.EnumerateArray())
                    problems.Add(item.ValueKind == JsonValueKind.String ? item.GetString() ?? "" : item.GetRawText());

            return new ApiProblem(
                Text(root, ProblemFields.Code),
                Text(root, "detail"),
                status,
                problems,
                Text(root, "type"),
                Text(root, ProblemFields.TraceId),
                retryAfter);
        }
        catch (JsonException)
        {
            return statusOnly;
        }
    }

    private static string? Text(JsonElement root, string name)
    {
        return root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }
}
