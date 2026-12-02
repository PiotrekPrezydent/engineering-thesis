using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Plugins.Application.Installations.GetClientInstallations;

public record GetClientInstallationsQuery(Guid ClientId) : IQuery<IReadOnlyList<InstallationDto>>;
