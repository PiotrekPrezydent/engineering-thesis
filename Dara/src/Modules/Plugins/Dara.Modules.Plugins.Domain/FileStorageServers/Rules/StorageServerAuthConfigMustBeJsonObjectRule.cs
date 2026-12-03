using System.Text.Json;
using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.FileStorageServers.Rules;

// empty means no credentials, anything else is read by the handler of the type
public class StorageServerAuthConfigMustBeJsonObjectRule : IBuisnessRule
{
    private readonly string? _authConfig;

    public StorageServerAuthConfigMustBeJsonObjectRule(string? authConfig)
    {
        _authConfig = authConfig;
    }

    public string Message => "File storage server auth config must be a json object";

    public bool IsBroken()
    {
        if (string.IsNullOrWhiteSpace(_authConfig))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(_authConfig);
            return document.RootElement.ValueKind != JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return true;
        }
    }
}
