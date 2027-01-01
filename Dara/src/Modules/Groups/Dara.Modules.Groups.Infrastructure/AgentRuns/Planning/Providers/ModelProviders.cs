using Dara.Modules.Groups.Application.AgentOwners;
using Dara.Modules.Groups.Application.Ports;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;

internal sealed class ModelProviders : IModelProviders
{
    private readonly IReadOnlyList<IChatClientProvider> _providers;

    public ModelProviders(IEnumerable<IChatClientProvider> providers)
    {
        _providers = providers.ToList();
    }

    public void EnsureKnown(string providerName)
    {
        Get(providerName);
    }

    public void EnsureAccepts(string providerName, bool hasEndpoint, bool hasApiKey)
    {
        var provider = Get(providerName);
        if (hasEndpoint && !provider.AcceptsEndpoint)
            throw new EndpointNotAcceptedException(provider.ProviderName, _providers.Where(p => p.AcceptsEndpoint).Select(p => p.ProviderName));
        if (!hasApiKey && provider.NeedsApiKey(hasEndpoint))
            throw new ApiKeyRequiredException(provider.ProviderName);
    }

    private IChatClientProvider Get(string providerName)
    {
        var name = providerName.Trim();
        return _providers.FirstOrDefault(p => string.Equals(p.ProviderName, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new UnknownModelProviderException(name, _providers.Select(p => p.ProviderName));
    }
}
