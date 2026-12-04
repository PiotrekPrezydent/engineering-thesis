using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Authorization.Application.Access.CheckAccess;

// IsAuthorizedQuery with the way that allowed it, for a client that explains a decision to a person
public record CheckAccessQuery(Guid SenderId, string PermissionCode, string ObjectId) : IQuery<AccessCheckDto>;
