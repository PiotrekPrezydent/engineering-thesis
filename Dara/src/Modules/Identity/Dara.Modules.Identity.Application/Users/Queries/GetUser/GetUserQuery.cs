using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;

namespace Dara.Modules.Identity.Application.Users.Queries.GetUser;

// an account with its clients that are not revoked; null for an unknown account
public record GetUserQuery(Guid UserId) : IQuery<UserDto?>;
