using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Queries.GetClientInstallations;

internal class GetClientInstallationsQueryHandler : IQueryHandler<GetClientInstallationsQuery, List<InstallationDto>>
{
    private readonly IReadModel _readModel;

    public GetClientInstallationsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<InstallationDto>> HandleAsync(GetClientInstallationsQuery query)
    {
        var clientId = new ClientId(query.ClientId);
        var installations = await _readModel.Query<PluginInstallation>().Where(i => i.SubscriberId == clientId).ToListAsync();
        var plugins = await _readModel.GetPluginsOfAsync(installations);

        return installations
            .Select(i => i.ToDto(plugins[i.PluginId]))
            .OrderBy(i => i.PluginName)
            .ThenBy(i => i.Id)
            .ToList();
    }
}
