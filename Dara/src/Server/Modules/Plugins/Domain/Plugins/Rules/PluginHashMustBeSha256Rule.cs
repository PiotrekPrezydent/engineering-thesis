using System.Text.RegularExpressions;
using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

public class PluginHashMustBeSha256Rule : IBuisnessRule
{
    private static readonly Regex Sha256 = new("^[0-9a-fA-F]{64}$");

    private readonly string? _hash;

    public PluginHashMustBeSha256Rule(string? hash)
    {
        _hash = hash;
    }

    public string Message => "Plugin hash must be a sha-256 written as 64 hex characters";

    public bool IsBroken()
    {
        return _hash is null || !Sha256.IsMatch(_hash);
    }
}
