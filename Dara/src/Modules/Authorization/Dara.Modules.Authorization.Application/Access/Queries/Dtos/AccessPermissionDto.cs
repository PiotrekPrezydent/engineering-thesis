namespace Dara.Modules.Authorization.Application.Access.Queries.Dtos;

// Expression: e.g. "owner->get_user + parent->get_storage_server"
public record AccessPermissionDto(string Name, string Expression);
