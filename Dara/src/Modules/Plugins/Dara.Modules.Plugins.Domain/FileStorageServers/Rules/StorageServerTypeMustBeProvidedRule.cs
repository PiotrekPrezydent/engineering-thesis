using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.FileStorageServers.Rules;

public class StorageServerTypeMustBeProvidedRule : IBuisnessRule
{
    private readonly string? _typeName;

    public StorageServerTypeMustBeProvidedRule(string? typeName)
    {
        _typeName = typeName;
    }

    public string Message => "File storage server type must be provided";

    public bool IsBroken()
    {
        return string.IsNullOrWhiteSpace(_typeName);
    }
}
