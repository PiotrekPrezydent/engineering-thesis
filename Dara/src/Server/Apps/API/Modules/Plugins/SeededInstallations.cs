using System.Collections.Concurrent;

namespace Dara.Server.Apps.API.Modules.Plugins;

// installations made by the seed that no device has confirmed yet; in memory only, the seed runs at every start
// (EF InMemory), so after a restart the seed fills it again
public sealed class SeededInstallations
{
    private readonly ConcurrentDictionary<Guid, Guid> _clientByInstallation = new();

    public bool IsEmpty => _clientByInstallation.IsEmpty;

    public void Add(Guid clientId, Guid installationId)
    {
        _clientByInstallation[installationId] = clientId;
    }

    public IReadOnlySet<Guid> WaitingOn(Guid clientId)
    {
        return _clientByInstallation.Where(p => p.Value == clientId).Select(p => p.Key).ToHashSet();
    }

    // true for the one caller that takes the installation, so it is switched on once
    public bool Remove(Guid installationId)
    {
        return _clientByInstallation.TryRemove(installationId, out _);
    }
}
