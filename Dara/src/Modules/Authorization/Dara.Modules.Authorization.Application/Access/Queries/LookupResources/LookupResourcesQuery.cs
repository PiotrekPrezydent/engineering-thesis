using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Authorization.Application.Access.Queries.LookupResources;

// the ids of every object of the resource on which the calling client has the permission, for the lists of what a
// caller may see
public record LookupResourcesQuery(Guid CallerId, string ResourceType, string Permission) : IQuery<IReadOnlyList<Guid>>;
