using Dara.Server.Modules.Plugins.Application.Collections.GetCollections;
using Dara.Server.Modules.Plugins.Application.Installations.GetAvailablePlugins;
using Dara.Server.Modules.Plugins.Application.Installations.GetClientInstallations;
using Dara.Server.Modules.Plugins.Application.Plugins.GetCollectionPlugins;
using Dara.Server.Modules.Plugins.Application.Plugins.GetPlugin;
using Dara.Server.Modules.Plugins.Domain.Types;
using Dara.Shared.Contracts.Types;
using Dara.Shared.Contracts.Plugins;
using ContractType = Dara.Shared.Contracts.Types.TypeDescription;
using DomainType = Dara.Server.Modules.Plugins.Domain.Types.TypeDescription;
using ModuleClientPlugin = Dara.Server.Modules.Plugins.Application.Installations.GetClientPlugins.ClientPluginDto;

namespace Dara.Server.Apps.API.Modules.Plugins;

// dtos of the plugins module in the shape of the contract
public static class PluginContractMapping
{
    public static CollectionResponse ToResponse(this CollectionDto collection)
    {
        return new CollectionResponse(collection.Id, collection.Name, collection.Description, collection.IsDefault, collection.CreatorId, collection.IsSubscribed);
    }

    public static PluginSummaryResponse ToResponse(this PluginSummaryDto plugin)
    {
        return new PluginSummaryResponse(plugin.Id, plugin.Name, plugin.Description, plugin.CurrentVersion, plugin.AllowsAutoUpdate);
    }

    public static PluginDetailsResponse ToResponse(this PluginDetailsDto plugin)
    {
        return new PluginDetailsResponse(
            plugin.Id,
            plugin.CollectionId,
            plugin.Name,
            plugin.Description,
            plugin.IsRemoved,
            plugin.AllowsAutoUpdate,
            plugin.CurrentReleaseId,
            plugin.Releases.Select(r => new ReleaseResponse(r.Id, r.Version, r.Hash, r.UploadedAt)).ToList(),
            plugin.Functions.Select(ToResponse).ToList(),
            plugin.Variables.Select(v => new VariableResponse(v.Id, v.Key, ToContract(v.Type), v.DefaultJson)).ToList());
    }

    public static InstallationResponse ToResponse(this InstallationDto installation)
    {
        return new InstallationResponse(
            installation.Id,
            installation.PluginId,
            installation.PluginName,
            installation.Status.ToString(),
            installation.TargetVersion,
            installation.InstalledVersion,
            installation.CurrentVersion,
            installation.IsUpdateAvailable,
            installation.FailureReason,
            installation.IsEnabled,
            installation.AutoUpdate,
            installation.PluginAllowsAutoUpdate,
            installation.IsPluginRemoved,
            installation.Functions.Select(f => new InstalledFunctionResponse(f.Id, f.Name, f.IsEnabled, f.Description)).ToList(),
            installation.Variables.Select(v => new InstallationVariableResponse(v.VariableId, v.Key, ToContract(v.Type), v.ValueJson, v.IsDefault)).ToList());
    }

    public static AvailablePluginResponse ToResponse(this AvailablePluginDto plugin)
    {
        return new AvailablePluginResponse(
            plugin.PluginId, plugin.CollectionId, plugin.CollectionName, plugin.Name, plugin.Description, plugin.CurrentVersion, plugin.IsInstalled);
    }

    public static ClientPluginDto ToContract(this ModuleClientPlugin plugin)
    {
        return new ClientPluginDto(
            plugin.PluginInstallationId,
            plugin.PluginName,
            plugin.ReleaseId,
            plugin.ReleaseHash,
            plugin.InstalledReleaseId,
            plugin.InstalledReleaseHash,
            plugin.IsEnabled,
            plugin.Functions
                .Select(f => new ClientFunctionDto(
                    f.FunctionId, f.TypeName, f.MethodName,
                    f.Bindings.Select(b => new ClientBindingDto(b.ParameterName, b.VariableKey, b.Mode)).ToList()))
                .ToList(),
            plugin.Variables.Select(v => new ClientVariableDto(v.Key, v.ValueJson)).ToList());
    }

    private static FunctionResponse ToResponse(FunctionDto function)
    {
        return new FunctionResponse(
            function.Name,
            function.Description,
            function.Parameters
                .Select(p => new ParameterResponse(
                    p.Name, ToContract(p.Type), p.IsRequired, p.DefaultJson, p.Description,
                    p.Binding is null ? null : new ParameterBindingResponse(p.Binding.VariableId, p.Binding.Mode.ToString())))
                .ToList(),
            function.Returns is null ? null : ToContract(function.Returns));
    }

    // the domain type as one json schema node of the contract
    public static ContractType ToContract(DomainType type)
    {
        return type switch
        {
            StringType s => new ContractType(TypeKind.String, s.IsNullable, Format: s.Format, Pattern: s.Pattern, MinLength: s.MinLength, MaxLength: s.MaxLength, Enum: s.Enum),
            IntegerType i => new ContractType(TypeKind.Integer, i.IsNullable, Minimum: i.Minimum, Maximum: i.Maximum),
            NumberType n => new ContractType(TypeKind.Number, n.IsNullable, Minimum: n.Minimum, Maximum: n.Maximum),
            BooleanType b => new ContractType(TypeKind.Boolean, b.IsNullable),
            ArrayType a => new ContractType(TypeKind.Array, a.IsNullable, MinItems: a.MinItems, MaxItems: a.MaxItems, Items: ToContract(a.Items)),
            ObjectType o => new ContractType(TypeKind.Object, o.IsNullable,
                Properties: o.Properties.Select(p => new Shared.Contracts.Types.PropertyDescription(p.Name, ToContract(p.Type), p.IsRequired)).ToList(),
                AdditionalProperties: o.AdditionalProperties is null ? null : ToContract(o.AdditionalProperties)),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "type has no contract kind")
        };
    }
}
