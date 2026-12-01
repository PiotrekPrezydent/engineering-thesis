using Dara.Server.BuildingBlocks.Application.Queries;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.Application.Installations.GetClientInstallations;

public class GetClientInstallationsQueryHandler : IQueryHandler<GetClientInstallationsQuery, IReadOnlyList<InstallationDto>>
{
    private readonly IReadModel _readModel;

    public GetClientInstallationsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<IReadOnlyList<InstallationDto>> HandleAsync(GetClientInstallationsQuery query)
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
            .ToList();
    }

    private static InstallationDto ToDto(PluginInstallation installation, Plugin plugin)
    {
        var functions = installation.Functions
            .OrderBy(f => f.FunctionName)
            .Select(f => new InstalledFunctionDto(f.Id.Value, f.FunctionName, f.IsEnabled, plugin.FindDocumentation(f.FunctionName)?.Description ?? ""))
            .ToList();
        var variables = plugin.Variables
            .OrderBy(v => v.Key)
            .Select(v => new InstallationVariableDto(
                v.Id.Value, v.Key, v.Type, installation.GetVariableValue(v), installation.VariableValues.All(x => x.VariableId != v.Id)))
            .ToList();

        return new InstallationDto(
            installation.Id.Value,
            plugin.Id.Value,
            plugin.Name,
            installation.Status,
            plugin.FindRelease(installation.TargetReleaseId)!.Version,
            installation.InstalledReleaseId is { } installed ? plugin.FindRelease(installed)?.Version : null,
            plugin.CurrentRelease.Version,
            !plugin.IsRemoved && plugin.CurrentReleaseId != installation.TargetReleaseId,
            installation.FailureReason,
            installation.IsEnabled,
            installation.AutoUpdate,
            plugin.AllowsAutoUpdate,
            plugin.IsRemoved,
            functions,
            variables);
    }
}
