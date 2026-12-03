using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.FileStorageServers.Rules;

public class StorageServerUrlMustBeAbsoluteRule : IBuisnessRule
{
    private readonly string? _url;

    public StorageServerUrlMustBeAbsoluteRule(string? url)
    {
        _url = url;
    }

    public string Message => "File storage server url must be an absolute http or https address";

    public bool IsBroken()
    {
        return !Uri.TryCreate(_url?.Trim(), UriKind.Absolute, out var uri)
               || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps);
    }
}
