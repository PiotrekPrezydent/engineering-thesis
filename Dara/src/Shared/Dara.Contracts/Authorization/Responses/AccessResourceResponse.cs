namespace Dara.Contracts.Authorization.Responses;

// a resource type of the schema; the api grants a relation only when the resource has the permission
// grant_{resource}_{relation}, e.g. grant_plugin_reader
public record AccessResourceResponse(
    string Type,
    IReadOnlyList<AccessRelationResponse> Relations,
    IReadOnlyList<AccessPermissionResponse> Permissions);
