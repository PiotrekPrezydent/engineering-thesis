using System.Text.Json;
using System.Text.Json.Nodes;

namespace Dara.Api.IntegrationTests.Hosting;

// what came back; a failed check shows the request and the whole body
public sealed record Answer(string Request, int Status, string Body, string? MediaType, IReadOnlyList<string> Cookies, TimeSpan? RetryAfter, string? Location)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public string? Code => Field("code");

    public string? Field(string name) => (Json() as JsonObject)?[name]?.ToString();

    public JsonNode? Json()
    {
        try
        {
            return JsonNode.Parse(Body);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // two refusals are the same when they differ only in the id of the request
    public string BodyWithoutTraceId()
    {
        if (Json() is not JsonObject json)
            return Body;

        json.Remove("traceId");
        return json.ToJsonString();
    }

    public T Read<T>() => JsonSerializer.Deserialize<T>(Body, Options) ?? throw new InvalidOperationException($"{this} has no body");

    // name=value of a cookie whose name starts with the text, ready to be sent back
    public string SetCookie(string name)
    {
        return Cookies.Single(c => c.StartsWith(name, StringComparison.Ordinal)).Split(';')[0];
    }

    public void ShouldBe(int status, string? code = null)
    {
        Assert.True(Status == status && (code is null || Code == code), $"expected {status} {code}, got {this}");
    }

    public override string ToString() => $"{Status} for {Request}: {Body}";
}
