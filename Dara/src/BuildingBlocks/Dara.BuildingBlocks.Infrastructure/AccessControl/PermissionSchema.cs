using Dara.BuildingBlocks.Application.AccessControl;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

public sealed record PermissionSchema(Permission Permission, PermissionExpression Expression);
