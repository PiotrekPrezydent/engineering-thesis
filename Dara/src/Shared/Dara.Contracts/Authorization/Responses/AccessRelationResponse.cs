namespace Dara.Contracts.Authorization.Responses;

// an allowed subject is a resource type ("user") or a relation of one ("group#member")
public record AccessRelationResponse(string Name, IReadOnlyList<string> AllowedSubjects);
