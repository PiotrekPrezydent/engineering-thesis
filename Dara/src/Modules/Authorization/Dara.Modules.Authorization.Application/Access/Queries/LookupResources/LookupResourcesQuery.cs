using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Authorization.Application.Access.Queries.LookupResources;

// the ids of every object of the resource on which the calling client has the permission, for the lists of what a
// caller may see
public record LookupResourcesQuery(Guid CallerId, ResourceType ResourceType, PermissionName Permission) : IQuery<IReadOnlyList<Guid>>;
