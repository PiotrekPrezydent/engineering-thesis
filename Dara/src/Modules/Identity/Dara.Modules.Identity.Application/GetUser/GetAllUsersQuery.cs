using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Identity.Application.GetUser;

public record GetAllUsersQuery() : IQuery<List<(Guid userId, string login)>>;
