namespace Dara.Api.Modules.Contracts;

// requests of the authorization endpoints

public sealed record GetAuthorizationSchemaRequest(string? Module);

public sealed record ListMyRelationsRequest(string? ResourceType);

public sealed record GrantRelationRequest(string ResourceType, Guid ResourceId, string Relation, string SubjectType, Guid SubjectId);

// a delete binds from the query, so the relation to remove is in the query too
public sealed record RevokeRelationRequest(string ResourceType, Guid ResourceId, string Relation, string SubjectType, Guid SubjectId);

public sealed record CheckAccessRequest(string ResourceType, Guid ResourceId, string Permission);
