using Dara.Server.BuildingBlocks.Application.Queries;

namespace Dara.Server.Modules.Plugins.Application.Installations.GetClientInstallations;

public record GetClientInstallationsQuery(Guid ClientId) : IQuery<IReadOnlyList<InstallationDto>>;
