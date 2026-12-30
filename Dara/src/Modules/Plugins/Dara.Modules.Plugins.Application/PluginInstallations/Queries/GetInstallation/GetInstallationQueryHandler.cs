using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Queries.GetInstallation;

internal class GetInstallationQueryHandler : IQueryHandler<GetInstallationQuery, InstallationDto?>
{
    private readonly IReadModel _readModel;

    public GetInstallationQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<InstallationDto?> HandleAsync(GetInstallationQuery query)
    {
        var installationId = new PluginInstallationId(query.InstallationId);
        var installation = await _readModel.Query<PluginInstallation>().SingleOrDefaultAsync(i => i.Id == installationId);
        if (installation is null)
        {
            return null;
        }

        var plugins = await _readModel.GetPluginsOfAsync([installation]);
        return installation.ToDto(plugins[installation.PluginId]);
    }
}
