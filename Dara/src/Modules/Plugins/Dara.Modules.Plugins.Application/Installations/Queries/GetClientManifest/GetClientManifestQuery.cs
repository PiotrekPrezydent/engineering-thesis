using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.Installations.Queries.Dtos;

namespace Dara.Modules.Plugins.Application.Installations.Queries.GetClientManifest;

// for the client device: every installation of the client with what it must run
public record GetClientManifestQuery(Guid ClientId) : IQuery<List<ManifestEntryDto>>;
