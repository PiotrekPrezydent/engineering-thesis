using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations.Rules;

// the client loaded exactly the file of the release
public class ReportedHashMustMatchReleaseRule : IBuisnessRule
{
    private readonly string _releaseHash;
    private readonly string? _reportedHash;

    public ReportedHashMustMatchReleaseRule(string releaseHash, string? reportedHash)
    {
        _releaseHash = releaseHash;
        _reportedHash = reportedHash;
    }

    public string Message => "Reported hash does not match the release";

    public bool IsBroken()
    {
        return !string.Equals(_releaseHash, _reportedHash?.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
