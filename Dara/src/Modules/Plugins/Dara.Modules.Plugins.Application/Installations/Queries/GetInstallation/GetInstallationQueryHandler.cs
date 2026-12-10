using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Plugins.Application.Installations.Queries.Dtos;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.Installations.Queries.GetInstallation;

public class GetInstallationQueryHandler : IQueryHandler<GetInstallationQuery, InstallationDto?>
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
