using Dara.Server.BuildingBlocks.Application.Queries;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.Application.Installations.GetClientPlugins;

public class GetClientPluginsQueryHandler : IQueryHandler<GetClientPluginsQuery, IReadOnlyList<ClientPluginDto>>
{
    private readonly IReadModel _readModel;

    public GetClientPluginsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<IReadOnlyList<ClientPluginDto>> HandleAsync(GetClientPluginsQuery query)
    {
        var clientId = new ClientId(query.ClientId);
        var installations = await _readModel
            .Query<PluginInstallation>()
            .Include(i => i.Functions)
            .Where(i => i.ClientId == clientId)
            .ToListAsync();

        var pluginIds = installations.Select(i => i.PluginId).ToList();
        var plugins = await _readModel
            .Query<Plugin>()
            .Include(p => p.Releases)
            .Include(p => p.Variables)
            .Where(p => pluginIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        return installations
            .Select(i => ToDto(i, plugins[i.PluginId]))
            .OrderBy(i => i.PluginName)
            .ThenBy(i => i.PluginInstallationId)
            .ToList();
    }

    private static ClientPluginDto ToDto(PluginInstallation installation, Plugin plugin)
    {
        var target = plugin.FindRelease(installation.TargetReleaseId)!;
        var installed = installation.InstalledReleaseId is { } installedReleaseId ? plugin.FindRelease(installedReleaseId) : null;
        var functions = installation.GetAvailableFunctions()
            .OrderBy(f => f.FunctionName)
            .Select(f => ToFunction(plugin, f, installed!.FindFunction(f.FunctionName)!))
            .ToList();
        var variables = plugin.Variables
            .OrderBy(v => v.Key)
            .Select(v => new ClientVariableDto(v.Key, installation.GetVariableValue(v)))
            .ToList();

        return new ClientPluginDto(installation.Id.Value, plugin.Name, target.Id.Value, target.Hash, installed?.Id.Value, installed?.Hash,
            installation.IsEnabled, functions, variables);
    }

    private static ClientFunctionDto ToFunction(Plugin plugin, InstalledFunction function, FunctionSignature signature)
    {
        var documentation = plugin.FindDocumentation(function.FunctionName);
        var bindings = new List<ClientBindingDto>();

        foreach (var parameter in signature.Parameters)
        {
            var binding = documentation?.FindParameter(parameter.Name)?.Binding;
            var variable = binding is null ? null : plugin.FindVariable(binding.VariableId);
            if (binding is not null && variable is not null)
            {
                bindings.Add(new ClientBindingDto(parameter.Name, variable.Key, binding.Mode.ToString()));
            }
        }

        return new ClientFunctionDto(function.Id.Value, signature.TypeFullName, signature.MethodName, bindings);
    }
}
