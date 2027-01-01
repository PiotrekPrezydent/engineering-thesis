using System.Net;
using System.Net.Http.Json;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Identity.Values;

namespace Dara.Clients.Web.UnitTests.Support;

// the api with one account, its panel and the tablet; any other route answers 200 without a body
public sealed class StubServer : HttpMessageHandler
{
    private readonly List<(string Path, Guid? ActAs)> _calls = [];

    // null answers as usual
    public Func<HttpRequestMessage, HttpResponseMessage?> Answer { get; set; } = _ => null;

    public IReadOnlyList<Guid?> ActAsOf(string path) => _calls.Where(call => call.Path == path).Select(call => call.ActAs).ToList();

    public static HttpResponseMessage Problem(HttpStatusCode status, string code)
    {
        return new HttpResponseMessage(status) { Content = JsonContent.Create(new Dictionary<string, string> { [ProblemFields.Code] = code }) };
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        Guid? actAs = request.Headers.TryGetValues(ApiHeaders.ActAs, out var values) ? Guid.Parse(values.Single()) : null;
        _calls.Add((path, actAs));
        return Task.FromResult(Answer(request) ?? path switch
        {
            AccountRoutes.Account => Json(new AccountResponse(Guid.NewGuid(), "ada", "ada@example.com")),
            ClientRoutes.Me => Json(new ClientResponse(actAs ?? Guid.NewGuid(), Guid.NewGuid(), ClientKinds.PluginHost, actAs is null,
                actAs is null ? "Panel" : "Tablet", "Tablet", false, DateTime.UtcNow, null, true)),
            _ => new HttpResponseMessage(HttpStatusCode.OK)
        });
    }

    private static HttpResponseMessage Json<T>(T body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
}
