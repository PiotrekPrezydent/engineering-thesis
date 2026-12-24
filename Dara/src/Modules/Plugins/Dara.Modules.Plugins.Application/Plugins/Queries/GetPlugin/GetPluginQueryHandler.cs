using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugin;

public class GetPluginQueryHandler : IQueryHandler<GetPluginQuery, PluginDetailsDto>
{
    private readonly IReadModel _readModel;

    public GetPluginQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<PluginDetailsDto> HandleAsync(GetPluginQuery query)
    {
        var pluginId = new PluginId(query.PluginId);
        var plugin = await _readModel
            .Query<Plugin>()
            .Include(p => p.Releases)
            .FirstOrDefaultAsync(p => p.Id == pluginId)
            ?? throw new EntityNotFoundException("Plugin", pluginId);

        // every edit left a documentation: only the ids of all, and the methods of the current one
        var documentations = await _readModel
            .Query<Plugin>()
            .Where(p => p.Id == pluginId)
            .SelectMany(p => p.Documentations)
            .Select(d => new { d.Id, d.ReleaseId, d.CreatedAt })
            .ToListAsync();
        var newest = documentations.GroupBy(d => d.ReleaseId).ToDictionary(g => g.Key, g => g.MaxBy(d => d.CreatedAt)!.Id.Value);
        var documentation = await _readModel.Query<PluginDocumentation>().SingleAsync(d => d.Id == plugin.CurrentDocumentationId);

        var releases = plugin.Releases
            .OrderBy(r => r.UploadedAt)
            .Select(r => new ReleaseDto(r.Id.Value, r.Hash, r.UploadedAt, newest[r.Id]))
            .ToList();

        return new PluginDetailsDto(
            plugin.Id.Value,
            plugin.ServerId.Value,
            plugin.OwnerId.Value,
            plugin.Name,
            plugin.Description,
            plugin.IsRemoved,
            plugin.CurrentReleaseId.Value,
            releases,
            plugin.CurrentRelease.ToMethodDtos(documentation));
    }
}
