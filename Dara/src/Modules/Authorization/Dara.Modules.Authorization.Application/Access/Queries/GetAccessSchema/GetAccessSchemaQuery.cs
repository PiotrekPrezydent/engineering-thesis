using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Authorization.Application.Access.Queries.GetAccessSchema;

// the resources of all modules with their relations and permissions, so a client knows what it can grant: a relation
// whose resource has the permission grant_{resource}_{relation}
public record GetAccessSchemaQuery : IQuery<List<AccessResourceDto>>;

public record AccessResourceDto(string Type, List<AccessRelationDto> Relations, List<AccessPermissionDto> Permissions);

// AllowedSubjects: a resource ("user") or everybody in a relation with one ("group#member")
public record AccessRelationDto(string Name, List<string> AllowedSubjects);

// Expression: e.g. "owner->get_user + parent->get_storage_server"
public record AccessPermissionDto(string Name, string Expression);
