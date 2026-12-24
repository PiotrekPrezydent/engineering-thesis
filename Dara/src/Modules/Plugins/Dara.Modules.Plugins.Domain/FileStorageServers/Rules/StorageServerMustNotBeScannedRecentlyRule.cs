namespace Dara.Modules.Plugins.Domain.FileStorageServers.Rules;

// its owner asks for a scan at will, and every scan sends requests to another computer
public class StorageServerMustNotBeScannedRecentlyRule : IBusinessRule
{
    private readonly DateTime? _lastScannedAt;
    private readonly DateTime _now;
    private readonly TimeSpan _cooldown;

    public StorageServerMustNotBeScannedRecentlyRule(DateTime? lastScannedAt, DateTime now, TimeSpan cooldown)
    {
        _lastScannedAt = lastScannedAt;
        _now = now;
        _cooldown = cooldown;
    }

    public string Message => "File storage server was scanned a moment ago";

    public bool IsBroken()
    {
        return _lastScannedAt is not null && _now - _lastScannedAt < _cooldown;
    }
}
