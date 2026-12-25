using Dara.Modules.Groups.Application.AgentOwners;
using Dara.Modules.Groups.Application.Ports;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;

internal sealed class ModelProviders : IModelProviders
{
    private readonly IReadOnlyList<string> _names;

    public ModelProviders(IEnumerable<IChatClientProvider> providers)
    {
        _names = providers.Select(p => p.ProviderName).ToList();
    }

    public void EnsureKnown(string providerName)
    {
        var name = providerName.Trim();
        if (!_names.Contains(name, StringComparer.OrdinalIgnoreCase))
            throw new UnknownModelProviderException(name, _names);
    }
}
