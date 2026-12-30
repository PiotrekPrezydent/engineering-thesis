using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Queries.GetInstallation;

// null when there is no such installation
public record GetInstallationQuery(Guid InstallationId) : IQuery<InstallationDto?>;
