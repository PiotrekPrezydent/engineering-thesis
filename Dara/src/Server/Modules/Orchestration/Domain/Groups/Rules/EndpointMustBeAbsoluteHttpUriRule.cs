using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Orchestration.Domain.Groups.Rules;

// a local model server is reached over http or https with a full address; no endpoint is fine for cloud providers
public class EndpointMustBeAbsoluteHttpUriRule : IBuisnessRule
{
    private readonly Uri? _endpoint;

    public EndpointMustBeAbsoluteHttpUriRule(Uri? endpoint)
    {
        _endpoint = endpoint;
    }

    public string Message => "Endpoint must be an absolute http or https address";

    public bool IsBroken()
    {
        return _endpoint is not null
               && (!_endpoint.IsAbsoluteUri || (_endpoint.Scheme != Uri.UriSchemeHttp && _endpoint.Scheme != Uri.UriSchemeHttps));
    }
}
