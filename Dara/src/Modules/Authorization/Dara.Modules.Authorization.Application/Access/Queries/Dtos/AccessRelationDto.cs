namespace Dara.Modules.Authorization.Application.Access.Queries.Dtos;

// AllowedSubjects: a resource ("user") or everybody in a relation with one ("group#member")
public record AccessRelationDto(string Name, List<string> AllowedSubjects);
