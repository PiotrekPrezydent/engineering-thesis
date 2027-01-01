namespace Dara.Modules.Groups.Domain.AgentOwners.Rules;

// a local model server is reached over http or https with a full address; a cloud provider needs no endpoint. The address is
// shown in the panel and the client adds the paths to it, so it has no login, password or query: the key has its own place
public class EndpointMustBeAbsoluteHttpUriRule : IBusinessRule
{
    public const int MaxLength = 500;

    private readonly Uri? _endpoint;

    public EndpointMustBeAbsoluteHttpUriRule(Uri? endpoint)
    {
        _endpoint = endpoint;
    }

    public string Message => $"Endpoint must be an absolute http or https address of at most {MaxLength} characters, without a login and a query";

    public bool IsBroken()
    {
        return _endpoint is not null
               && (!_endpoint.IsAbsoluteUri
                   || (_endpoint.Scheme != Uri.UriSchemeHttp && _endpoint.Scheme != Uri.UriSchemeHttps)
                   || _endpoint.UserInfo.Length > 0
                   || _endpoint.Query.Length > 0
                   || _endpoint.Fragment.Length > 0
                   || _endpoint.OriginalString.Length > MaxLength);
    }
}
