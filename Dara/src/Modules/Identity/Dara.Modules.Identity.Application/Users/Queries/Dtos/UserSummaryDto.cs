using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.Users.Queries.Dtos;

public record UserSummaryDto(Guid UserId, string Login);
