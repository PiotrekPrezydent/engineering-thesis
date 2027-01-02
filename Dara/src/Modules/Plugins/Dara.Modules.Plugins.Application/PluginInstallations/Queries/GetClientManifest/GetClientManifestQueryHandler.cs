using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Queries.GetClientManifest;

internal class GetClientManifestQueryHandler : IQueryHandler<GetClientManifestQuery, List<ManifestEntryDto>>
{
    private readonly IReadModel _readModel;

    public GetClientManifestQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<ManifestEntryDto>> HandleAsync(GetClientManifestQuery query)
    {
        var clientId = new ClientId(query.ClientId);
        var installations = await _readModel.Query<PluginInstallation>().Where(i => i.SubscriberId == clientId).ToListAsync();
        var plugins = await _readModel.GetPluginsOfAsync(installations);

        return installations
            .Select(i => ToDto(i, plugins[i.PluginId]))
            .OrderBy(i => i.PluginName)
            .ThenBy(i => i.PluginInstallationId)
            .ToList();
    }

    private static ManifestEntryDto ToDto(PluginInstallation installation, Plugin plugin)
    {
        var target = plugin.FindRelease(installation.TargetReleaseId)!;
        var installed = installation.InstalledReleaseId is { } installedReleaseId ? plugin.FindRelease(installedReleaseId) : null;

        return new ManifestEntryDto(
            installation.Id.Value,
            plugin.Name,
            target.Id.Value,
            target.Hash,
            installed?.Id.Value,
            installed?.Hash,
            installation.FailureReason is not null,
            InstallationSettingsResolver.GetManifestMethods(installation, plugin));
    }
}
