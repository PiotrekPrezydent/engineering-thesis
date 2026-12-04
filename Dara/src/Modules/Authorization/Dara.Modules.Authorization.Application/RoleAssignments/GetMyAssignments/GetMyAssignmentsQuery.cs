using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Authorization.Application.RoleAssignments.GetMyAssignments;

// the additional roles of the sender, for the information of a client (not for decisions, those are IsAuthorizedQuery);
// the roles relations give are not listed: they follow from the state of the entities
public record GetMyAssignmentsQuery(Guid SenderId) : IQuery<List<RoleAssignmentDto>>;
