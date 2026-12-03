using System.Collections.Concurrent;

namespace Dara.Api.Modules.Plugins;

// installations made by the seed that no device has confirmed yet; in memory only, filled by a start with --seed
// (on an empty database), so after a restart without the seed nothing is switched on by it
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
