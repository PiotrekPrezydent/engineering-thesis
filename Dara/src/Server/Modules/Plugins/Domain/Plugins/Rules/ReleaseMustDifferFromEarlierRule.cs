using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

// the hash identifies a release, the same file twice would be two releases with one file
public class ReleaseMustDifferFromEarlierRule : IBuisnessRule
{
    private readonly IReadOnlyList<PluginRelease> _releases;
    private readonly string _hash;

    public ReleaseMustDifferFromEarlierRule(IReadOnlyList<PluginRelease> releases, string hash)
    {
        _releases = releases;
        _hash = hash;
    }

    public string Message => "Plugin already has a release with this file";

    public bool IsBroken()
    {
        return _releases.Any(r => string.Equals(r.Hash, _hash, StringComparison.OrdinalIgnoreCase));
    }
}
