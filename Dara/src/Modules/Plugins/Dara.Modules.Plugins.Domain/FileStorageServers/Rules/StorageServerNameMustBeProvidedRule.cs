using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.FileStorageServers.Rules;

public class StorageServerNameMustBeProvidedRule : IBuisnessRule
{
    private readonly string? _name;

    public StorageServerNameMustBeProvidedRule(string? name)
    {
        _name = name;
    }

    public string Message => "File storage server name must be provided";

    public bool IsBroken()
    {
        return string.IsNullOrWhiteSpace(_name);
    }
}
