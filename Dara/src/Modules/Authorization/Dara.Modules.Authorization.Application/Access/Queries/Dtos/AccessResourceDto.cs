namespace Dara.Modules.Authorization.Application.Access.Queries.Dtos;

public record AccessResourceDto(string Type, List<AccessRelationDto> Relations, List<AccessPermissionDto> Permissions);
