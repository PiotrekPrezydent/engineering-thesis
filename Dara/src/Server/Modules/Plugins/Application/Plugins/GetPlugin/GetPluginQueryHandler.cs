using Dara.Server.BuildingBlocks.Application.Queries;
using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.Application.Plugins.GetPlugin;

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
            .Include(p => p.Variables)
            .FirstOrDefaultAsync(p => p.Id == pluginId)
            ?? throw new EntityNotFoundException("Plugin", pluginId);

        var releases = plugin.Releases
            .OrderBy(r => r.UploadedAt)
            .Select(r => new ReleaseDto(r.Id.Value, r.Version, r.Hash, r.UploadedAt))
            .ToList();
        var functions = plugin.CurrentRelease.Functions.Select(f => ToDto(plugin, f)).ToList();
        var variables = plugin.Variables
            .OrderBy(v => v.Key)
            .Select(v => new VariableDto(v.Id.Value, v.Key, v.Type, v.DefaultJson))
            .ToList();

        return new PluginDetailsDto(
            plugin.Id.Value, plugin.CollectionId.Value, plugin.Name, plugin.Description, plugin.IsRemoved, plugin.AllowsAutoUpdate,
            plugin.CurrentReleaseId.Value, releases, functions, variables);
    }

    // texts and bindings come from the documentation, which is by name and covers every release
    private static FunctionDto ToDto(Plugin plugin, FunctionSignature function)
    {
        var documentation = plugin.FindDocumentation(function.Name);
        var parameters = function.Parameters.Select(p =>
        {
            var parameterDocumentation = documentation?.FindParameter(p.Name);
            var binding = parameterDocumentation?.Binding is { } b ? new ParameterBindingDto(b.VariableId.Value, b.Mode) : null;

            return new ParameterDto(p.Name, p.Type, p.IsRequired, p.DefaultJson, parameterDocumentation?.Description ?? "", binding);
        }).ToList();

        return new FunctionDto(function.Name, documentation?.Description ?? "", parameters, function.Returns);
    }
}
