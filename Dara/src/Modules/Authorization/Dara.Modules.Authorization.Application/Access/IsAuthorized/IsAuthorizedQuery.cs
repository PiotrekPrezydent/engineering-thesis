using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Authorization.Application.Access.IsAuthorized;

// may the sender (the calling client: a device by its token, the panel client by the cookie) do this on that entity;
// the only question the host asks Authorization, before an endpoint or a hub method marked with the permission;
// ObjectId: the id of the entity in its text form (a guid in its "D" form)
public record IsAuthorizedQuery(Guid SenderId, string PermissionCode, string ObjectId) : IQuery<bool>;
