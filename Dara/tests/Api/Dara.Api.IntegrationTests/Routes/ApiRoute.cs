using Dara.Api.IntegrationTests.Hosting;

namespace Dara.Api.IntegrationTests.Routes;

public enum Access
{
    // works without signing in
    Public,
    // needs the panel cookie or the token of a client
    Session,
    // needs the panel cookie, a token is not enough
    Panel
}

// one route of the host and what it must refuse
public sealed record ApiRoute(string Method, string Pattern, Access Access, Func<Ids, string> Path)
{
    // a body the route can read, so a refusal is never about the body
    public Func<Ids, object>? Body { get; init; }

    // what the same request gets for an id of nothing, when it is not the same as for a foreign resource
    public (int Status, string Code)? Missing { get; init; }

    // the text of the refusal tells a foreign resource from a missing one, only the status and the code are the same
    public bool TextTellsForeign { get; init; }

    // what an account that has nothing to do with the resource gets; null for a route without a resource
    public (int Status, string Code)? Stranger { get; init; }

    // somebody who sees the resource but may not do this with it: 403 forbidden
    public Func<World, Caller>? Viewer { get; init; }

    // somebody who may read the resource; only for GET
    public Func<World, Caller>? Reader { get; init; }

    // a route without a method (*) takes any; it is asked with this one
    public string AskedWith { get; init; } = Method == "*" ? "GET" : Method;

    public bool Changes => Method is "POST" or "PUT" or "PATCH" or "DELETE";

    public Task<Answer> SendAsync(Caller caller, Ids ids)
    {
        return caller.SendAsync(new HttpMethod(AskedWith), Path(ids), Body?.Invoke(ids));
    }

    public override string ToString() => $"{Method} {Pattern}";
}
