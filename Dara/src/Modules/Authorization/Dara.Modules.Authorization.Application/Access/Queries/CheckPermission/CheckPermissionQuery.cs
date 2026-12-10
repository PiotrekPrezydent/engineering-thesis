using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Authorization.Application.Access.Queries.CheckPermission;

// may the calling client do this on that object; the only question about a decision the host asks, before it runs a
// command or a query of a module. The permission says on which resource the object is
public record CheckPermissionQuery(Guid CallerId, string Permission, Guid ObjectId) : IQuery<bool>;
