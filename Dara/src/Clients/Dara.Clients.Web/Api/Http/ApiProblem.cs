using System.Text.Json;
using Dara.Contracts.Errors;
using Dara.Contracts.Http;

namespace Dara.Clients.Web.Api.Http;

// an error answer of the server (problem details with the fields of ProblemFields) or a local one (a check of the
// browser, no answer at all); the panel recognizes a problem by its code, the type (/problems/{code}) is only logged
public sealed record ApiProblem(
    string? Code,
    string? Rule,
    string? Detail,
    string? Title,
    int Status,
    IReadOnlyList<string> Problems,
    string? Type = null,
    string? TraceId = null)
{
    public const string LocalCode = "local";
    public const string NetworkCode = "network";

    public bool Is(string code) => string.Equals(Code, code, StringComparison.Ordinal);

    // the text for the user: the sentence of the code from ProblemMessages; a local problem and a broken rule carry their
    // own text in the detail; without a code the detail, then the text of the status
    public string Message => Code switch
    {
        LocalCode or NetworkCode => Detail ?? ProblemMessages.ForStatus(Status),
        CommonErrorCodes.RuleBroken when !string.IsNullOrWhiteSpace(Detail) => Detail,
        null => !string.IsNullOrWhiteSpace(Detail) ? Detail : ProblemMessages.ForStatus(Status),
        _ => ProblemMessages.For(Code, Status)
    };

    public static ApiProblem Local(string message) => new(LocalCode, null, message, null, 0, []);

    public static ApiProblem Network(string message) => new(NetworkCode, null, message, null, 0, []);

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
            if (root.TryGetProperty(ProblemFields.Problems, out var list) && list.ValueKind == JsonValueKind.Array)
                foreach (var item in list.EnumerateArray())
                    problems.Add(item.ValueKind == JsonValueKind.String ? item.GetString() ?? "" : item.GetRawText());

            return new ApiProblem(
                Text(root, ProblemFields.Code),
                Text(root, ProblemFields.Rule),
                Text(root, "detail"),
                Text(root, "title"),
                status,
                problems,
                Text(root, "type"),
                Text(root, ProblemFields.TraceId));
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
