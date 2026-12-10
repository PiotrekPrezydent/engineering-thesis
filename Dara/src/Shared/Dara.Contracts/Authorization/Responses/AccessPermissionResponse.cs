namespace Dara.Contracts.Authorization.Responses;

// the expression as text, e.g. "owner + parent->get_storage_server"
public record AccessPermissionResponse(string Name, string Expression);
