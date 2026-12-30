using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Queries.GetClientInstallations;

// for the panel: every installation of the client with its settings
public record GetClientInstallationsQuery(Guid ClientId) : IQuery<List<InstallationDto>>;
