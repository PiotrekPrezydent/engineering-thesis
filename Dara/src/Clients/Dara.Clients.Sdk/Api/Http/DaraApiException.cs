using System.Net;

namespace Dara.Clients.Sdk.Api.Http;

// a refused request of the http api: the status and the problem details of the server; a problem is recognized by its
// code (the constants of Dara.Contracts.Errors), not by the status
public class DaraApiException : Exception
{
    public DaraApiException(HttpStatusCode statusCode, string? code = null, string? detail = null, string? rule = null,
        string? type = null, IReadOnlyList<string>? problems = null, string? traceId = null)
        : base($"{(int)statusCode} {code}: {detail ?? statusCode.ToString()}".Replace(" :", ":"))
    {
        StatusCode = statusCode;
        Code = code;
        Detail = detail;
        Rule = rule;
        Type = type;
        Problems = problems ?? [];
        TraceId = traceId;
    }

    public HttpStatusCode StatusCode { get; }
    public string? Code { get; }
    public string? Detail { get; }

    // the name of the broken rule next to rule_broken
    public string? Rule { get; }

    // the fixed address made of the code (/problems/{code})
    public string? Type { get; }

    // what is wrong with a rejected plugin file next to plugin_rejected
    public IReadOnlyList<string> Problems { get; }

    public string? TraceId { get; }

    // the pause the server asks for (Retry-After), next to too_many_requests
    public TimeSpan? RetryAfter { get; init; }

    public bool Is(string code)
    {
        return string.Equals(Code, code, StringComparison.Ordinal);
    }
}
