using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Authorization.Application.Access.Queries.Dtos;

namespace Dara.Modules.Authorization.Application.Access.Queries.GetAccessSchema;

// the resources of all modules with their relations and permissions, so a client knows what it can grant: a relation
// whose resource has the permission grant_{resource}_{relation}
public record GetAccessSchemaQuery : IQuery<List<AccessResourceDto>>;
