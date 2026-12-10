using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.Users.Queries.Dtos;

public record AccountDto(Guid UserId, string Login, string Email);
