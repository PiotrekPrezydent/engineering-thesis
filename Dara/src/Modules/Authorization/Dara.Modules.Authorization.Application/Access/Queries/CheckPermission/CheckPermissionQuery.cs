using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Authorization.Application.Access.Queries.CheckPermission;

// may the calling client do this on that object; the only question about a decision the host asks, before it runs a
// command or a query of a module
public record CheckPermissionQuery(Guid CallerId, ResourceType ResourceType, PermissionName Permission, Guid ObjectId) : IQuery<bool>;
