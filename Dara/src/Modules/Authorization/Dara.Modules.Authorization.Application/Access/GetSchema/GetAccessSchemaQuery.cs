using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Authorization.Application.Access.GetSchema;

// the resources of all modules with their relations and permissions, so a client knows what it can grant
public record GetAccessSchemaQuery : IQuery<List<AccessResourceDto>>;

// Expression: the permission as a sum, e.g. "owner->identity.user:read + editor->identity.user:read"
public record AccessResourceDto(string Type, string Module, List<AccessRelationDto> Relations, List<AccessPermissionDto> Permissions);

public record AccessRelationDto(string Name, string SubjectType, bool Grantable);

public record AccessPermissionDto(string Code, string Expression);